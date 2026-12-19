using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Mingle.API.Controllers;
using Mingle.Contracts;

namespace Mingle.API.Tests;

/// <summary>What the phone apps need: sign-in with tokens instead of the cookie, with Apple too, and the shop's drawings (needs Docker).</summary>
public sealed class TokenSignInTests(PasswordResetTests.App app) : IClassFixture<PasswordResetTests.App>
{
    private HttpClient Phone() => app.CreateClient(new() { AllowAutoRedirect = false, BaseAddress = new("https://localhost") });
    private static Task<HttpResponseMessage> Post(HttpClient phone, string path, object body) => phone.PostAsJsonAsync($"/api/account/{path}", body);

    private sealed record Tokens(string AccessToken, string RefreshToken);

    private HttpClient WithToken(string accessToken)
    {
        var app = Phone();
        app.DefaultRequestHeaders.Authorization = new("Bearer", accessToken);
        return app;
    }

    [Fact]
    public async Task A_phone_app_signs_in_with_tokens_that_stop_after_signing_out_everywhere()
    {
        (await Post(Phone(), "register", new RegisterRequest("narek@test.dev", "Narek", "old password"))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(Phone(), "token", new LoginRequest("Narek", "wrong"))).StatusCode);

        var first = (await (await Post(Phone(), "token", new LoginRequest("Narek", "old password"))).Content.ReadFromJsonAsync<Tokens>())!;
        Assert.Equal("Narek", (await WithToken(first.AccessToken).GetFromJsonAsync<AccountInfo>("/api/account/me"))!.Username);

        var refresh = await Post(Phone(), "refresh", new RefreshRequest(first.RefreshToken));
        var second = (await refresh.Content.ReadFromJsonAsync<Tokens>())!;
        Assert.Equal("Narek", (await WithToken(second.AccessToken).GetFromJsonAsync<AccountInfo>("/api/account/me"))!.Username);

        (await WithToken(second.AccessToken).PostAsync("/api/account/logout-all", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(Phone(), "refresh", new RefreshRequest(second.RefreshToken))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post(Phone(), "refresh", new RefreshRequest("made up"))).StatusCode);
    }

    [Fact]
    public async Task A_phone_app_gets_every_shop_icon_drawing_without_signing_in()
    {
        var art = (await Phone().GetFromJsonAsync<Dictionary<string, string>>("/api/shop/art"))!;
        Assert.Equal(ShopArt.Icons.Keys.Order(), art.Keys.Order());
        Assert.All(art.Values, svg => Assert.StartsWith("<svg", svg));
    }

    /// <summary>Apple, as the tests have it: a token "apple:id:email" stands for that person; anything else is not Apple's.</summary>
    private sealed class FakeApple : IAppleTokens
    {
        public Task<AppleIdentity?> CheckAsync(string token, CancellationToken ct) =>
            Task.FromResult(token.Split(':') is ["apple", var id, var email] ? new AppleIdentity(id, email) : null);
    }

    [Fact]
    public async Task Apple_makes_a_new_account_the_first_time_then_signs_straight_in()
    {
        await using var withApple = app.WithWebHostBuilder(b => b.ConfigureServices(s => s.Replace(ServiceDescriptor.Singleton<IAppleTokens, FakeApple>())));
        var phone = withApple.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new("https://localhost") });

        Assert.Equal(HttpStatusCode.BadRequest, (await Post(phone, "app/apple", new AppleSignIn("not apple's", null))).StatusCode);

        var first = await Post(phone, "app/apple", new AppleSignIn("apple:001:lilit@test.dev", "Lilit"));
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        var outside = (await first.Content.ReadFromJsonAsync<OutsideSignIn>())!;
        Assert.False(outside.HasAccount);
        Assert.Equal("Lilit", outside.Username);

        Assert.Equal(HttpStatusCode.BadRequest, (await Post(phone, "app/finish", new OutsideFinish("made up", "Lilit", null))).StatusCode);
        var made = (await (await Post(phone, "app/finish", new OutsideFinish(outside.Ticket, "Lilit", null))).Content.ReadFromJsonAsync<Tokens>())!;
        Assert.Equal("Lilit", (await WithToken(made.AccessToken).GetFromJsonAsync<AccountInfo>("/api/account/me"))!.Username);

        var again = await Post(phone, "app/apple", new AppleSignIn("apple:001:lilit@test.dev", null));
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.False(string.IsNullOrEmpty((await again.Content.ReadFromJsonAsync<Tokens>())!.AccessToken));
    }

    [Fact]
    public async Task Apple_with_the_email_of_an_account_links_to_it_only_after_its_password()
    {
        await using var withApple = app.WithWebHostBuilder(b => b.ConfigureServices(s => s.Replace(ServiceDescriptor.Singleton<IAppleTokens, FakeApple>())));
        var phone = withApple.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new("https://localhost") });
        (await Post(Phone(), "register", new RegisterRequest("gor@test.dev", "Gor", "gor password"))).EnsureSuccessStatusCode();

        var outside = (await (await Post(phone, "app/apple", new AppleSignIn("apple:002:gor@test.dev", null))).Content.ReadFromJsonAsync<OutsideSignIn>())!;
        Assert.True(outside.HasAccount);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(phone, "app/finish", new OutsideFinish(outside.Ticket, null, "wrong"))).StatusCode);
        var linked = (await (await Post(phone, "app/finish", new OutsideFinish(outside.Ticket, null, "gor password"))).Content.ReadFromJsonAsync<Tokens>())!;
        Assert.Equal("Gor", (await WithToken(linked.AccessToken).GetFromJsonAsync<AccountInfo>("/api/account/me"))!.Username);
        Assert.Equal(HttpStatusCode.OK, (await Post(phone, "app/apple", new AppleSignIn("apple:002:gor@test.dev", null))).StatusCode);
    }
}
