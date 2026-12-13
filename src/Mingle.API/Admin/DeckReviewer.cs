using System.Text;
using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Options;
using Mingle.API.Ai;
using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.API.Admin;

/// <summary>Reads every card of a deck like a careful editor and says what to keep, fix or drop.</summary>
public interface IDeckReviewer
{
    bool IsAvailable { get; }
    Task<AdminReviewResult> ReviewAsync(AdminDeck deck, CancellationToken ct);

    /// <summary>One answer of the review model as JSON in the given shape.</summary>
    /// <param name="what">For the log and the error.</param>
    Task<string> AskAsync(string system, string message, Dictionary<string, JsonElement> schema, string what, CancellationToken ct);
}

public sealed class NoDeckReviewer : IDeckReviewer
{
    public bool IsAvailable => false;
    public Task<AdminReviewResult> ReviewAsync(AdminDeck deck, CancellationToken ct) =>
        throw new CardWriterException("AI review is off: the server has no Anthropic API key.");
    public Task<string> AskAsync(string system, string message, Dictionary<string, JsonElement> schema, string what, CancellationToken ct) =>
        throw new CardWriterException("The AI is off: the server has no Anthropic API key.");
}

/// <summary>
/// Reviews a deck with Claude in one structured call: a verdict, a short note and the full card as it should be
/// published (translations added where a language was missing). Uses the review model (Claude Opus 5.5 by
/// default), with server-side fallbacks so a rare refusal is answered by another model instead of failing.
/// </summary>
public sealed class ClaudeDeckReviewer(AnthropicClient client, IOptions<AiOptions> options, ILogger<ClaudeDeckReviewer> log) : IDeckReviewer
{
    public const int MaxCardsPerCall = 60;

    public bool IsAvailable => true;

    public async Task<AdminReviewResult> ReviewAsync(AdminDeck deck, CancellationToken ct)
    {
        var result = new AdminReviewResult { Cards = [.. deck.Cards.Select(_ => (AdminReview?)null)] };
        // Long decks go in parts, so one answer never runs out of room.
        for (var start = 0; start < deck.Cards.Count; start += MaxCardsPerCall)
        {
            var part = deck.Cards.Skip(start).Take(MaxCardsPerCall).ToList();
            var reviews = await ReviewPartAsync(deck, part, start, ct);
            foreach (var (index, review) in reviews)
                if (index >= start && index < start + part.Count) result.Cards[index] = review;
        }
        return result;
    }

    private async Task<List<(int Index, AdminReview Review)>> ReviewPartAsync(AdminDeck deck, List<AdminCard> cards, int first, CancellationToken ct) =>
        ReviewPrompt.Parse(await AskAsync(ReviewPrompt.System, ReviewPrompt.UserMessage(deck, cards, first), ReviewPrompt.Schema(),
            $"review of {cards.Count} cards of '{deck.Sheet}'", ct), cards, first);

    public async Task<string> AskAsync(string system, string message, Dictionary<string, JsonElement> schema, string what, CancellationToken ct)
    {
        var settings = options.Value;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Max(settings.TimeoutSeconds, 300)));

        var parameters = new MessageCreateParams
        {
            Model = settings.ReviewModel,
            MaxTokens = 64000,
            System = system,
            OutputConfig = new BetaOutputConfig
            {
                Effort = settings.ReviewEffort.ToLowerInvariant() switch
                {
                    "low" => Effort.Low,
                    "high" => Effort.High,
                    _ => Effort.Medium,
                },
                Format = new BetaJsonOutputFormat { Schema = schema },
            },
            Messages = [new BetaUserMessageParam { Content = message }],
            Betas = [AnthropicBeta.ServerSideFallback2026_07_01],
            Fallbacks = new Default(),
        };

        var json = new StringBuilder();
        long inputTokens = 0, outputTokens = 0;
        string? stopReason = null;
        var started = DateTimeOffset.UtcNow;
        try
        {
            await foreach (var streamEvent in client.Beta.Messages.CreateStreaming(parameters, timeout.Token))
            {
                if (streamEvent.TryPickContentBlockDelta(out var delta) && delta.Delta.TryPickText(out var text))
                    json.Append(text.Text);
                else if (streamEvent.TryPickStart(out var start))
                    inputTokens = start.Message.Usage.InputTokens;
                else if (streamEvent.TryPickDelta(out var end))
                {
                    outputTokens = end.Usage.OutputTokens;
                    stopReason = end.Delta.StopReason?.ToString();
                }
            }
        }
        catch (Exception ex) when (ex is AnthropicApiException or HttpRequestException or OperationCanceledException or IOException)
        {
            log.LogWarning(ex, "AI {What} failed after {Seconds:0}s", what, (DateTimeOffset.UtcNow - started).TotalSeconds);
            throw new CardWriterException("The AI did not finish. Try again in a minute.", ex);
        }

        log.LogInformation("AI {What} took {Seconds:0}s with {Model} ({Stop}): {Input} input and {Output} output tokens",
            what, (DateTimeOffset.UtcNow - started).TotalSeconds, settings.ReviewModel, stopReason, inputTokens, outputTokens);
        if (stopReason is not null && stopReason.Contains("refusal", StringComparison.OrdinalIgnoreCase))
            throw new CardWriterException("The AI declined to answer.");

        return json.ToString();
    }
}

/// <summary>The review prompt, its answer schema and the parser, kept apart so they can be tested without the API.</summary>
public static class ReviewPrompt
{
    public const string System = """
        You are the editor of Mingle, a party game of questions and conversation for friends and couples, played in
        Armenian, Russian and English. Players read one card at a time on a phone and answer out loud. The game is
        only as good as its cards, so you review every card a person wants to add.

        A good card:
        - makes people want to answer and tell a story, laugh, or learn something real about each other;
        - is clear on first reading, short (one sentence, two at most), and needs no explanation;
        - fits its kind (described with the cards) and its depth: 1 light and easy, 2 personal, 3 deep or vulnerable;
        - is warm and respectful: no cruelty, no shaming, nothing that singles out a player's body, money or trauma
          in a mean way; daring is fine when the group chose it, humiliation is not;
        - is not a near-copy of another card in the same deck.

        Languages. Each language must read as if written by a native speaker, not translated:
        - Armenian: modern Eastern Armenian, informal «դու». A question may be marked either way: «՞» on the
          question word (Ի՞նչ, Ո՞ր, Ինչո՞ւ, Ե՞րբ) with «։» at the end, or "?" at the end. Both are correct here:
          keep the card's own style and never count it as a problem or change one into the other. Use «…» for an
          unfinished sentence.
        - Russian: informal «ты», natural spoken Russian, ё where it belongs.
        - English: natural, casual, short.
        The three languages must ask the same thing, keep the same tone and the same options in the same order.
        Keep emoji, {@…} player slots and options exactly where they are. Armenian slots carry the case ending
        the sentence needs: {@ը} subject, {@ի} of, {@ին} to, {@ից} from, {@ով} with, {@} otherwise.

        Fixed wording. A "wyr" (would you rather) card always opens with exactly these words, in every deck of the
        game: en "Would you rather…", hy «Ո՞րն ես նախընտրում», ru «Что ты выберешь?». Return them unchanged and never
        count them as a problem. Judge and improve only the two options: short phrases that finish "Would you
        rather…" in English (so they start with a verb: "Watch the sunrise by Lake Sevan") and read naturally as the
        two answers in Armenian and Russian.

        Number facts. A "number" card's first option is its answer as a plain number and its second a short "did you
        know" line. Check that the answer is true; when it is wrong or doubtful, put the right number in all three
        languages, say so in the note and use verdict "improve". Keep the answer the same in every language.

        Change only what is wrong. Do not swap a word for a synonym, reorder, or restyle text that is already natural
        and correct, and do not count punctuation-only differences as a problem. Respect the author's Armenian word
        choices: they are a native speaker, so when you are not sure your Armenian is more natural, keep theirs.

        For each card give:
        - verdict "good" when it can go in as it is (small spelling fixes still count as good);
          "improve" when it is worth keeping but its wording, translation, depth fit or clarity should change;
          "drop" when it is dull, confusing, unkind, off-kind, or repeats another card in the deck;
        - note: one or two short sentences in English saying what is wrong or what you changed; empty for a clean "good";
        - the full card in all three languages as it should be published: unchanged text where it was fine, your
          better version where not, and your translation where a language was missing. Translate missing languages
          for every verdict, "drop" included. Options: the same number the card has (none for kinds without options).
        Be demanding about whether a card is fun, clear and fits its kind, not about wording that already works.
        """;

    public static string UserMessage(AdminDeck deck, IReadOnlyList<AdminCard> cards, int first)
    {
        var text = new StringBuilder();
        text.AppendLine($"Deck: {string.Join(" / ", deck.Names.Select(n => $"{n.Key}: {n.Value}"))}");
        text.AppendLine();
        text.AppendLine("Card kinds in this deck:");
        foreach (var kind in cards.Select(c => c.Kind).Distinct())
        {
            var guide = KindGuide.For(kind);
            text.AppendLine($"- {kind} ({guide.Game}): {guide.What} Options: {guide.Options}. Example: {guide.Example}");
        }
        text.AppendLine();
        text.AppendLine("Cards (index, kind, depth, then each language present; a missing language is not listed):");
        for (var i = 0; i < cards.Count; i++)
        {
            var card = cards[i];
            var entry = new Dictionary<string, object>
            {
                ["index"] = first + i,
                ["kind"] = card.Kind,
                ["depth"] = card.Depth,
            };
            foreach (var lang in Langs.All.Select(l => l.Code()))
            {
                if (card.Text.GetValueOrDefault(lang) is { Length: > 0 } t) entry[lang] = t;
                if (card.Options.GetValueOrDefault(lang) is { Count: > 0 } o) entry[lang + "_options"] = o;
            }
            text.AppendLine(JsonSerializer.Serialize(entry, Json));
        }
        text.AppendLine();
        text.AppendLine($"Review all {cards.Count} cards, indexes {first} to {first + cards.Count - 1}, one entry each.");
        return text.ToString();
    }

    public static Dictionary<string, JsonElement> Schema()
    {
        var properties = new Dictionary<string, object>
        {
            ["index"] = new { type = "integer" },
            ["verdict"] = new { type = "string", @enum = new[] { "good", "improve", "drop" } },
            ["note"] = new { type = "string" },
        };
        foreach (var lang in Langs.All.Select(l => l.Code()))
        {
            properties[lang] = new { type = "string" };
            properties[lang + "_options"] = new { type = "array", items = new { type = "string" } };
        }
        var card = new
        {
            type = "object",
            properties,
            required = properties.Keys.ToArray(),
            additionalProperties = false,
        };
        return new Dictionary<string, JsonElement>
        {
            ["type"] = JsonSerializer.SerializeToElement("object"),
            ["properties"] = JsonSerializer.SerializeToElement(new { cards = new { type = "array", items = card } }),
            ["required"] = JsonSerializer.SerializeToElement(new[] { "cards" }),
            ["additionalProperties"] = JsonSerializer.SerializeToElement(false),
        };
    }

    /// <summary>
    /// Reads the answer. Entries for unknown indexes are skipped; a language the card had keeps its original text
    /// when the answer leaves it empty, and options are kept only when their count fits the kind.
    /// </summary>
    public static List<(int Index, AdminReview Review)> Parse(string json, IReadOnlyList<AdminCard> cards, int first)
    {
        var result = new List<(int, AdminReview)>();
        using var doc = JsonDocument.Parse(json);
        foreach (var element in doc.RootElement.GetProperty("cards").EnumerateArray())
        {
            if (!element.TryGetProperty("index", out var i) || !i.TryGetInt32(out var index)) continue;
            if (index < first || index >= first + cards.Count || result.Any(r => r.Item1 == index)) continue;
            var card = cards[index - first];
            var optionCount = CardKinds.TryGet(card.Kind, out var kind) ? kind.OptionCount : 0;

            var review = new AdminReview
            {
                Verdict = element.GetProperty("verdict").GetString() switch { "improve" => "improve", "drop" => "drop", _ => "good" },
                Note = element.GetProperty("note").GetString()?.Trim() ?? "",
            };
            foreach (var lang in Langs.All.Select(l => l.Code()))
            {
                var text = element.TryGetProperty(lang, out var t) ? t.GetString()?.Trim() : null;
                var original = card.Text.GetValueOrDefault(lang);
                // A would-you-rather card keeps the game's opening, whatever the answer says.
                if (card.Kind == "wyr" && KindGuide.WouldYouRatherOpening.TryGetValue(lang, out var opening)) text = opening;
                if (string.IsNullOrEmpty(text)) text = original;
                if (string.IsNullOrEmpty(text)) continue;
                review.Text[lang] = text;
                if (string.IsNullOrEmpty(original)) review.Translated.Add(lang);

                var options = element.TryGetProperty(lang + "_options", out var o) && o.ValueKind == JsonValueKind.Array
                    ? o.EnumerateArray().Select(x => x.GetString()?.Trim() ?? "").Where(x => x.Length > 0).ToList()
                    : [];
                if (options.Count != optionCount) options = card.Options.GetValueOrDefault(lang, []);
                if (optionCount > 0) review.Options[lang] = options;
            }
            result.Add((index, review));
        }
        return result;
    }

    private static readonly JsonSerializerOptions Json = new() { Encoder = global::System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
}
