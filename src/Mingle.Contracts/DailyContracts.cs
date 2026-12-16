using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mingle.Contracts;

/// <summary>Days in a row with the daily question answered or a game finished; one missed day a week is forgiven.</summary>
/// <param name="Today">Today already counts; otherwise the streak waits for something today.</param>
public sealed record StreakInfo(int Current, int Best, bool Today);

/// <summary>One badge and how far along it is.</summary>
/// <param name="Level">How many of its steps are reached; 0 when not earned yet.</param>
/// <param name="Next">What the next step needs; the last step's number when all are reached.</param>
/// <param name="Reached">The highest step reached, 0 for none.</param>
/// <param name="Steps">How many steps it has.</param>
public sealed record BadgeInfo(string Id, int Level, int Have, int Next, int Reached, int Steps);

/// <summary>An account's streak and badges.</summary>
/// <param name="Cards">Different cards played, so the profile needn't load the whole list to count it.</param>
public sealed record Progress(StreakInfo Streak, List<BadgeInfo> Badges, int Cards = 0);

/// <summary>A friend as their profile shows them, for friends only. What they told about themselves is not here.</summary>
/// <param name="Games">Games they finished.</param>
/// <param name="Badges">All of them; how far along the missing ones are is not told.</param>
/// <param name="Together">Online games we both finished.</param>
/// <param name="Decks">Decks they share with everyone.</param>
public sealed record FriendProfile(string Id, string Username, string Name, int Xp, int Games, StreakInfo Streak, List<BadgeInfo> Badges, int Together, List<SharedDeckInfo> Decks, Look? Look = null);

/// <summary>A friend's answer to a daily question.</summary>
/// <param name="Reaction">The emoji I left on it, if any.</param>
public sealed record FriendAnswer(string Id, string Username, string Name, int Option, string? Reaction, Look? Look = null);

/// <summary>An emoji a friend left on my answer.</summary>
public sealed record ReactionInfo(string Name, string Emoji);

/// <summary>A day's question. The answers are empty until I have answered it myself.</summary>
/// <param name="Text">By language code.</param>
/// <param name="Mine">My answer's index.</param>
/// <param name="Counts">How many chose each option, among everyone.</param>
public sealed record DailyDay(DateOnly Day, Dictionary<string, string> Text, Dictionary<string, List<string>> Options,
    int? Mine, List<int> Counts, List<FriendAnswer> Friends, List<ReactionInfo> Reactions);

/// <summary>What answering gives on seven days in a row.</summary>
/// <param name="Day">Which of them today is, from 1.</param>
/// <param name="Xp">What each of them gives me: known ahead, so the screen can tell.</param>
public sealed record RewardWeek(int Day, List<int> Xp);

/// <param name="Today">Null when the admin has no questions ready.</param>
/// <param name="Yesterday">Only when I answered it.</param>
/// <param name="Streak">Null for a guest.</param>
/// <param name="Gain">What answering just now gave.</param>
/// <param name="Week">Null for a guest.</param>
public sealed record DailyState(DailyDay? Today, DailyDay? Yesterday = null, StreakInfo? Streak = null, XpGain? Gain = null, RewardWeek? Week = null);

/// <param name="Day">The day of the question on the screen, so an answer sent after midnight does not go to the next one.</param>
public sealed record DailyAnswerBody(DateOnly Day, int Option);

/// <param name="Emoji">One of <see cref="DailyRules.Emojis"/>, or null to take it back.</param>
public sealed record DailyReactionBody(DateOnly Day, string FriendId, string? Emoji);

public static class DailyRules
{
    public static readonly IReadOnlyList<string> Emojis = ["❤️", "😂", "😮", "🔥", "👏"];
    public const int MinOptions = 2, MaxOptions = 4, RewardDays = 7;

    /// <summary>The day in Armenia, the same as the server's MingleDay: the app checks that a question it saved is still today's.</summary>
    public static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(4)).Date);
}

/// <summary>Compile-time JSON for the daily question and profiles; the published browser app is trimmed.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(DailyState))]
[JsonSerializable(typeof(DailyAnswerBody))]
[JsonSerializable(typeof(DailyReactionBody))]
[JsonSerializable(typeof(Progress))]
[JsonSerializable(typeof(FriendProfile))]
public sealed partial class DailyJsonContext : JsonSerializerContext;
