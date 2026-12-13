using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Web;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Mingle.Contracts;
using Testcontainers.PostgreSql;

namespace Mingle.API.Tests;

/// <summary>Signing in with Google from the button to the account, on a real database (needs Docker). Only Google itself is played by <see cref="FakeGoogle"/>.</summary>
public sealed class GoogleSignInTests(GoogleSignInTests.App app) : IClassFixture<GoogleSignInTests.App>
{
    public class App : WebApplicationFactory<Program>, IAsyncLifetime
    {
        private readonly PostgreSqlContainer db = new PostgreSqlBuilder("postgres:17-alpine").Build();

        public Task InitializeAsync() => db.StartAsync();

        async Task IAsyncLifetime.DisposeAsync()
        {
            await DisposeAsync();
            await db.DisposeAsync();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("ConnectionStrings:Mingle", db.GetConnectionString());
            builder.UseSetting("Ai:ApiKey", "");
            builder.UseSetting("Email:Host", "");
            builder.UseSetting("Google:ClientId", "test-id");
            builder.UseSetting("Google:ClientSecret", "test-secret");
            builder.ConfigureServices(s => s.PostConfigure<GoogleOptions>(GoogleDefaults.AuthenticationScheme,
                o => o.Backchannel = new HttpClient(new FakeGoogle())));
        }
    }

    /// <summary>The code in the return address says who signed in: "id,email,first name".</summary>
    private sealed class FakeGoogle : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            string json;
            if (request.Method == HttpMethod.Post)
            {
                var form = HttpUtility.ParseQueryString(await request.Content!.ReadAsStringAsync(ct));
                json = $$"""{"access_token":"{{form["code"]}}","token_type":"Bearer"}""";
            }
            else
            {
                var who = request.Headers.Authorization!.Parameter!.Split(',');
                json = $$"""{"sub":"{{who[0]}}","email":"{{who[1]}}","given_name":"{{who[2]}}","name":"{{who[2]}}"}""";
            }
            return new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }

    private HttpClient Phone() => app.CreateClient(new() { AllowAutoRedirect = false, BaseAddress = new("https://localhost") });

    /// <summary>The button, Google's page and the way back; answers with the app's page it ends on.</summary>
    private static async Task<string> GoogleAsync(HttpClient phone, string answer, string next = "join/ABCD")
    {
        var google = (await phone.GetAsync($"/api/account/google?next={next}")).Headers.Location!;
        Assert.Equal("accounts.google.com", google.Host);
        var query = HttpUtility.ParseQueryString(google.Query);
        Assert.Equal("https://localhost/signin-google", query["redirect_uri"]);
        var page = (await phone.GetAsync($"/signin-google?{answer}&state={Uri.EscapeDataString(query["state"]!)}")).Headers.Location!.ToString();
        return page.StartsWith("/api/") ? (await phone.GetAsync(page)).Headers.Location!.ToString() : page;
    }

    private static Task<GoogleState?> State(HttpClient phone) => phone.GetFromJsonAsync<GoogleState>("/api/account/google/state");
    private static Task<HttpResponseMessage> Finish(HttpClient phone, string? username, string? password) =>
        phone.PostAsJsonAsync("/api/account/google/finish", new GoogleFinish(username, password));
    private static async Task<string> Error(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AccountError>())!.Error;
    }
    private static async Task<AccountInfo?> Me(HttpClient phone)
    {
        var response = await phone.GetAsync("/api/account/me");
        return response.StatusCode == HttpStatusCode.NoContent ? null : await response.Content.ReadFromJsonAsync<AccountInfo>();
    }

    [Fact]
    public async Task A_new_player_picks_a_username_once_and_is_signed_in_at_once_the_next_time()
    {
        var phone = Phone();
        Assert.Equal(new GoogleState(true), await State(phone));
        Assert.Equal("/account?google=done&next=join%2FABCD", await GoogleAsync(phone, "code=g1,nare@test.dev,Nare"));
        Assert.Null(await Me(phone));
        Assert.Equal(new GoogleState(true, "nare@test.dev", "Nare"), await State(phone));

        Assert.Equal(AccountErrors.BadUsername, await Error(await Finish(phone, "a b", null)));
        (await Finish(phone, "Nare", null)).EnsureSuccessStatusCode();
        var me = (await Me(phone))!;
        Assert.Equal(("Nare", "nare@test.dev", false), (me.Username, me.Email, me.HasPassword));
        // Google's answer is used up.
        Assert.Equal(AccountErrors.GoogleExpired, await Error(await Finish(phone, "Other", null)));

        var other = Phone();
        await GoogleAsync(other, "code=g1,nare@test.dev,Nare");
        Assert.Equal(me, await Me(other));

        // Nobody gets in with an empty password, and a namesake is offered another username.
        Assert.Equal(AccountErrors.WrongLogin, await Error(await Phone().PostAsJsonAsync("/api/account/login", new LoginRequest("Nare", ""))));
        var namesake = Phone();
        await GoogleAsync(namesake, "code=g2,nare2@test.dev,Nare");
        Assert.Matches("^Nare[0-9]{3}$", (await State(namesake))!.Username);
        Assert.Equal(AccountErrors.UsernameTaken, await Error(await Finish(namesake, "Nare", null)));

        // Without a password the account is deleted without asking for one.
        Assert.Equal(HttpStatusCode.NoContent, (await phone.PostAsJsonAsync("/api/account/delete", new DeleteAccountRequest(""))).StatusCode);
        var again = Phone();
        await GoogleAsync(again, "code=g1,nare@test.dev,Nare");
        Assert.Null(await Me(again));
    }

    [Fact]
    public async Task An_email_with_an_account_is_linked_only_with_its_password()
    {
        var first = Phone();
        (await first.PostAsJsonAsync("/api/account/register", new RegisterRequest("tigran@test.dev", "Tigran", "long enough"))).EnsureSuccessStatusCode();

        var phone = Phone();
        await GoogleAsync(phone, "code=g3,Tigran@test.dev,Tigran");
        Assert.Null(await Me(phone));
        Assert.True((await State(phone))!.HasAccount);
        Assert.Equal(AccountErrors.WrongPassword, await Error(await Finish(phone, "Someone", null)));
        (await Finish(phone, null, "long enough")).EnsureSuccessStatusCode();
        Assert.Equal(await Me(first), await Me(phone));

        var later = Phone();
        await GoogleAsync(later, "code=g3,Tigran@test.dev,Tigran");
        Assert.Equal("Tigran", (await Me(later))!.Username);
        // It still has a password, so deleting still asks for it.
        Assert.Equal(AccountErrors.WrongPassword, await Error(await later.PostAsJsonAsync("/api/account/delete", new DeleteAccountRequest(""))));
    }

    [Fact]
    public async Task Saying_no_to_Google_comes_back_to_the_sign_in_page()
    {
        var phone = Phone();
        Assert.Equal("/account?google=failed&next=join%2FABCD", await GoogleAsync(phone, "error=access_denied"));
        Assert.Equal("/account?google=failed&next=", (await phone.GetAsync("/api/account/google/back")).Headers.Location!.ToString());
        Assert.Equal(AccountErrors.GoogleExpired, await Error(await Finish(phone, "Ani", null)));
    }
}
