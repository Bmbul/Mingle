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

/// <summary>A starter deck in the admin list.</summary>
public sealed record AdminDeckSummary(string Id, Dictionary<string, string> Names, int Cards, string Game);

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
public sealed partial class AdminJsonContext : JsonSerializerContext;
