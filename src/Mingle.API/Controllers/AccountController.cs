using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.DAL.Entities;

namespace Mingle.API.Controllers;

/// <summary>
/// Accounts: sign up with email, username and password; sign in with either; stay signed in on this phone (a
/// secure cookie). The email is stored for confirming it and resetting a forgotten password later; nothing is sent yet.
/// </summary>
[ApiController]
[Route("api/account")]
public sealed class AccountController(UserManager<Account> users, SignInManager<Account> signIn, UserDeckStore decks,
    CardPlayStore cardPlays, ProfileStore profiles, TimeProvider clock, ILogger<AccountController> log) : ControllerBase
{
    public const string Policy = "account";
    public const int MinPassword = 8;
    public const int MinUsername = 3, MaxUsername = 24;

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
        if (!IsEmail(email)) return Refuse(AccountErrors.BadEmail);
        if (!IsUsername(username)) return Refuse(AccountErrors.BadUsername);
        if ((body.Password ?? "").Length < MinPassword) return Refuse(AccountErrors.WeakPassword);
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

    /// <summary>Deletes the account and its decks, after the password once more.</summary>
    [Authorize]
    [HttpPost("delete")]
    [EnableRateLimiting(Policy)]
    public async Task<IActionResult> Delete(DeleteAccountRequest body, CancellationToken ct)
    {
        if (await CurrentAsync() is not { } me) return Unauthorized();
        if (!await users.CheckPasswordAsync(me, body.Password ?? "")) return Refuse(AccountErrors.WrongPassword);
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
        new(a.Id.ToString(), a.UserName ?? "", a.Email ?? "", a.DisplayName is { Length: > 0 } n ? n : a.UserName ?? "");

    private BadRequestObjectResult Refuse(string error) => BadRequest(new AccountError(error));

    /// <summary>Letters of any alphabet, digits and . _ -, no spaces: "Ani", "Արման_7".</summary>
    public static bool IsUsername(string name) =>
        name.Length is >= MinUsername and <= MaxUsername && name.All(c => char.IsLetterOrDigit(c) || c is '.' or '_' or '-');

    public static bool IsEmail(string email) =>
        email.Length is > 3 and <= 254 && email.IndexOf('@') is > 0 && email.IndexOf('@') == email.LastIndexOf('@')
        && email.LastIndexOf('.') > email.IndexOf('@') + 1 && !email.Contains(' ') && !email.EndsWith('.');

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
