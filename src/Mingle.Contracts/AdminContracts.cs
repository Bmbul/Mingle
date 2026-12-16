using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mingle.Contracts;

/// <summary>
/// A deck on its way into the game through the admin panel: read from an Excel sheet, checked, maybe reviewed
/// by AI and edited, then published as a starter deck. Languages are keyed by code ("hy", "ru", "en").
/// </summary>
public sealed class AdminDeck
{
    /// <summary>The starter deck this one replaces (an exported deck), or null for a new deck.</summary>
    public string? Id { get; set; }

    /// <summary>The Excel sheet it came from, for messages.</summary>
    public string Sheet { get; set; } = "";

    public Dictionary<string, string> Names { get; set; } = [];
    public List<AdminCard> Cards { get; set; } = [];

    /// <summary>Problems with the deck as a whole (no name, mixed games…).</summary>
    public List<AdminIssue> Issues { get; set; } = [];

    [JsonIgnore] public bool CanPublish => Issues.All(i => !i.IsError) && Cards.Count > 0 && Cards.All(c => c.Issues.All(i => !i.IsError));
}

public sealed class AdminCard
{
    /// <summary>The card this row updates (an exported card), or null for a new card.</summary>
    public string? Id { get; set; }

    /// <summary>The Excel row, for messages; 0 for a card added in the panel.</summary>
    public int Row { get; set; }

    public string Kind { get; set; } = "";
    public int Depth { get; set; } = 1;
    public List<string> Topics { get; set; } = [];
    public Dictionary<string, string> Text { get; set; } = [];
    public Dictionary<string, List<string>> Options { get; set; } = [];
    public List<AdminIssue> Issues { get; set; } = [];

    /// <summary>The admin's tag: see <see cref="AdminTags"/>; null for a card nobody has tagged yet.</summary>
    public string? Tag { get; set; }

    /// <summary>The admin's note on the card (what to improve, which language is off).</summary>
    public string? Note { get; set; }

    /// <summary>What the AI review said, once it has run.</summary>
    public AdminReview? Review { get; set; }
}

/// <param name="IsError">An error blocks publishing; a warning is for the admin to judge.</param>
public sealed record AdminIssue(bool IsError, string Message, string? Lang = null);

/// <summary>
/// The AI's view of one card. <see cref="Text"/> and <see cref="Options"/> hold the full card as the AI would
/// publish it: the original where it was fine, a better version where not, and translations it added.
/// </summary>
public sealed class AdminReview
{
    /// <summary>"good", "improve" or "drop".</summary>
    public string Verdict { get; set; } = "good";

    /// <summary>One or two sentences on what is wrong or what changed.</summary>
    public string Note { get; set; } = "";

    public Dictionary<string, string> Text { get; set; } = [];
    public Dictionary<string, List<string>> Options { get; set; } = [];

    /// <summary>Languages the AI translated because the card did not have them.</summary>
    public List<string> Translated { get; set; } = [];
}

/// <summary>What an uploaded Excel file held.</summary>
public sealed class AdminImport
{
    public List<AdminDeck> Decks { get; set; } = [];

    /// <summary>Problems with the file itself (not a workbook, no deck sheets).</summary>
    public List<string> Errors { get; set; } = [];
}

/// <summary>The tags an admin gives cards. "remove" takes a card out of every game.</summary>
public static class AdminTags
{
    public const string Good = "good";
    public const string Improve = "improve";
    public const string Language = "language";
    public const string Remove = "remove";

    public static readonly string[] All = [Good, Improve, Language, Remove];

    /// <summary>The tag a cell or a request means ("needs improvement", "Language issue"…), or null when it means none.</summary>
    public static bool TryParse(string? value, out string? tag)
    {
        tag = null;
        var v = (value ?? "").Trim().ToLowerInvariant();
        if (v.Length == 0 || v is "untagged" or "none" or "-") return true;
        tag = v switch
        {
            "good" or "ok" => Good,
            "improve" or "needs improvement" or "needs work" or "improvement" => Improve,
            "language" or "language issue" or "lang" or "translation" => Language,
            "remove" or "removed" or "delete" or "drop" => Remove,
            _ => null,
        };
        return tag is not null;
    }
}

/// <summary>A starter deck in the admin list, with how many of its cards carry each tag.</summary>
public sealed record AdminDeckSummary(string Id, Dictionary<string, string> Names, int Cards, string Game,
    int Untagged = 0, int Good = 0, int Improve = 0, int Language = 0, int Remove = 0);

/// <summary>Tags one card; a null tag clears it.</summary>
public sealed record AdminCardTag(string? Tag, string? Note);

/// <summary>A deck a player shared with everyone, and how many players reported it.</summary>
public sealed record AdminSharedDeck(string Id, Dictionary<string, string> Names, string Game, int Cards, string Owner, int Gets, int Reports, bool Hidden);

/// <summary>How often a game was finished: in online rooms, on one phone, by how many accounts, and when last.</summary>
public sealed record AdminGameCount(string Game, int Online, int Phone, int Players, DateTimeOffset Last);

/// <summary>A daily question in three languages (by code), with the answers to choose from.</summary>
/// <param name="Id">Null for a new one.</param>
/// <param name="Approved">Only approved ones come up.</param>
/// <param name="Used">The last day it was asked; null when it never was.</param>
public sealed record AdminDailyQuestion(string? Id, Dictionary<string, string> Text, Dictionary<string, List<string>> Options, bool Approved,
    DateOnly? Used = null, int Answers = 0);

/// <summary>A pair of decks to win from a Monday on, and how many players chose each.</summary>
/// <param name="Id">Null for a new one.</param>
public sealed record AdminPrize(string? Id, DateOnly StartsOn, string FirstId, string SecondId, int First = 0, int Second = 0);

/// <summary>A shop item and how many bought it.</summary>
/// <param name="Id">Null for a new one.</param>
/// <param name="Hidden">Not for sale; those who bought it keep it.</param>
/// <param name="Soon">Hidden, but shown in the shop as coming soon.</param>
public sealed record AdminShopItem(string? Id, string Kind, string Value, int Price, int Order, bool Hidden, int Bought = 0, int Rarity = 0, bool Soon = false);

public sealed record AdminPublished(string Id);

/// <summary>The AI review of a deck, card by card in the deck's order.</summary>
public sealed class AdminReviewResult
{
    public List<AdminReview?> Cards { get; set; } = [];
}

/// <summary>Compile-time JSON for the admin API; the published browser app is trimmed.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(AdminDeck))]
[JsonSerializable(typeof(AdminImport))]
[JsonSerializable(typeof(AdminReviewResult))]
[JsonSerializable(typeof(AdminPublished))]
[JsonSerializable(typeof(List<AdminDeckSummary>))]
[JsonSerializable(typeof(AdminCardTag))]
[JsonSerializable(typeof(List<AdminSharedDeck>))]
[JsonSerializable(typeof(List<AdminGameCount>))]
[JsonSerializable(typeof(List<AdminDailyQuestion>))]
[JsonSerializable(typeof(List<AdminPrize>))]
[JsonSerializable(typeof(List<AdminShopItem>))]
[JsonSerializable(typeof(AdminShopItem))]
[JsonSerializable(typeof(GameConfig))]
public sealed partial class AdminJsonContext : JsonSerializerContext;
