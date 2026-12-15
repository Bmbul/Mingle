using Microsoft.AspNetCore.Identity;

namespace Mingle.DAL.Entities;

/// <summary>
/// A player's account: .NET Identity's user (username, email, lockout, password hash: none for an account made with Google), table <c>accounts</c>.
/// The email is kept for confirming it and resetting a forgotten password later; nothing is sent yet.
/// </summary>
public sealed class Account : IdentityUser<Guid>
{
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>The name others see (friends, rooms); the username is the fixed sign-in handle. Starts as the username.</summary>
    public string DisplayName { get; set; } = "";

    /// <summary>The "about you" answers as JSON (question id → answers), used to make AI-written cards personal.</summary>
    public string Profile { get; set; } = "{}";

    // The looks put on from the shop, as values (see ShopItem.Value), so they show without the shop; null is the plain look.
    public string? LookIcon { get; set; }
    public string? LookColor { get; set; }
    public string? LookFrame { get; set; }
    public string? LookBackground { get; set; }
}
