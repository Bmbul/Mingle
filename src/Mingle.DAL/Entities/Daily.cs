namespace Mingle.DAL.Entities;

/// <summary>
/// A question everyone gets on the same day, answered with one tap. Table <c>daily_questions</c>; the admin approves
/// each one before it can come up.
/// </summary>
public sealed class DailyQuestion
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public LocalizedText Text { get; set; } = new();
    /// <summary>The answers to choose from, the same number in the same order in every language.</summary>
    public string[] OptionsHy { get; set; } = [];
    public string[] OptionsRu { get; set; } = [];
    public string[] OptionsEn { get; set; } = [];
    public bool Approved { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Which question a day has. Table <c>daily_days</c>; chosen when the first player asks for that day.</summary>
public sealed class DailyDay
{
    public DateOnly Day { get; set; }
    public Guid QuestionId { get; set; }
}

/// <summary>An account's answer to a day's question and the XP it gave. Table <c>daily_answers</c>.</summary>
public sealed class DailyAnswer
{
    public DateOnly Day { get; set; }
    public Guid AccountId { get; set; }
    public int Option { get; set; }
    public int Xp { get; set; }
    public int Coins { get; set; }
    public DateTimeOffset At { get; set; }
}

/// <summary>An emoji a friend left on someone's answer. Table <c>daily_reactions</c>. Not used since 2026-12-16; the table stays only for what it holds.</summary>
public sealed class DailyReaction
{
    public DateOnly Day { get; set; }
    /// <summary>Whose answer it is on.</summary>
    public Guid ToId { get; set; }
    public Guid FromId { get; set; }
    public string Emoji { get; set; } = "";
}
