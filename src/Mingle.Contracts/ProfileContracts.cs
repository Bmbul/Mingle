using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mingle.Contracts;

/// <summary>A player's answers: question id → the answers picked.</summary>
public sealed record ProfileAnswers(Dictionary<string, List<string>> Answers);

/// <summary>Compile-time JSON for the profile; the published app is trimmed.</summary>
/// <summary>Everything the profile page shows, in one call.</summary>
/// <param name="Leaders">This week's top three and my place; null when leaderboards are switched off.</param>
public sealed record ProfileOverview(Dictionary<string, List<string>> Answers, FriendsOverview Friends, int Xp, Progress Progress, List<LeaderRow>? Leaders);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ProfileAnswers))]
[JsonSerializable(typeof(ProfileOverview))]
[JsonSerializable(typeof(Dictionary<string, List<string>>))]
public sealed partial class ProfileJsonContext : JsonSerializerContext;
