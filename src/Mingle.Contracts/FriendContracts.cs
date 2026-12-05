using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mingle.Contracts;

/// <param name="Name">The name they show; <paramref name="Username"/> is their fixed handle.</param>
public sealed record FriendInfo(string Id, string Username, string Name);

/// <param name="Games">How many online games we played together.</param>
public sealed record PartnerInfo(string Id, string Username, string Name, int Games);

/// <param name="Incoming">Requests waiting for my answer.</param>
/// <param name="Outgoing">My requests waiting for theirs.</param>
/// <param name="PlayedWith">People I played with lately who are not friends yet: suggestions.</param>
public sealed record FriendsOverview(List<FriendInfo> Friends, List<FriendInfo> Incoming, List<FriendInfo> Outgoing, List<PartnerInfo> PlayedWith);

/// <summary>A friend request, by exact username or by account id (from "played with").</summary>
public sealed record FriendRequestBody(string? Username, string? Id);

/// <summary>What a friend request did: <c>sent</c>, <c>friends</c> (they had asked me), or an error.</summary>
public sealed record FriendRequestOutcome(string Result);

public sealed record InviteBody(string RoomCode, List<string> FriendIds);

public sealed record InviteInfo(string Id, string From, string RoomCode, DateTimeOffset CreatedAt);

/// <summary>Compile-time JSON for the friends API; the published browser app is trimmed.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(FriendsOverview))]
[JsonSerializable(typeof(FriendRequestBody))]
[JsonSerializable(typeof(FriendRequestOutcome))]
[JsonSerializable(typeof(InviteBody))]
[JsonSerializable(typeof(List<InviteInfo>))]
[JsonSerializable(typeof(int))]
public sealed partial class FriendJsonContext : JsonSerializerContext;
