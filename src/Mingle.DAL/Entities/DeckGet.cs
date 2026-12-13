namespace Mingle.DAL.Entities;

/// <summary>
/// An account that got a shared deck. Table <c>deck_gets</c>; one row per deck and account, kept (with
/// <see cref="Kept"/> off) when they take the deck off their list, so the owner's count stands.
/// </summary>
public sealed class DeckGet
{
    public Guid DeckId { get; set; }
    public Guid AccountId { get; set; }
    public DateTimeOffset At { get; set; }
    public bool Kept { get; set; }
}

/// <summary>An account that likes a shared deck. Table <c>deck_likes</c>; the row goes when they take the like back.</summary>
public sealed class DeckLike
{
    public Guid DeckId { get; set; }
    public Guid AccountId { get; set; }
    public DateTimeOffset At { get; set; }
}

/// <summary>An account's report of a shared deck, for the admin to look at. Table <c>deck_reports</c>; one per deck and account.</summary>
public sealed class DeckReport
{
    public Guid DeckId { get; set; }
    public Guid AccountId { get; set; }
    public DateTimeOffset At { get; set; }
}
