using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mingle.Contracts;

/// <summary>The signed-in player: the fixed username they sign in with, and the name others see.</summary>
public sealed record AccountInfo(string Id, string Username, string Email, string Name);

public sealed record RegisterRequest(string Email, string Username, string Password);

/// <param name="Login">The email or the username.</param>
public sealed record LoginRequest(string Login, string Password);

/// <summary>The name others see; the username cannot change.</summary>
public sealed record NameRequest(string Name);

/// <summary>Deleting the account asks for the password once more.</summary>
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
}

/// <summary>A refused account call: one of <see cref="AccountErrors"/>.</summary>
public sealed record AccountError(string Error);

/// <summary>Compile-time JSON for the account API; the published browser app is trimmed.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(AccountInfo))]
[JsonSerializable(typeof(RegisterRequest))]
[JsonSerializable(typeof(LoginRequest))]
[JsonSerializable(typeof(NameRequest))]
[JsonSerializable(typeof(DeleteAccountRequest))]
[JsonSerializable(typeof(List<DeckClaim>))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(AccountError))]
[JsonSerializable(typeof(List<PlayedCard>))]
public sealed partial class AccountJsonContext : JsonSerializerContext;
