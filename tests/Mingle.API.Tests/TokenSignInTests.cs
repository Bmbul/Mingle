using System.Net;
using System.Net.Http.Json;
using Mingle.Contracts;

namespace Mingle.API.Tests;

/// <summary>What the phone apps need: sign-in with tokens instead of the cookie, and the shop's drawings (needs Docker).</summary>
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
}
