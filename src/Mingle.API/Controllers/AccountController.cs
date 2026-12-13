using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.DAL.Entities;

namespace Mingle.API.Controllers;

/// <summary>
/// Accounts: sign up with email, username and password, or with Google; sign in with either; stay signed in on this phone (a
/// secure cookie). The email is stored for confirming it and resetting a forgotten password later; nothing is sent yet.
/// </summary>
[ApiController]
[Route("api/account")]
public sealed class AccountController(UserManager<Account> users, SignInManager<Account> signIn, UserDeckStore decks,
    CardPlayStore cardPlays, ProfileStore profiles, TimeProvider clock, ILogger<AccountController> log) : ControllerBase
{
    public const string Policy = "account";
    public const int MinPassword = AccountRules.MinPassword;
    public const int MaxUsername = AccountRules.MaxUsername;

    /// <summary>Sign-ups and sign-ins per address: plenty for people, far too few for guessing passwords.</summary>
    public static void AddLimit(Microsoft.AspNetCore.RateLimiting.RateLimiterOptions options) =>
        options.AddPolicy(Policy, http => RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(10) }));

    /// <summary>The signed-in player, or 204 when nobody is signed in on this phone.</summary>
    [HttpGet("me")]
    public async Task<IActionResult> Me() =>
        await CurrentAsync() is { } me ? Ok(Info(me)) : NoContent();

    [HttpPost("register")]
    [EnableRateLimiting(Policy)]
    public async Task<IActionResult> Register(RegisterRequest body)
    {
        var email = body.Email?.Trim() ?? "";
        var username = body.Username?.Trim() ?? "";
        if (AccountRules.SignUpProblems(email, username, body.Password ?? "") is [var problem, ..]) return Refuse(problem);
        if (await users.FindByEmailAsync(email) is not null) return Refuse(AccountErrors.EmailTaken);
        if (await users.FindByNameAsync(username) is not null) return Refuse(AccountErrors.UsernameTaken);

        var account = new Account { Email = email, UserName = username, DisplayName = username };
        var created = await users.CreateAsync(account, body.Password!);
        if (!created.Succeeded) return Refuse(ErrorFor(created));
        await signIn.SignInAsync(account, isPersistent: true);
        log.LogInformation("Account created.");
        return Ok(Info(account));
    }

    [HttpPost("login")]
    [EnableRateLimiting(Policy)]
    public async Task<IActionResult> Login(LoginRequest body)
    {
        var login = body.Login?.Trim() ?? "";
        var account = login.Contains('@') ? await users.FindByEmailAsync(login) : await users.FindByNameAsync(login);
        if (account is null) return Refuse(AccountErrors.WrongLogin);
        var result = await signIn.CheckPasswordSignInAsync(account, body.Password ?? "", lockoutOnFailure: true);
        if (result.IsLockedOut) return Refuse(AccountErrors.Locked);
        if (!result.Succeeded) return Refuse(AccountErrors.WrongLogin);
        await signIn.SignInAsync(account, isPersistent: true);
        return Ok(Info(account));
    }

    /// <summary>Whether Google sign-in is set up and, right after Google's page, who came back and has no linked account yet.</summary>
    [HttpGet("google/state")]
    public async Task<IActionResult> Google([FromServices] IAuthenticationSchemeProvider schemes)
    {
        if (await schemes.GetSchemeAsync(GoogleDefaults.AuthenticationScheme) is null) return Ok(new GoogleState(false));
        if (await signIn.GetExternalLoginInfoAsync() is not { } google || google.Principal.FindFirstValue(ClaimTypes.Email) is not { } email)
            return Ok(new GoogleState(true));
        return await users.FindByEmailAsync(email) is not null
            ? Ok(new GoogleState(true, email, HasAccount: true))
            : Ok(new GoogleState(true, email, await SuggestUsernameAsync(google.Principal)));
    }

    /// <summary>Off to Google's page. <paramref name="next"/> is the app's page to open afterwards.</summary>
    [HttpGet("google")]
    public async Task<IActionResult> ToGoogle(string? next, [FromServices] IAuthenticationSchemeProvider schemes)
    {
        if (await schemes.GetSchemeAsync(GoogleDefaults.AuthenticationScheme) is null) return NotFound();
        var properties = signIn.ConfigureExternalAuthenticationProperties(GoogleDefaults.AuthenticationScheme,
            "/api/account/google/back" + QueryString.Create("next", next ?? ""));
        properties.Items["next"] = next;
        return Challenge(properties, GoogleDefaults.AuthenticationScheme);
    }

    /// <summary>Back from Google: a linked account is signed in; anyone else finishes on the account page.</summary>
    [HttpGet("google/back")]
    public async Task<IActionResult> FromGoogle(string? next)
    {
        if (await signIn.GetExternalLoginInfoAsync() is not { } google) return Redirect(AfterGoogle("failed", next));
        if (await users.FindByLoginAsync(google.LoginProvider, google.ProviderKey) is { } account) await SignInFromGoogleAsync(account);
        return Redirect(AfterGoogle("done", next));
    }

    /// <summary>
    /// The first time with Google: a new account with the chosen username, or, when the email already has one, linked to
    /// it after its password. Mingle never checked that email, so matching it alone does not open the account.
    /// </summary>
    [HttpPost("google/finish")]
    [EnableRateLimiting(Policy)]
    public async Task<IActionResult> FinishGoogle(GoogleFinish body)
    {
        if (await signIn.GetExternalLoginInfoAsync() is not { } google || google.Principal.FindFirstValue(ClaimTypes.Email) is not { } email)
            return Refuse(AccountErrors.GoogleExpired);
        var account = await users.FindByEmailAsync(email);
        if (account is not null)
        {
            var result = await signIn.CheckPasswordSignInAsync(account, body.Password ?? "", lockoutOnFailure: true);
            if (result.IsLockedOut) return Refuse(AccountErrors.Locked);
            if (!result.Succeeded) return Refuse(AccountErrors.WrongPassword);
            if (!(await users.AddLoginAsync(account, google)).Succeeded) return Refuse(AccountErrors.GoogleExpired);
        }
        else
        {
            var username = body.Username?.Trim() ?? "";
            if (!AccountRules.IsUsername(username)) return Refuse(AccountErrors.BadUsername);
            account = new Account { Email = email, UserName = username, DisplayName = username };
            var created = await users.CreateAsync(account);
            if (!created.Succeeded) return Refuse(ErrorFor(created));
            if (!(await users.AddLoginAsync(account, google)).Succeeded)
            {
                await users.DeleteAsync(account); // nobody could ever sign in to it
                return Refuse(AccountErrors.GoogleExpired);
            }
            log.LogInformation("Account created with Google.");
        }
        await SignInFromGoogleAsync(account);
        return Ok(Info(account));
    }

    /// <summary>The account page after Google; the app itself checks that <paramref name="next"/> is one of its own pages.</summary>
    public static string AfterGoogle(string result, string? next) =>
        "/account" + QueryString.Create("google", result).Add("next", next ?? "");

    private async Task SignInFromGoogleAsync(Account account)
    {
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        await signIn.SignInAsync(account, isPersistent: true);
    }

    /// <summary>Their first name if it is free, else with a number; they can change it before the account is made.</summary>
    private async Task<string> SuggestUsernameAsync(ClaimsPrincipal google)
    {
        var name = new string([.. (google.FindFirstValue(ClaimTypes.GivenName) ?? "").Where(char.IsLetterOrDigit).Take(MaxUsername - 3)]);
        if (name.Length == 0) return "";
        return AccountRules.IsUsername(name) && await users.FindByNameAsync(name) is null ? name : name + Random.Shared.Next(100, 1000);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }

    /// <summary>Signs out on every phone: the other phones' cookies stop working within a minute.</summary>
    [Authorize]
    [HttpPost("logout-all")]
    public async Task<IActionResult> LogoutEverywhere()
    {
        if (await CurrentAsync() is not { } me) return Unauthorized();
        await users.UpdateSecurityStampAsync(me);
        await signIn.SignOutAsync();
        return NoContent();
    }

    /// <summary>Changes the name others see (the username stays as it is).</summary>
    [Authorize]
    [HttpPut("name")]
    public async Task<IActionResult> ChangeName(NameRequest body)
    {
        if (await CurrentAsync() is not { } me) return Unauthorized();
        var name = body.Name?.Trim() ?? "";
        if (!IsName(name)) return Refuse(AccountErrors.BadName);
        me.DisplayName = name;
        var changed = await users.UpdateAsync(me);
        return changed.Succeeded ? Ok(Info(me)) : Refuse(AccountErrors.BadName);
    }

    /// <summary>A shown name: 1 to 24 characters, spaces allowed inside, nothing invisible.</summary>
    public static bool IsName(string name) =>
        name.Length is >= 1 and <= MaxUsername && name == name.Trim() && !name.Any(char.IsControl);

    /// <summary>Deletes the account and its decks, after the password once more (with Google only, there is none to ask).</summary>
    [Authorize]
    [HttpPost("delete")]
    [EnableRateLimiting(Policy)]
    public async Task<IActionResult> Delete(DeleteAccountRequest body, CancellationToken ct)
    {
        if (await CurrentAsync() is not { } me) return Unauthorized();
        if (me.PasswordHash is not null && !await users.CheckPasswordAsync(me, body.Password ?? "")) return Refuse(AccountErrors.WrongPassword);
        await decks.DeleteOwnedAsync(me.Id, ct);
        await users.DeleteAsync(me);
        await signIn.SignOutAsync();
        log.LogInformation("Account deleted.");
        return NoContent();
    }

    /// <summary>The ids of the signed-in player's decks.</summary>
    [Authorize]
    [HttpGet("decks")]
    public async Task<IActionResult> Decks(CancellationToken ct) =>
        await CurrentAsync() is { } me ? Ok((await decks.OwnedAsync(me.Id, ct)).Select(id => id.ToString()).ToList()) : Unauthorized();

    /// <summary>Moves the decks this phone made (proven by their edit keys) into the account; answers with the account's decks.</summary>
    [Authorize]
    [HttpPost("decks/claim")]
    public async Task<IActionResult> Claim(List<DeckClaim> body, CancellationToken ct)
    {
        if (await CurrentAsync() is not { } me) return Unauthorized();
        var claims = (body ?? []).Where(c => Guid.TryParse(c.Id, out _) && !string.IsNullOrEmpty(c.EditKey))
            .Select(c => (Guid.Parse(c.Id), c.EditKey));
        await decks.ClaimAsync(me.Id, claims, ct);
        return Ok((await decks.OwnedAsync(me.Id, ct)).Select(id => id.ToString()).ToList());
    }

    /// <summary>The cards this account has played (online or on one phone), so a game on one phone deals new ones.</summary>
    [Authorize]
    [HttpGet("cards")]
    public async Task<IActionResult> Cards(CancellationToken ct)
    {
        if (AccountId(User) is not { } me) return Unauthorized();
        return Ok((await cardPlays.SeenAsync([me], ct)).Select(s => new PlayedCard(s.CardId, s.Last)).ToList());
    }

    /// <summary>Cards a game on one phone showed.</summary>
    [Authorize]
    [HttpPost("cards")]
    public async Task<IActionResult> RecordCards(List<string> body, CancellationToken ct)
    {
        if (AccountId(User) is not { } me) return Unauthorized();
        await cardPlays.RecordAsync([me], [.. (body ?? []).Take(MaxCardsAtOnce)], clock.GetUtcNow(), ct);
        return NoContent();
    }

    public const int MaxCardsAtOnce = 200;

    /// <summary>Start over: every card is new again.</summary>
    [Authorize]
    [HttpPost("cards/clear")]
    public async Task<IActionResult> ClearCards(CancellationToken ct)
    {
        if (AccountId(User) is not { } me) return Unauthorized();
        await cardPlays.ClearAsync(me, ct);
        return NoContent();
    }

    /// <summary>The "about you" answers.</summary>
    [Authorize]
    [HttpGet("profile")]
    public async Task<IActionResult> Profile(CancellationToken ct) =>
        AccountId(User) is { } me ? Ok(new ProfileAnswers(await profiles.GetAsync(me, ct))) : Unauthorized();

    /// <summary>Saves the answers (unknown ones are dropped) and returns what was kept.</summary>
    [Authorize]
    [HttpPut("profile")]
    public async Task<IActionResult> SaveProfile(ProfileAnswers body, CancellationToken ct) =>
        AccountId(User) is { } me ? Ok(new ProfileAnswers(await profiles.SaveAsync(me, body?.Answers, ct))) : Unauthorized();

    /// <summary>The account id of whoever is signed in on this request, or null.</summary>
    public static Guid? AccountId(ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private async Task<Account?> CurrentAsync() =>
        User.Identity?.IsAuthenticated == true ? await users.GetUserAsync(User) : null;

    private static AccountInfo Info(Account a) =>
        new(a.Id.ToString(), a.UserName ?? "", a.Email ?? "", a.DisplayName is { Length: > 0 } n ? n : a.UserName ?? "", a.PasswordHash is not null);

    private BadRequestObjectResult Refuse(string error) => BadRequest(new AccountError(error));

    /// <summary>Identity's refusals, in our few words.</summary>
    private static string ErrorFor(IdentityResult result)
    {
        var codes = result.Errors.Select(e => e.Code).ToHashSet();
        if (codes.Contains(nameof(IdentityErrorDescriber.DuplicateEmail))) return AccountErrors.EmailTaken;
        if (codes.Contains(nameof(IdentityErrorDescriber.DuplicateUserName))) return AccountErrors.UsernameTaken;
        if (codes.Contains(nameof(IdentityErrorDescriber.InvalidEmail))) return AccountErrors.BadEmail;
        if (codes.Contains(nameof(IdentityErrorDescriber.InvalidUserName))) return AccountErrors.BadUsername;
        if (codes.Contains(nameof(IdentityErrorDescriber.PasswordMismatch))) return AccountErrors.WrongPassword;
        return AccountErrors.WeakPassword;
    }
}
