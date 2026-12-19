using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Mingle.Contracts;
using Mingle.DAL.Entities;

namespace Mingle.API.Controllers;

/// <summary>Who Apple says signed in: Apple's id for them and their email (maybe Apple's relay address).</summary>
public sealed record AppleIdentity(string Id, string Email);

/// <summary>Checks the identity token Apple gave the phone app; null when it is not Apple's, not for our app or old.</summary>
public interface IAppleTokens
{
    Task<AppleIdentity?> CheckAsync(string token, CancellationToken ct);
}

/// <summary>Against Apple's own keys, which the library fetches from Apple and keeps for hours.</summary>
public sealed class AppleTokens(IConfiguration config) : IAppleTokens
{
    private const string Issuer = "https://appleid.apple.com";
    private readonly ConfigurationManager<OpenIdConnectConfiguration> keys =
        new($"{Issuer}/.well-known/openid-configuration", new OpenIdConnectConfigurationRetriever(), new HttpDocumentRetriever());

    public async Task<AppleIdentity?> CheckAsync(string token, CancellationToken ct)
    {
        var apple = await keys.GetConfigurationAsync(ct);
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = Issuer,
            ValidAudience = config["Apple:BundleId"] ?? "app.playmingle.mingle",
            IssuerSigningKeys = apple.SigningKeys,
        });
        if (!result.IsValid || result.ClaimsIdentity.FindFirst("sub")?.Value is not { Length: > 0 } id) return null;
        return result.ClaimsIdentity.FindFirst("email")?.Value is { Length: > 0 } email ? new(id, email) : null;
    }
}

/// <summary>
/// The phone apps' sign-in with Google or Apple. The website's Google sign-in keeps who came back in a cookie, which the
/// apps do not have, so here it is a ticket instead: protected by the server, good for ten minutes, given to the app
/// (by Google's page sending it to mingle://signin, or in Apple's answer) and handed back to finish.
/// </summary>
public sealed partial class AccountController
{
    private const string AppBack = "mingle://signin";
    private static readonly TimeSpan TicketLife = TimeSpan.FromMinutes(10);

    private static ITimeLimitedDataProtector Tickets(IDataProtectionProvider protection) =>
        protection.CreateProtector("Mingle.AppSignIn").ToTimeLimitedDataProtector();

    /// <summary>Off to Google's page, from the app's browser window.</summary>
    [HttpGet("app/google")]
    public async Task<IActionResult> AppToGoogle([FromServices] IAuthenticationSchemeProvider schemes)
    {
        if (await schemes.GetSchemeAsync(GoogleDefaults.AuthenticationScheme) is null) return NotFound();
        return Challenge(signIn.ConfigureExternalAuthenticationProperties(GoogleDefaults.AuthenticationScheme, "/api/account/app/google/back"),
            GoogleDefaults.AuthenticationScheme);
    }

    /// <summary>Back from Google: to the app with a ticket; linked=1 means it signs in at once, without asking anything.</summary>
    [HttpGet("app/google/back")]
    public async Task<IActionResult> AppFromGoogle([FromServices] IDataProtectionProvider protection)
    {
        var google = await signIn.GetExternalLoginInfoAsync();
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        if (google?.Principal.FindFirstValue(ClaimTypes.Email) is not { } email) return Redirect(AppBack + QueryString.Create("failed", "google"));
        var outside = await OutsideAsync(protection, google.LoginProvider, google.ProviderKey, email, google.Principal.FindFirstValue(ClaimTypes.GivenName));
        return Redirect(AppBack + QueryString.Create("ticket", outside.Ticket).Add("email", outside.Email).Add("username", outside.Username)
            .Add("has", outside.HasAccount ? "1" : "0").Add("linked", await AccountOf(protection, outside.Ticket) is null ? "0" : "1"));
    }

    /// <summary>Apple's sign-in on the phone: tokens when the account is linked, else 202 with what finishing it needs.</summary>
    [HttpPost("app/apple")]
    [EnableRateLimiting(Policy)]
    public async Task<IActionResult> AppApple(AppleSignIn body, [FromServices] IAppleTokens apple, [FromServices] IDataProtectionProvider protection,
        CancellationToken ct)
    {
        if (string.IsNullOrEmpty(body.IdentityToken) || await apple.CheckAsync(body.IdentityToken, ct) is not { } who) return Refuse(AccountErrors.AppleExpired);
        var outside = await OutsideAsync(protection, AppleProvider, who.Id, who.Email, body.GivenName);
        if (await AccountOf(protection, outside.Ticket) is { } account) return SignIn(await signIn.CreateUserPrincipalAsync(account), IdentityConstants.BearerScheme);
        return Accepted(outside);
    }

    /// <summary>
    /// Finishes either: a linked account signs in; the first time it is a new account with the chosen username or, when the
    /// email has an account, linked to it after its password, as on the website. Answers with the app's tokens.
    /// </summary>
    [HttpPost("app/finish")]
    [EnableRateLimiting(Policy)]
    public async Task<IActionResult> AppFinish(OutsideFinish body, [FromServices] IDataProtectionProvider protection)
    {
        var (provider, key, email) = ReadTicket(protection, body.Ticket);
        var expired = provider == AppleProvider ? AccountErrors.AppleExpired : AccountErrors.GoogleExpired;
        if (provider is null) return Refuse(expired);
        var account = provider == "account" ? await users.FindByIdAsync(key!) : await users.FindByLoginAsync(provider, key!);
        if (account is null && provider == "account") return Refuse(expired);
        if (account is null)
        {
            var login = new UserLoginInfo(provider, key!, provider);
            account = await users.FindByEmailAsync(email!);
            if (account is not null)
            {
                var result = await signIn.CheckPasswordSignInAsync(account, body.Password ?? "", lockoutOnFailure: true);
                if (result.IsLockedOut) return Refuse(AccountErrors.Locked);
                if (!result.Succeeded) return Refuse(AccountErrors.WrongPassword);
                if (!(await users.AddLoginAsync(account, login)).Succeeded) return Refuse(expired);
            }
            else
            {
                var username = body.Username?.Trim() ?? "";
                if (!AccountRules.IsUsername(username)) return Refuse(AccountErrors.BadUsername);
                account = new Account { Email = email, UserName = username, DisplayName = username };
                var created = await users.CreateAsync(account);
                if (!created.Succeeded) return Refuse(ErrorFor(created));
                if (!(await users.AddLoginAsync(account, login)).Succeeded)
                {
                    await users.DeleteAsync(account); // nobody could ever sign in to it
                    return Refuse(expired);
                }
                log.LogInformation("Account created with {Provider} in the app.", provider);
            }
        }
        return SignIn(await signIn.CreateUserPrincipalAsync(account), IdentityConstants.BearerScheme);
    }

    public const string AppleProvider = "Apple";

    /// <summary>The ticket for who came back: their linked account, or the login to link or make one with.</summary>
    private async Task<OutsideSignIn> OutsideAsync(IDataProtectionProvider protection, string provider, string key, string email, string? givenName)
    {
        var tickets = Tickets(protection);
        if (await users.FindByLoginAsync(provider, key) is { } linked)
            return new(tickets.Protect($"account\n{linked.Id}\n", TicketLife), email, linked.UserName ?? "", true);
        var has = await users.FindByEmailAsync(email) is not null;
        return new(tickets.Protect($"{provider}\n{key}\n{email}", TicketLife), email, has ? "" : await SuggestUsernameAsync(givenName), has);
    }

    private async Task<Account?> AccountOf(IDataProtectionProvider protection, string ticket) =>
        ReadTicket(protection, ticket) is ("account", { } id, _) ? await users.FindByIdAsync(id) : null;

    /// <summary>The ticket's three lines, or nulls when it is not ours or too old.</summary>
    private static (string? Provider, string? Key, string? Email) ReadTicket(IDataProtectionProvider protection, string? ticket)
    {
        try
        {
            return Tickets(protection).Unprotect(ticket ?? "").Split('\n') is [var provider, var key, var email] ? (provider, key, email) : default;
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return default;
        }
    }
}
