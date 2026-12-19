using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mingle.Contracts;

/// <summary>The signed-in player: the fixed username they sign in with, and the name others see.</summary>
/// <param name="HasPassword">False for an account made with Google.</param>
public sealed record AccountInfo(string Id, string Username, string Email, string Name, bool HasPassword, Look? Look = null);

/// <param name="On">This server can sign in with Google.</param>
/// <param name="Email">Who just came back from Google and still has to finish; null for nobody.</param>
/// <param name="Username">A suggestion for their new account.</param>
/// <param name="HasAccount">The email already has an account: its password links the two.</param>
/// <param name="CanReset">This server can send email, so a forgotten password can be replaced.</param>
public sealed record GoogleState(bool On, string? Email = null, string? Username = null, bool HasAccount = false, bool CanReset = false);

/// <summary>The last step with Google: a username for a new account, or the password of the one to link.</summary>
public sealed record GoogleFinish(string? Username, string? Password);

/// <summary>The phone apps' Apple sign-in: the identity token Apple gave the app, and the first name it gave the first time.</summary>
public sealed record AppleSignIn(string? IdentityToken, string? GivenName);

/// <summary>
/// The phone apps' sign-in with Google or Apple, when no account is linked yet: <paramref name="Ticket"/> carries who
/// came back for a few minutes; <paramref name="HasAccount"/> says the email already has an account, whose password
/// links it; otherwise <paramref name="Username"/> is a suggestion for the new account.
/// </summary>
public sealed record OutsideSignIn(string Ticket, string Email, string Username, bool HasAccount);

/// <summary>Finishing it: the ticket, and the username for a new account or the password of the one the email has.</summary>
public sealed record OutsideFinish(string? Ticket, string? Username, string? Password);

public sealed record RegisterRequest(string Email, string Username, string Password);

/// <param name="Login">The email or the username.</param>
public sealed record LoginRequest(string Login, string Password);
public sealed record RefreshRequest(string RefreshToken);

/// <summary>Asks for an email with a link to choose a new password.</summary>
/// <param name="Login">The email or the username.</param>
/// <param name="Lang">The language to write the email in.</param>
public sealed record ForgotRequest(string Login, string Lang);

/// <summary>A new password, with the account and the token from the emailed link.</summary>
public sealed record ResetRequest(string Id, string Token, string Password);

/// <summary>The name others see; the username cannot change.</summary>
public sealed record NameRequest(string Name);

/// <summary>Deleting the account asks for the password once more; empty when the account has none.</summary>
public sealed record DeleteAccountRequest(string Password);

/// <summary>A deck this phone made, with its edit key, to move into the account.</summary>
public sealed record DeckClaim(string Id, string EditKey);

/// <summary>A card this account has played, and when last.</summary>
public sealed record PlayedCard(string Id, DateTimeOffset Last);

/// <summary>Why an account call was refused; the client shows it in the player's language.</summary>
public static class AccountErrors
{
    public const string BadEmail = "bad-email";
    public const string BadUsername = "bad-username";
    public const string BadName = "bad-name";
    public const string WeakPassword = "weak-password";
    public const string EmailTaken = "email-taken";
    public const string UsernameTaken = "username-taken";
    public const string WrongLogin = "wrong-login";
    public const string WrongPassword = "wrong-password";
    public const string Locked = "locked";
    public const string GoogleExpired = "google";
    public const string AppleExpired = "apple";
    public const string BadLink = "bad-link";
}

/// <summary>The sign-up rules, the same on the phone (to show every problem at once) and on the server.</summary>
public static class AccountRules
{
    public const int MinPassword = 8;
    public const int MinUsername = 3, MaxUsername = 24;

    /// <summary>Letters of any alphabet, digits and . _ -, no spaces: "Ani", "Արման_7".</summary>
    public static bool IsUsername(string name) =>
        name.Length is >= MinUsername and <= MaxUsername && name.All(c => char.IsLetterOrDigit(c) || c is '.' or '_' or '-');

    public static bool IsEmail(string email) =>
        email.Length is > 3 and <= 254 && email.IndexOf('@') is > 0 && email.IndexOf('@') == email.LastIndexOf('@')
        && email.LastIndexOf('.') > email.IndexOf('@') + 1 && !email.Contains(' ') && !email.EndsWith('.');

    public static bool IsPassword(string password) => password.Length >= MinPassword && !string.IsNullOrWhiteSpace(password);

    /// <summary>Every problem with a sign-up, as <see cref="AccountErrors"/> codes, in the order of the form.</summary>
    public static List<string> SignUpProblems(string email, string username, string password)
    {
        var problems = new List<string>();
        if (!IsEmail(email.Trim())) problems.Add(AccountErrors.BadEmail);
        if (!IsUsername(username.Trim())) problems.Add(AccountErrors.BadUsername);
        if (!IsPassword(password)) problems.Add(AccountErrors.WeakPassword);
        return problems;
    }
}

/// <summary>A refused account call: one of <see cref="AccountErrors"/>.</summary>
public sealed record AccountError(string Error);

/// <summary>Compile-time JSON for the account API; the published browser app is trimmed.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(AccountInfo))]
[JsonSerializable(typeof(RegisterRequest))]
[JsonSerializable(typeof(LoginRequest))]
[JsonSerializable(typeof(ForgotRequest))]
[JsonSerializable(typeof(ResetRequest))]
[JsonSerializable(typeof(NameRequest))]
[JsonSerializable(typeof(DeleteAccountRequest))]
[JsonSerializable(typeof(List<DeckClaim>))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(GoogleState))]
[JsonSerializable(typeof(GoogleFinish))]
[JsonSerializable(typeof(AccountError))]
[JsonSerializable(typeof(List<PlayedCard>))]
[JsonSerializable(typeof(XpState))]
[JsonSerializable(typeof(XpGain))]
[JsonSerializable(typeof(FinishedGame))]
public sealed partial class AccountJsonContext : JsonSerializerContext;
