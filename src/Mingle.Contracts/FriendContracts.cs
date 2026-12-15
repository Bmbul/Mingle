using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mingle.Contracts;

/// <param name="Name">The name they show; <paramref name="Username"/> is their fixed handle.</param>
public sealed record FriendInfo(string Id, string Username, string Name, Look? Look = null);

/// <param name="Games">How many online games we played together.</param>
/// <param name="Incoming">Requests waiting for my answer.</param>
/// <param name="Outgoing">My requests waiting for theirs.</param>
public sealed record FriendsOverview(List<FriendInfo> Friends, List<FriendInfo> Incoming, List<FriendInfo> Outgoing);

/// <summary>A friend request, by exact username or by account id (from "played with").</summary>
public sealed record FriendRequestBody(string? Username, string? Id);

/// <summary>What a friend request did: <c>sent</c>, <c>friends</c> (they had asked me), or an error.</summary>
public sealed record FriendRequestOutcome(string Result);

public sealed record InviteBody(string RoomCode, List<string> FriendIds);

public sealed record InviteInfo(string Id, string From, string RoomCode, DateTimeOffset CreatedAt);

/// <summary>My friend link (valid for a week) and its QR code as an SVG picture.</summary>
public sealed record FriendLink(string Url, string QrSvg);

/// <summary>Whose friend link this is.</summary>
public sealed record FriendLinkOwner(string Name, string Username);

/// <summary>A place on a leaderboard; every player has their own, starting at 1.</summary>
/// <param name="Value">XP, or games finished this week.</param>
public sealed record LeaderRow(string Name, int Value, int Rank, bool Me, Look? Look = null);

/// <summary>Compile-time JSON for the friends API; the published browser app is trimmed.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(FriendsOverview))]
[JsonSerializable(typeof(List<FriendInfo>))]
[JsonSerializable(typeof(FriendRequestBody))]
[JsonSerializable(typeof(FriendRequestOutcome))]
[JsonSerializable(typeof(InviteBody))]
[JsonSerializable(typeof(List<InviteInfo>))]
[JsonSerializable(typeof(FriendLink))]
[JsonSerializable(typeof(FriendLinkOwner))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(List<LeaderRow>))]
public sealed partial class FriendJsonContext : JsonSerializerContext;
