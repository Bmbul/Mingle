using System.Collections.Immutable;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mingle.DAL.Entities;
using Mingle.Engine;
using Card = Mingle.DAL.Entities.Card;
using Deck = Mingle.DAL.Entities.Deck;
using CardKind = Mingle.DAL.Entities.CardKind;
using GameCard = Mingle.Engine.Card;
using GameDeck = Mingle.Engine.Deck;

namespace Mingle.DAL;

/// <summary>A card already in a starter deck, for finding duplicates of new cards: its text (with its options) per language.</summary>
public sealed record KnownCard(Guid CardId, Guid DeckId, string DeckName, string Kind, ImmutableDictionary<Lang, string> Texts);

/// <summary>A starter deck's name and game, for showing it without its cards.</summary>
public sealed record DeckLabel(Guid Id, ImmutableDictionary<Lang, string> Names, DeckStyle Style);

/// <summary>The admin's tag on a card and its note.</summary>
public sealed record CardTag(CardReview? Review, string? Note);

/// <summary>
/// The built-in (starter) decks, as the admin panel changes them. Content migrations add the first ones; the
/// admin panel adds and changes the rest without a deploy.
/// <para>
/// A card that is already in the database keeps its id when it is changed, so every deck holding it (players'
/// decks too) gets the better text. A deck that is deleted loses only its links; its cards stay, since players'
/// decks may still hold them.
/// </para>
/// </summary>
/// <param name="cache">Where games read the starter decks from; every change here clears it. Null in tests.</param>
public sealed class StarterDeckStore(MingleDbContext db, HybridCache? cache = null)
{
    public const int MaxCards = 300;

    /// <summary>Every starter deck with all its cards (removed ones too), in the order players see them.</summary>
    public async Task<ImmutableArray<GameDeck>> GetAllAsync(CancellationToken ct = default)
    {
        var decks = await LoadDecks().AsNoTracking().Where(d => d.EditKeyHash == null)
            .OrderBy(d => d.CreatedAt).ThenBy(d => d.Id).ToListAsync(ct);
        return [.. decks.Select(d => DeckMapping.ToGame(d, withRemoved: true))];
    }

    /// <summary>The names and game of these starter decks, without their cards, in this order; one that is gone is left out.</summary>
    public async Task<ImmutableArray<DeckLabel>> LabelsAsync(IReadOnlyList<Guid> ids, CancellationToken ct = default)
    {
        // A deck's game is its first card's (see Engine.Deck.Style).
        var rows = await db.Decks.AsNoTracking().Where(d => ids.Contains(d.Id) && d.EditKeyHash == null)
            .Select(d => new LabelRow(d.Id, d.Name, d.Cards.OrderBy(c => c.Position).Select(c => (short?)c.Card.KindId).FirstOrDefault()))
            .ToListAsync(ct);
        return [.. ids.Select(id => rows.Find(r => r.Id == id)).OfType<LabelRow>().Select(r => new DeckLabel(r.Id,
            r.Name.Present().ToImmutableDictionary(n => n.Lang, n => n.Value),
            r.Kind is { } kind ? CardKinds.Get(CardKind.CodeOf(kind)).Style : DeckStyle.Questions))];
    }

    private sealed record LabelRow(Guid Id, LocalizedText Name, short? Kind);

    /// <summary>The codes of every topic a card may be tagged with.</summary>
    public async Task<ImmutableHashSet<string>> GetTopicCodesAsync(CancellationToken ct = default) =>
        (await db.Topics.AsNoTracking().Select(t => t.Code).ToListAsync(ct)).ToImmutableHashSet(StringComparer.Ordinal);

    /// <summary>Whether these ids are cards in the database, for checking ids in an imported file.</summary>
    public async Task<ImmutableHashSet<Guid>> ExistingCardIdsAsync(IEnumerable<Guid> ids, CancellationToken ct = default)
    {
        var wanted = ids.Distinct().ToList();
        if (wanted.Count == 0) return [];
        return [.. await db.Cards.AsNoTracking().Where(c => wanted.Contains(c.Id)).Select(c => c.Id).ToListAsync(ct)];
    }

    /// <summary>The tag and note of every card in these ids that has one.</summary>
    public async Task<Dictionary<Guid, CardTag>> GetTagsAsync(IEnumerable<Guid> ids, CancellationToken ct = default)
    {
        var wanted = ids.Distinct().ToList();
        if (wanted.Count == 0) return [];
        return await db.Cards.AsNoTracking()
            .Where(c => wanted.Contains(c.Id) && (c.Review != null || c.ReviewNote != null))
            .ToDictionaryAsync(c => c.Id, c => new CardTag(c.Review, c.ReviewNote), ct);
    }

    /// <summary>Tags a card (null clears the tag). A Remove tag takes it out of every game at once. False when there is no such card.</summary>
    public async Task<bool> SetTagAsync(Guid cardId, CardTag tag, CancellationToken ct = default)
    {
        var card = await db.Cards.FirstOrDefaultAsync(c => c.Id == cardId, ct);
        if (card is null) return false;
        Apply(card, tag);
        await db.SaveChangesAsync(ct);
        await ChangedAsync(ct);
        return true;
    }

    private static void Apply(Card card, CardTag tag)
    {
        var note = string.IsNullOrWhiteSpace(tag.Note) ? null : tag.Note.Trim();
        if (note is { Length: > 500 }) note = note[..500];
        if (card.Review == tag.Review && card.ReviewNote == note) return;
        card.Review = tag.Review;
        card.ReviewNote = note;
        card.ReviewedAt = tag.Review is null && note is null ? null : DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Saves a starter deck: a new one when <paramref name="deckId"/> is null, else that deck gets this name and
    /// exactly these cards. A card whose id is a card in the database is updated in place; any other card is new.
    /// </summary>
    /// <returns>The deck's id.</returns>
    /// <param name="tags">Tags to give the cards, by the card ids in <paramref name="content"/>; cards not listed keep theirs.</param>
    public async Task<Guid> PublishAsync(Guid? deckId, GameDeck content, IReadOnlyDictionary<string, CardTag>? tags = null, CancellationToken ct = default)
    {
        if (content.Cards.IsEmpty) throw new FormatException("A deck needs at least one card.");
        if (content.Cards.Length > MaxCards) throw new FormatException($"A deck can hold up to {MaxCards} cards.");

        Deck deck;
        if (deckId is { } id)
        {
            deck = await LoadDecks().FirstOrDefaultAsync(d => d.Id == id && d.EditKeyHash == null, ct)
                ?? throw new KeyNotFoundException($"There is no starter deck {id}.");
            deck.UpdatedAt = DateTimeOffset.UtcNow;
        }
        else
        {
            deck = new Deck();
            db.Decks.Add(deck);
        }
        deck.Name = LocalizedText.From(content.Names);

        var topics = await db.Topics.ToDictionaryAsync(t => t.Code, t => t.Id, StringComparer.Ordinal, ct);
        var ids = content.Cards.Select(c => Guid.TryParse(c.Id, out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty).ToList();
        var existing = await db.Cards
            .Include(c => c.Options)
            .Include(c => c.Topics)
            .Where(c => ids.Contains(c.Id))
            .AsSplitQuery()
            .ToDictionaryAsync(c => c.Id, ct);

        var cards = new List<Card>();
        foreach (var wanted in content.Cards)
        {
            if (!(Guid.TryParse(wanted.Id, out var cardId) && existing.TryGetValue(cardId, out var card)))
            {
                card = new Card { Source = CardSource.Curated };
                db.Cards.Add(card);
            }
            Write(card, wanted, topics);
            if (tags is not null && tags.TryGetValue(wanted.Id, out var tag)) Apply(card, tag);
            cards.Add(card);
        }

        var wantedLinks = cards.DistinctBy(c => c.Id).Select((c, position) => (Card: c, Position: position)).ToList();
        foreach (var link in deck.Cards.Where(l => wantedLinks.All(w => w.Card.Id != l.CardId)).ToList())
        {
            deck.Cards.Remove(link);
            db.DeckCards.Remove(link);
        }
        foreach (var (card, position) in wantedLinks)
        {
            var link = deck.Cards.FirstOrDefault(l => l.CardId == card.Id);
            if (link is null) deck.Cards.Add(new DeckCard { DeckId = deck.Id, CardId = card.Id, Card = card, Position = position });
            else link.Position = position;
        }

        await db.SaveChangesAsync(ct);
        await ChangedAsync(ct);
        return deck.Id;
    }

    /// <summary>Removes a starter deck from the game. False when there is no such starter deck.</summary>
    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var deck = await db.Decks.Include(d => d.Cards).FirstOrDefaultAsync(d => d.Id == id && d.EditKeyHash == null, ct);
        if (deck is null) return false;
        db.DeckCards.RemoveRange(deck.Cards);
        db.Decks.Remove(deck);
        await db.SaveChangesAsync(ct);
        await ChangedAsync(ct);
        return true;
    }

    private IQueryable<Deck> LoadDecks() => db.Decks
        .Include(d => d.Cards).ThenInclude(l => l.Card).ThenInclude(c => c.Options)
        .Include(d => d.Cards).ThenInclude(l => l.Card).ThenInclude(c => c.Topics).ThenInclude(t => t.Topic)
        .AsSplitQuery();

    private void Write(Card card, GameCard content, IReadOnlyDictionary<string, Guid> topics)
    {
        card.KindId = CardKind.Ids[content.KindId];
        card.Depth = content.Depth;
        card.Text = LocalizedText.From(content.Texts.ToDictionary(t => t.Key, t => t.Value.Text));

        var count = content.Texts.Values.Select(t => t.Options.Length).DefaultIfEmpty(0).Max();
        foreach (var extra in card.Options.Where(o => o.Position >= count).ToList())
        {
            card.Options.Remove(extra);
            db.CardOptions.Remove(extra);
        }
        for (var position = 0; position < count; position++)
        {
            var option = card.Options.FirstOrDefault(o => o.Position == position);
            if (option is null)
            {
                option = new CardOption { CardId = card.Id, Position = position };
                card.Options.Add(option);
            }
            var text = new LocalizedText();
            foreach (var (lang, cardText) in content.Texts)
                if (position < cardText.Options.Length) text.Set(lang, cardText.Options[position]);
            option.Text = text;
        }

        var wantedTopics = content.Topics.Select(code => topics.TryGetValue(code, out var tid) ? tid
            : throw new FormatException($"Unknown topic '{code}'.")).ToHashSet();
        foreach (var gone in card.Topics.Where(t => !wantedTopics.Contains(t.TopicId)).ToList())
        {
            card.Topics.Remove(gone);
            db.CardTopics.Remove(gone);
        }
        foreach (var topicId in wantedTopics.Where(t => card.Topics.All(ct => ct.TopicId != t)))
            card.Topics.Add(new CardTopic { CardId = card.Id, TopicId = topicId });
    }

    private ValueTask ChangedAsync(CancellationToken ct) => cache?.RemoveAsync(StarterDeckSet.Key, ct) ?? ValueTask.CompletedTask;
}
