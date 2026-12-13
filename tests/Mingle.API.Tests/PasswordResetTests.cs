using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Mingle.API.Email;
using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.API.Tests;

/// <summary>A forgotten password, from the request to the link in the email to the new password (needs Docker).</summary>
public sealed class PasswordResetTests(PasswordResetTests.App app) : IClassFixture<PasswordResetTests.App>
{
    public sealed class App : GoogleSignInTests.App, IMailer
    {
        public List<Mail> Sent { get; } = [];
        public bool Down { get; set; }

        public Task SendAsync(Mail mail, CancellationToken ct = default)
        {
            if (Down) throw new InvalidOperationException("down");
            Sent.Add(mail);
            return Task.CompletedTask;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureServices(s => s.AddSingleton<IMailer>(this));
        }
    }

    private HttpClient Phone() => app.CreateClient(new() { AllowAutoRedirect = false, BaseAddress = new("https://localhost") });
    private static Task<HttpResponseMessage> Post<T>(HttpClient phone, string path, T body) => phone.PostAsJsonAsync($"/api/account/{path}", body);
    private static async Task<string> Error(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AccountError>())!.Error;
    }

    private async Task<HttpClient> Register(string name)
    {
        var phone = Phone();
        (await Post(phone, "register", new RegisterRequest($"{name}@test.dev", name, "old password"))).EnsureSuccessStatusCode();
        return phone;
    }

    private List<Mail> MailsTo(string name) => [.. app.Sent.Where(m => m.To == $"{name}@test.dev")];

    private static (string Id, string Token) Link(Mail mail)
    {
        var link = Regex.Match(mail.Text, @"https://playmingle\.app/account/reset#(\w+)\.([\w-]+)");
        Assert.True(link.Success, mail.Text);
        return (link.Groups[1].Value, link.Groups[2].Value);
    }

    [Fact]
    public async Task The_link_sets_a_new_password_once_even_for_a_locked_account()
    {
        await Register("Lilit");
        var phone = Phone();
        for (var i = 0; i < 5; i++) await Post(phone, "login", new LoginRequest("Lilit", "wrong guess"));
        Assert.Equal(AccountErrors.Locked, await Error(await Post(phone, "login", new LoginRequest("Lilit", "old password"))));

        Assert.Equal(HttpStatusCode.NoContent, (await Post(phone, "forgot", new ForgotRequest(" Lilit@test.dev ", "ru"))).StatusCode);
        var (id, token) = Link(Assert.Single(MailsTo("Lilit")));

        Assert.Equal(AccountErrors.WeakPassword, await Error(await Post(phone, "reset", new ResetRequest(id, token, "short"))));
        Assert.Equal(AccountErrors.BadLink, await Error(await Post(phone, "reset", new ResetRequest(id, token[..^4], "new password"))));
        Assert.Equal(AccountErrors.BadLink, await Error(await Post(phone, "reset", new ResetRequest("nobody", "?", "new password"))));

        (await Post(phone, "reset", new ResetRequest(id, token, "new password"))).EnsureSuccessStatusCode();
        Assert.Equal("Lilit", (await phone.GetFromJsonAsync<AccountInfo>("/api/account/me"))!.Username);

        Assert.Equal(AccountErrors.BadLink, await Error(await Post(Phone(), "reset", new ResetRequest(id, token, "third password"))));
        Assert.Equal(AccountErrors.WrongLogin, await Error(await Post(Phone(), "login", new LoginRequest("Lilit", "old password"))));
        (await Post(Phone(), "login", new LoginRequest("Lilit", "new password"))).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task A_link_opens_only_its_own_account()
    {
        await Register("Vahe");
        await Register("Karen");
        await Post(Phone(), "forgot", new ForgotRequest("Vahe", "hy"));
        await Post(Phone(), "forgot", new ForgotRequest("Karen", "hy"));
        var (id, _) = Link(Assert.Single(MailsTo("Vahe")));
        var (_, token) = Link(Assert.Single(MailsTo("Karen")));
        Assert.Equal(AccountErrors.BadLink, await Error(await Post(Phone(), "reset", new ResetRequest(id, token, "new password"))));
    }

    [Fact]
    public async Task Nobody_learns_whether_an_account_exists_and_nobody_is_flooded()
    {
        await Register("Mher");
        var sent = app.Sent.Count;
        Assert.Equal(HttpStatusCode.NoContent, (await Post(Phone(), "forgot", new ForgotRequest("stranger@test.dev", "en"))).StatusCode);
        Assert.Equal(sent, app.Sent.Count);
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await Post(Phone(), "forgot", new ForgotRequest("Mher", "en"))).StatusCode);
        Assert.Equal(3, MailsTo("Mher").Count);
    }

    [Fact]
    public async Task A_mail_that_could_not_be_sent_is_not_called_sent()
    {
        await Register("Sona");
        app.Down = true;
        try { Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(Phone(), "forgot", new ForgotRequest("Sona", "hy"))).StatusCode); }
        finally { app.Down = false; }
    }

    [Fact]
    public void A_username_cannot_put_html_into_the_email()
    {
        var mail = ResetMail.Write("a@test.dev", "<b>x", "https://playmingle.app/account/reset#1.2", Lang.En);
        Assert.DoesNotContain("<b>", mail.Html);
    }
}
