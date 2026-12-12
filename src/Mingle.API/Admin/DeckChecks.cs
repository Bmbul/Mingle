using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Mingle.API.Ai;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.Engine;

namespace Mingle.API.Admin;

/// <summary>What the checks compare a deck with: the game's topics and the cards already in it.</summary>
/// <param name="StarterDeckIds">Ids of the starter decks, so an exported deck's id can be told from a stray one.</param>
/// <param name="CardIds">Ids from the file that are cards in the database.</param>
public sealed record CheckContext(
    ImmutableHashSet<string> Topics,
    ImmutableArray<KnownCard> Known,
    ImmutableHashSet<Guid> StarterDeckIds,
    ImmutableHashSet<Guid> CardIds);

/// <summary>
/// The rules every imported card must meet before it goes into the game. Errors block publishing (the game could
/// not play the card); warnings point at what usually makes a card worse (a missing language, a duplicate, a long
/// text, an Armenian question with no question mark at all) and are for the admin to judge.
/// </summary>
public static class DeckChecks
{
    public const int LongCard = 160;

    /// <summary>Kinds whose text is a question, for the question-mark checks.</summary>
    private static readonly HashSet<string> QuestionKinds = ["open", "likely", "rate", "guess", "odd", "rank", "live", "number", "torn", "case"];

    /// <summary>Replaces the deck's and its cards' issues with fresh ones.</summary>
    public static void Run(AdminDeck deck, CheckContext context)
    {
        deck.Issues.Clear();
        foreach (var card in deck.Cards) card.Issues.Clear();

        CheckDeck(deck, context);
        var seen = new Dictionary<string, AdminCard>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var card in deck.Cards)
        {
            CheckCard(card, context);
            if (card.Id is { } id && !ids.Add(id)) card.Issues.Add(new(true, "The same card id appears twice in this deck."));
            foreach (var (lang, text) in card.Text)
            {
                var key = lang + ":" + Normalize(Signature(text, card.Options.GetValueOrDefault(lang)));
                if (seen.TryGetValue(key, out var first) && !ReferenceEquals(first, card))
                {
                    card.Issues.Add(new(true, $"Same text as {Where(first)} in this deck.", lang));
                    break;
                }
                seen.TryAdd(key, card);
            }
        }
    }

    private static void CheckDeck(AdminDeck deck, CheckContext context)
    {
        if (deck.Id is { } id && !(Guid.TryParse(id, out var guid) && context.StarterDeckIds.Contains(guid)))
            deck.Issues.Add(new(true, $"Deck id \"{id}\" is not a deck in the game. Clear the Deck cell to add this as a new deck."));

        var names = Langs.All.Where(l => !string.IsNullOrWhiteSpace(deck.Names.GetValueOrDefault(l.Code()))).ToList();
        if (names.Count == 0) deck.Issues.Add(new(true, "The deck has no name. Fill in Name hy, Name ru and Name en."));
        else if (names.Count < Langs.All.Length)
            deck.Issues.Add(new(false, $"No name in {string.Join(", ", Langs.All.Except(names).Select(l => l.Code()))}."));

        if (deck.Cards.Count == 0) deck.Issues.Add(new(true, "The deck has no cards."));
        if (deck.Cards.Count > StarterDeckStore.MaxCards) deck.Issues.Add(new(true, $"A deck can hold up to {StarterDeckStore.MaxCards} cards."));

        var games = deck.Cards
            .Select(c => CardKinds.TryGet(c.Kind, out var k) ? k.Style : (DeckStyle?)null)
            .OfType<DeckStyle>().Distinct().ToList();
        if (games.Count > 1)
            deck.Issues.Add(new(true, $"The deck mixes cards of different games ({string.Join(", ", deck.Cards.Select(c => KindGuide.For(c.Kind).Game).Where(g => g != "?").Distinct())}). One deck holds one game's cards."));
    }

    private static void CheckCard(AdminCard card, CheckContext context)
    {
        void Error(string message, string? lang = null) => card.Issues.Add(new(true, message, lang));
        void Warn(string message, string? lang = null) => card.Issues.Add(new(false, message, lang));

        if (!AdminTags.TryParse(card.Tag, out var tag))
            Error($"Unknown status \"{card.Tag}\". Use good, improve, language or remove, or leave it empty.");
        else card.Tag = tag;

        Guid? ownId = null;
        if (card.Id is { } id)
        {
            if (!Guid.TryParse(id, out var guid)) Error($"Card id \"{id}\" is not one the game made. Clear the id cell to add this as a new card.");
            else if (!context.CardIds.Contains(guid)) Error("This card id is not in the game. Clear the id cell to add this as a new card.");
            else ownId = guid;
        }

        if (!CardKinds.TryGet(card.Kind, out var kind))
        {
            Error(card.Kind.Length == 0 ? "No kind." : $"Unknown kind \"{card.Kind}\". Kinds: {string.Join(", ", CardKinds.All.Select(k => k.Id))}.");
            return;
        }
        if (card.Depth is < 1 or > 3) Error("Depth must be 1 (light), 2 (personal) or 3 (deep).");

        foreach (var topic in card.Topics.Where(t => !context.Topics.Contains(t)))
            Error($"Unknown topic \"{topic}\".");

        var texts = card.Text.Where(t => !string.IsNullOrWhiteSpace(t.Value)).ToDictionary();
        if (texts.Count == 0)
        {
            Error("The card has no text.");
            return;
        }
        foreach (var lang in card.Options.Keys.Where(l => !texts.ContainsKey(l)))
            Error("Options without a text.", lang);

        var missing = Langs.All.Select(l => l.Code()).Where(l => !texts.ContainsKey(l)).ToList();
        if (missing.Count > 0) Warn($"No {string.Join(", ", missing)} text. The AI review can translate it.");

        // Guess the answer (guess, rank) names the player; "How you see me" is about the player too, but never names them.
        var guess = kind.Id == CardKinds.GuessMyAnswer.Id || kind.Id == CardKinds.RankIt.Id || kind.Id == CardKinds.LiveNumber.Id;
        foreach (var (lang, text) in texts)
        {
            Langs.TryParse(lang, out var language);
            var options = card.Options.GetValueOrDefault(lang, []);
            if (kind.OptionCount > 0 && (options.Count != kind.OptionCount || options.Any(string.IsNullOrWhiteSpace)))
                Error($"Needs exactly {kind.OptionCount} option{(kind.OptionCount == 1 ? "" : "s")} ({KindGuide.For(kind.Id).Options}); found {options.Count}.", lang);
            if (kind.OptionCount == 0 && options.Count > 0)
                Error($"\"{kind.Id}\" cards have no options.", lang);

            if (kind.Id == CardKinds.WhoClue.Id && !options.All(PlayerSlot.In)) Error("Both facts name the person with {@} (Armenian {@ը}).", lang);
            if (guess && !PlayerSlot.In(text)) Error("This kind names the player with {@} (Armenian {@ը}, {@ի}…).", lang);
            if (!guess && PlayerSlot.In(text)) Error("Only guess, rank and live cards name the player with {@}.", lang);
            if (PlayerSlot.Fill(text, language, "Անի").Contains('{')) Error("A {…} slot the game cannot fill.", lang);

            if (kind.Id == CardKinds.WouldYouRather.Id && KindGuide.WouldYouRatherOpening.TryGetValue(lang, out var opening) && text.Trim() != opening)
                Warn($"Would-you-rather cards open with «{opening}» in every deck; the options are the card.", lang);

            if (text.Length > LongCard) Warn($"Long card ({text.Length} characters); short cards read better on a phone.", lang);

            if (QuestionKinds.Contains(kind.Id))
            {
                // Armenian marks a question with «՞» on the question word or with "?" at the end; both are fine.
                if (lang == "hy")
                {
                    if (!text.Contains('՞') && !text.TrimEnd().EndsWith('?'))
                        Warn($"No question mark. Add «՞» on the question word («{ArmenianQuestions.Fix(text)}») or \"?\" at the end.", lang);
                }
                else if (kind.Id is "open" or "likely" or "guess" or "live" or "number" && !text.TrimEnd().EndsWith('?'))
                    Warn("A question should end with \"?\".", lang);
            }
        }

        if (kind.Id == CardKinds.NumberFact.Id) CheckAnswer(card, texts, Error);

        CheckKnown(card, ownId, texts, context, Warn);
    }

    /// <summary>A fact card's answer is a plain number, the same in every language.</summary>
    private static void CheckAnswer(AdminCard card, Dictionary<string, string> texts, Action<string, string?> error)
    {
        var answers = new HashSet<double>();
        foreach (var lang in texts.Keys)
        {
            var answer = card.Options.GetValueOrDefault(lang) is { Count: > 0 } o ? o[0] : null;
            if (answer is null) continue; // the option count check already reports it
            if (!ClosestGame.TryParseNumber(answer, out var value))
                error($"The answer \"{answer}\" is not a plain number (like 15, 3.5 or 100000).", lang);
            else answers.Add(value);
        }
        if (answers.Count > 1) error($"The answer differs between languages ({string.Join(", ", answers)}).", null);
    }

    /// <summary>Warns about a card that is already in the same game, or nearly so.</summary>
    private static void CheckKnown(AdminCard card, Guid? ownId, Dictionary<string, string> texts, CheckContext context, Action<string, string?> warn)
    {
        var style = CardKinds.Get(card.Kind).Style;
        foreach (var (lang, cardText) in texts)
        {
            if (!Langs.TryParse(lang, out var language)) continue;
            var text = Signature(cardText, card.Options.GetValueOrDefault(lang));
            var words = Words(text);
            var normalized = Normalize(text);
            KnownCard? close = null;
            var exact = false;
            foreach (var known in context.Known)
            {
                if (known.CardId == ownId || !known.Texts.TryGetValue(language, out var other)) continue;
                // The same words can work in two games ("Dessert" in Blitz and in Same wavelength).
                if (!CardKinds.TryGet(known.Kind, out var knownKind) || knownKind.Style != style) continue;
                if (Normalize(other) == normalized) { close = known; exact = true; break; }
                if (close is null && words.Count >= 4 && Similarity(words, Words(other)) >= 0.75) close = known;
            }
            if (close is null) continue;
            var otherText = close.Texts[language];
            warn(exact
                ? $"Already in the game, in \"{close.DeckName}\"."
                : $"Very close to a card in \"{close.DeckName}\": «{otherText}»", lang);
            return; // one duplicate warning per card is enough
        }
    }

    /// <summary>Turns a checked deck into the game's deck. New cards get stand-in ids that are not GUIDs.</summary>
    public static Deck ToGame(AdminDeck deck)
    {
        var cards = deck.Cards.Select((c, i) => new Card(
            c.Id ?? $"new-{i}",
            c.Kind,
            c.Depth,
            [.. c.Topics],
            c.Text.Where(t => !string.IsNullOrWhiteSpace(t.Value) && Langs.TryParse(t.Key, out _))
                .ToImmutableDictionary(
                    t => { Langs.TryParse(t.Key, out var l); return l; },
                    t => new CardText(t.Value.Trim(), [.. c.Options.GetValueOrDefault(t.Key, []).Select(o => o.Trim())]))));
        var names = deck.Names.Where(n => !string.IsNullOrWhiteSpace(n.Value) && Langs.TryParse(n.Key, out _))
            .ToImmutableDictionary(n => { Langs.TryParse(n.Key, out var l); return l; }, n => n.Value.Trim());
        return new Deck(deck.Id ?? "", names, [.. cards]);
    }

    /// <summary>A game deck as the admin panel shows it, with the cards' tags.</summary>
    public static AdminDeck FromGame(Deck deck, IReadOnlyDictionary<Guid, CardTag> tags) => new()
    {
        Id = deck.Id,
        Names = deck.Names.ToDictionary(n => n.Key.Code(), n => n.Value),
        Cards = [.. deck.Cards.Select(c => new AdminCard
        {
            Id = c.Id,
            Kind = c.KindId,
            Depth = c.Depth,
            Topics = [.. c.Topics],
            Text = c.Texts.ToDictionary(t => t.Key.Code(), t => t.Value.Text),
            Options = c.Texts.Where(t => !t.Value.Options.IsEmpty).ToDictionary(t => t.Key.Code(), t => t.Value.Options.ToList()),
            Tag = Guid.TryParse(c.Id, out var id) && tags.TryGetValue(id, out var t) ? TagName(t.Review) : null,
            Note = Guid.TryParse(c.Id, out var nid) && tags.TryGetValue(nid, out var n) ? n.Note : null,
        })],
    };

    /// <summary>
    /// The cards' tags, by the ids <see cref="ToGame"/> gives them, for publishing. Only cards that have a tag or a
    /// note are listed, so a file without the status column never wipes tags set in the panel.
    /// </summary>
    public static Dictionary<string, CardTag> Tags(AdminDeck deck) =>
        deck.Cards.Select((c, i) => (Id: c.Id ?? $"new-{i}", Card: c))
            .Where(x => x.Card.Tag is not null || !string.IsNullOrWhiteSpace(x.Card.Note))
            .DistinctBy(x => x.Id)
            .ToDictionary(x => x.Id, x => new CardTag(TagValue(x.Card.Tag), x.Card.Note));

    public static string? TagName(Mingle.DAL.Entities.CardReview? review) => review switch
    {
        Mingle.DAL.Entities.CardReview.Good => AdminTags.Good,
        Mingle.DAL.Entities.CardReview.Improve => AdminTags.Improve,
        Mingle.DAL.Entities.CardReview.Language => AdminTags.Language,
        Mingle.DAL.Entities.CardReview.Remove => AdminTags.Remove,
        _ => null,
    };

    public static Mingle.DAL.Entities.CardReview? TagValue(string? tag) => tag switch
    {
        AdminTags.Good => Mingle.DAL.Entities.CardReview.Good,
        AdminTags.Improve => Mingle.DAL.Entities.CardReview.Improve,
        AdminTags.Language => Mingle.DAL.Entities.CardReview.Language,
        AdminTags.Remove => Mingle.DAL.Entities.CardReview.Remove,
        _ => null,
    };

    /// <summary>
    /// What makes a card itself: its text, plus its options where it has them. Every "would you rather" card opens
    /// with the same words; its options are what differ.
    /// </summary>
    public static string Signature(string text, IEnumerable<string>? options) =>
        options is null ? text : string.Join(" | ", options.Prepend(text));

    private static string Where(AdminCard card) => card.Row > 0 ? $"row {card.Row}" : "another card";

    /// <summary>Lower case, letters and digits only, single spaces: "Who's most likely…?" and "who s most likely" match.</summary>
    public static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        var space = false;
        foreach (var ch in text.Normalize(NormalizationForm.FormKC).ToLower(CultureInfo.InvariantCulture))
        {
            if (ch is '՛' or '՜' or '՞') continue; // Armenian marks sit inside a word (Ի՞նչ)
            if (char.IsLetterOrDigit(ch)) { builder.Append(ch); space = false; }
            else if (!space && builder.Length > 0) { builder.Append(' '); space = true; }
        }
        return builder.ToString().TrimEnd();
    }

    private static HashSet<string> Words(string text) =>
        [.. Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries)];

    /// <summary>Shared words over all words (Jaccard).</summary>
    private static double Similarity(HashSet<string> a, HashSet<string> b)
    {
        if (a.Count == 0 || b.Count == 0) return 0;
        var shared = a.Count(b.Contains);
        return (double)shared / (a.Count + b.Count - shared);
    }
}
