namespace Mingle.DAL.Entities;

/// <summary>
/// A friend request, and once accepted a friendship (both ways). Table <c>friendships</c>; one row per pair of accounts.
/// </summary>
public sealed class Friendship
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid RequesterId { get; set; }
    public Guid AddresseeId { get; set; }
    public bool Accepted { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Two accounts played an online game together: how often and when last. Table <c>play_partners</c>, one row each way.</summary>
public sealed class PlayPartner
{
    public Guid AccountId { get; set; }
    public Guid PartnerId { get; set; }
    public int Games { get; set; }
    public DateTimeOffset LastPlayedAt { get; set; }
}

/// <summary>An invitation to an online room, from one friend to another. Table <c>room_invites</c>; shown for a couple of hours.</summary>
public sealed class RoomInvite
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid FromId { get; set; }
    public Guid ToId { get; set; }
    public string RoomCode { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
