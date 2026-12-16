using Microsoft.EntityFrameworkCore;
using Mingle.DAL.Entities;
using Mingle.Engine;
using Deck = Mingle.DAL.Entities.Deck;

namespace Mingle.DAL;

/// <param name="Cards">How many of its cards have a text in the asked language.</param>
/// <param name="Gets">How many accounts got the deck.</param>
public sealed record SharedDeckRow(Guid Id, LocalizedText Name, short KindId, int Cards, string Owner, int Gets, bool Mine, bool Got, int Likes);

/// <summary>One deck as its page shows it. <paramref name="Owner"/> is null when the deck has no account.</summary>
public sealed record SharedDeckStateRow(bool Shared, bool Hidden, bool Mine, bool Got, bool Reported, string? Owner, int Gets, int Likes, bool Liked, LocalizedText Name);

/// <summary>A shared deck for the admin, with its open reports.</summary>
public sealed record SharedDeckAdminRow(Guid Id, LocalizedText Name, short KindId, int Cards, string Owner, int Gets, int Reports, bool Hidden);

public enum ShareResult { Done, NotFound, TooFewCards }

/// <summary>
/// Decks their owners share with everyone: sharing, the public list, who got which deck, likes, and reports. Getting a deck
/// is a link to the owner's deck, not a copy: it stays view-only and follows the owner's changes.
/// </summary>
public sealed class SharedDeckStore(MingleDbContext db)
{
    public const int PageSize = 20;
    public const int MinCards = 5;

    /// <summary>What everyone may see: shared, not hidden by the admin, and owned by an account.</summary>
    private IQueryable<Deck> Visible() => db.Decks.AsNoTracking().Where(d => d.SharedAt != null && !d.Hidden && d.OwnerId != null);

    /// <summary>The shared decks readable in <paramref name="lang"/>, a page at a time, and whether there are more: the newest first,
    /// or the most liked when <paramref name="best"/>; other players' decks, or only one account's with <paramref name="owner"/>.</summary>
    public async Task<(List<SharedDeckRow> Decks, bool More)> ListAsync(Guid? me, Lang lang, DeckStyle? style, int skip, bool best = false, Guid? owner = null, CancellationToken ct = default)
    {
        var decks = Visible();
        decks = owner is not null ? decks.Where(d => d.OwnerId == owner) : decks.Where(d => d.OwnerId != me);
        if (style is { } s)
        {
            var kinds = CardKinds.OfStyle(s).Select(k => Entities.CardKind.Ids[k.Id]).ToList();
            decks = decks.Where(d => d.Cards.Any(c => kinds.Contains(c.Card.KindId)));
        }
        var rows = await decks
            .Where(d => d.Cards.Any(c => lang == Lang.Hy ? c.Card.Text.Hy != null : lang == Lang.Ru ? c.Card.Text.Ru != null : c.Card.Text.En != null))
            .Select(d => new
            {
                d.Id, d.Name, d.SharedAt, d.OwnerId,
                Owner = db.Users.Where(u => u.Id == d.OwnerId).Select(u => u.DisplayName).First(),
                Gets = db.DeckGets.Count(g => g.DeckId == d.Id),
                Got = db.DeckGets.Any(g => g.DeckId == d.Id && g.AccountId == me && g.Kept),
                Likes = db.DeckLikes.Count(l => l.DeckId == d.Id),
            })
            .OrderByDescending(d => best ? d.Likes : 0).ThenByDescending(d => d.SharedAt).ThenBy(d => d.Id)
            .Skip(Math.Max(0, skip)).Take(PageSize + 1)
            .ToListAsync(ct);
        // The cards of this page's decks in one go: counted deck by deck, the database reads every card there is for each.
        var ids = rows.Select(d => d.Id).ToArray();
        var code = lang.Code();
        var cards = await db.Database.SqlQuery<DeckCards>($"""
            SELECT l.deck_id AS id, (array_agg(c.kind_id ORDER BY l.position))[1] AS kind,
                   count(CASE {code} WHEN 'hy' THEN c.text_hy WHEN 'ru' THEN c.text_ru ELSE c.text_en END)::int AS cards
            FROM deck_cards l JOIN cards c ON c.id = l.card_id WHERE l.deck_id = ANY({ids}) GROUP BY l.deck_id
            """).ToDictionaryAsync(c => c.Id, ct);
        return ([.. rows.Take(PageSize).Where(d => cards.ContainsKey(d.Id)) // its cards may be gone since the first query
            .Select(d => new SharedDeckRow(d.Id, d.Name, cards[d.Id].Kind, cards[d.Id].Cards, d.Owner, d.Gets, d.OwnerId == me, d.Got, d.Likes))],
            rows.Count > PageSize);
    }

    private sealed record DeckCards(Guid Id, short Kind, int Cards);

    public async Task<SharedDeckStateRow?> StateAsync(Guid id, Guid? me, CancellationToken ct = default) =>
        await db.Decks.AsNoTracking().Where(d => d.Id == id)
            .Select(d => new SharedDeckStateRow(
                d.SharedAt != null && !d.Hidden, d.Hidden, me != null && d.OwnerId == me,
                db.DeckGets.Any(g => g.DeckId == id && g.AccountId == me && g.Kept),
                db.DeckReports.Any(r => r.DeckId == id && r.AccountId == me),
                db.Users.Where(u => u.Id == d.OwnerId).Select(u => u.DisplayName).FirstOrDefault(),
                db.DeckGets.Count(g => g.DeckId == id),
                db.DeckLikes.Count(l => l.DeckId == id),
                db.DeckLikes.Any(l => l.DeckId == id && l.AccountId == me),
                d.Name))
            .FirstOrDefaultAsync(ct);

    /// <summary>The owner shares the deck with everyone, or stops: whoever got it keeps it either way.</summary>
    public async Task<ShareResult> ShareAsync(Guid id, Guid owner, bool share, DateTimeOffset now, CancellationToken ct = default)
    {
        var deck = await db.Decks.FirstOrDefaultAsync(d => d.Id == id && d.OwnerId == owner, ct);
        if (deck is null) return ShareResult.NotFound;
        if (share && await db.DeckCards.CountAsync(c => c.DeckId == id, ct) < MinCards) return ShareResult.TooFewCards;
        deck.SharedAt = share ? deck.SharedAt ?? now : null;
        await db.SaveChangesAsync(ct);
        return ShareResult.Done;
    }

    /// <summary>Puts a shared deck on the account's list; false when it isn't shared or is their own.</summary>
    public async Task<bool> GetAsync(Guid id, Guid me, DateTimeOffset now, CancellationToken ct = default)
    {
        if (!await Visible().AnyAsync(d => d.Id == id && d.OwnerId != me, ct)) return false;
        // One statement, so a double tap can't fail; getting it again after removing it doesn't count twice.
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO deck_gets (deck_id, account_id, at, kept) VALUES ({id}, {me}, {now}, true)
            ON CONFLICT (deck_id, account_id) DO UPDATE SET kept = true
            """, ct);
        return true;
    }

    /// <summary>Takes a deck off the account's list.</summary>
    public Task DropAsync(Guid id, Guid me, CancellationToken ct = default) =>
        db.DeckGets.Where(g => g.DeckId == id && g.AccountId == me).ExecuteUpdateAsync(s => s.SetProperty(g => g.Kept, false), ct);

    /// <summary>The decks on the account's list that others made and the names of who made them, newest first.</summary>
    public async Task<List<(Guid Id, string Owner)>> GotAsync(Guid me, CancellationToken ct = default) =>
        [.. (await db.DeckGets.Where(g => g.AccountId == me && g.Kept).OrderByDescending(g => g.At)
            .Select(g => new { g.DeckId, Owner = db.Decks.Where(d => d.Id == g.DeckId).SelectMany(d => db.Users.Where(u => u.Id == d.OwnerId)).Select(u => u.DisplayName).FirstOrDefault() })
            .ToListAsync(ct)).Select(g => (g.DeckId, g.Owner ?? ""))];

    /// <summary>Likes a shared deck, once per account; false when it isn't shared or is their own.</summary>
    public async Task<bool> LikeAsync(Guid id, Guid me, DateTimeOffset now, CancellationToken ct = default)
    {
        if (!await Visible().AnyAsync(d => d.Id == id && d.OwnerId != me, ct)) return false;
        await db.Database.ExecuteSqlAsync($"INSERT INTO deck_likes (deck_id, account_id, at) VALUES ({id}, {me}, {now}) ON CONFLICT DO NOTHING", ct);
        return true;
    }

    public Task UnlikeAsync(Guid id, Guid me, CancellationToken ct = default) =>
        db.DeckLikes.Where(l => l.DeckId == id && l.AccountId == me).ExecuteDeleteAsync(ct);

    /// <summary>Reports a shared deck, once per account; false when it isn't shared or is their own.</summary>
    public async Task<bool> ReportAsync(Guid id, Guid me, DateTimeOffset now, CancellationToken ct = default)
    {
        if (!await Visible().AnyAsync(d => d.Id == id && d.OwnerId != me, ct)) return false;
        await db.Database.ExecuteSqlAsync($"INSERT INTO deck_reports (deck_id, account_id, at) VALUES ({id}, {me}, {now}) ON CONFLICT DO NOTHING", ct);
        return true;
    }

    /// <summary>For the admin: reported decks first, then the newest; hidden ones too, so they can be brought back.</summary>
    public async Task<List<SharedDeckAdminRow>> AdminListAsync(CancellationToken ct = default)
    {
        // shortcut: the 200 that matter most, no pages; add pages when more decks than that are shared
        var rows = await db.Decks.AsNoTracking().Where(d => d.SharedAt != null || d.Hidden)
            .Select(d => new
            {
                d.Id, d.Name, d.SharedAt, d.Hidden,
                Kind = d.Cards.OrderBy(c => c.Position).Select(c => c.Card.KindId).FirstOrDefault(),
                Cards = d.Cards.Count,
                Owner = db.Users.Where(u => u.Id == d.OwnerId).Select(u => u.DisplayName).FirstOrDefault(),
                Gets = db.DeckGets.Count(g => g.DeckId == d.Id),
                Reports = db.DeckReports.Count(r => r.DeckId == d.Id),
            })
            .OrderByDescending(d => d.Reports).ThenByDescending(d => d.SharedAt).Take(200).ToListAsync(ct);
        return [.. rows.Select(d => new SharedDeckAdminRow(d.Id, d.Name, d.Kind, d.Cards, d.Owner ?? "", d.Gets, d.Reports, d.Hidden))];
    }

    /// <summary>The admin's answer to a deck: hidden from everyone's list, or fine. Either way its reports are dealt with.</summary>
    public async Task<bool> SetHiddenAsync(Guid id, bool hidden, CancellationToken ct = default)
    {
        if (await db.Decks.Where(d => d.Id == id).ExecuteUpdateAsync(s => s.SetProperty(d => d.Hidden, hidden), ct) == 0) return false;
        await db.DeckReports.Where(r => r.DeckId == id).ExecuteDeleteAsync(ct);
        return true;
    }
}
