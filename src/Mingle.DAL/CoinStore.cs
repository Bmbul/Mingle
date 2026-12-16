using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mingle.DAL.Entities;

namespace Mingle.DAL;

/// <summary>An account's looks as stored; null parts are plain.</summary>
public sealed record LookRow(Guid Id, string? Icon, string? Color, string? Frame, string? Background);

/// <summary>A shop item for the admin, with how many bought it.</summary>
public sealed record ShopItemRow(ShopItem Item, int Bought);

/// <summary>
/// Coins and the shop. Coins are never stored as a balance: they are what games, daily answers and weekly places gave,
/// minus what was bought, so nothing can drift.
/// </summary>
/// <param name="cache">Keeps the shop's items; every change by the admin clears them. Null in tests.</param>
public sealed class CoinStore(MingleDbContext db, HybridCache? cache = null)
{
    public const string ItemsKey = "shop-items";

    public Task<int> BalanceAsync(Guid me, CancellationToken ct = default) =>
        db.Database.SqlQuery<int>(BalanceSql(me)).SingleAsync(ct);

    private static FormattableString BalanceSql(Guid me) => $"""
        SELECT (coalesce((SELECT sum(coins) FROM game_finishes WHERE account_id = {me}), 0)
              + coalesce((SELECT sum(coins) FROM daily_answers WHERE account_id = {me}), 0)
              + coalesce((SELECT sum(coins) FROM week_coins WHERE account_id = {me}), 0)
              + coalesce((SELECT sum(coins) FROM badge_coins WHERE account_id = {me}), 0)
              - coalesce((SELECT sum(price) FROM purchases WHERE account_id = {me}), 0))::int AS "Value"
        """;

    /// <summary>
    /// Gives the first places of a finished week's board of games their coins, once: the first call after the week
    /// does it, later ones change nothing. Ranked like the weekly leaderboard.
    /// </summary>
    /// <param name="coins">For the first place, the second, and so on.</param>
    // shortcut: only the week asked for is paid; a week nobody opened the app after is skipped. Fine while players come daily.
    public async Task PayWeekAsync(DateOnly monday, int[] coins, CancellationToken ct = default)
    {
        if (coins.Length == 0) return;
        // Every look at the shop comes here, and only the first after the week has work to do.
        if (cache is null) await PayAsync(ct);
        else await cache.GetOrCreateAsync($"week-paid:{monday:yyyy-MM-dd}", async c => await PayAsync(c), cancellationToken: ct);

        Task<int> PayAsync(CancellationToken c) => db.Database.ExecuteSqlAsync($"""
            INSERT INTO week_coins (week, account_id, place, coins)
            SELECT {monday}, account_id, place, ({coins})[place] FROM (
                SELECT account_id, row_number() OVER (ORDER BY count(*) DESC, sum(xp) DESC, max(at), account_id)::int AS place
                FROM game_finishes WHERE at >= {MingleDay.Start(monday)} AND at < {MingleDay.Start(monday.AddDays(7))} AND NOT bots
                GROUP BY account_id) ranked
            WHERE place <= {coins.Length} AND ({coins})[place] > 0
              AND NOT EXISTS (SELECT 1 FROM week_coins WHERE week = {monday})
            ON CONFLICT DO NOTHING
            """, c);
    }

    /// <summary>
    /// Pays the badge levels this account has reached and was not paid for yet; a level already paid keeps its row, so
    /// nothing is paid twice, even when a count later drops. Returns the levels paid now.
    /// </summary>
    /// <param name="levels">Each badge and the level it has reached.</param>
    /// <param name="coins">For the first level, the second, and so on; levels past its end get the last amount.</param>
    public async Task<List<BadgeCoins>> PayBadgesAsync(Guid me, IEnumerable<(string Badge, int Level)> levels, int[] coins, DateTimeOffset now, CancellationToken ct = default)
    {
        if (coins.Length == 0) return [];
        var paid = (await db.BadgeCoins.AsNoTracking().Where(b => b.AccountId == me).Select(b => new { b.Badge, b.Level }).ToListAsync(ct))
            .Select(b => (b.Badge, b.Level)).ToHashSet();
        var due = levels.SelectMany(b => Enumerable.Range(1, b.Level).Select(level => (b.Badge, Level: level)))
            .Where(b => !paid.Contains(b))
            .Select(b => new BadgeCoins { AccountId = me, Badge = b.Badge, Level = b.Level, Coins = coins[Math.Min(b.Level, coins.Length) - 1], At = now })
            .Where(b => b.Coins > 0).ToList();
        if (due.Count == 0) return [];
        db.BadgeCoins.AddRange(due);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { db.ChangeTracker.Clear(); return []; } // paid at the same moment by another request
        db.ChangeTracker.Clear();
        return due;
    }

    /// <summary>This account's place and coins on a week's board, if it got any.</summary>
    public Task<WeekCoins?> WeekAsync(Guid me, DateOnly monday, CancellationToken ct = default) =>
        db.WeekCoins.AsNoTracking().FirstOrDefaultAsync(w => w.Week == monday && w.AccountId == me, ct);

    /// <summary>Buys an item once; false when there are not enough coins or it was bought already.</summary>
    public async Task<bool> BuyAsync(Guid me, Guid item, int price, DateTimeOffset now, CancellationToken ct = default)
    {
        // One purchase at a time per account, so two at once cannot both spend the same coins.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({me.ToString()}, 0))", ct);
        var balance = await db.Database.SqlQuery<int>(BalanceSql(me)).SingleAsync(ct);
        if (balance < price) return false;
        var saved = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO purchases (account_id, item_id, price, at) VALUES ({me}, {item}, {price}, {now}) ON CONFLICT DO NOTHING
            """, ct) == 1;
        await tx.CommitAsync(ct);
        return saved;
    }

    /// <summary>The ids of everything this account bought.</summary>
    public async Task<HashSet<Guid>> OwnedAsync(Guid me, CancellationToken ct = default) =>
        [.. await db.Purchases.Where(p => p.AccountId == me).Select(p => p.ItemId).ToListAsync(ct)];

    /// <summary>The items for sale, by kind and order; with <paramref name="hidden"/> also those that are not.</summary>
    public async Task<List<ShopItem>> ItemsAsync(bool hidden = false, CancellationToken ct = default)
    {
        var all = cache is null ? await LoadAsync(ct) : await cache.GetOrCreateAsync(ItemsKey, async c => await LoadAsync(c), cancellationToken: ct);
        return hidden ? all : [.. all.Where(i => !i.Hidden)];
        Task<List<ShopItem>> LoadAsync(CancellationToken c) =>
            db.ShopItems.AsNoTracking().OrderBy(i => i.Kind).ThenBy(i => i.Order).ThenBy(i => i.CreatedAt).ToListAsync(c);
    }

    public Task<ShopItem?> ItemAsync(Guid id, CancellationToken ct = default) => db.ShopItems.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, ct);

    public async Task<LookRow> LookAsync(Guid me, CancellationToken ct = default) =>
        (await LooksAsync([me], ct)).GetValueOrDefault(me) ?? new(me, null, null, null, null);

    /// <summary>The looks of these accounts; one without any is left out.</summary>
    public Task<Dictionary<Guid, LookRow>> LooksAsync(IReadOnlyCollection<Guid> accounts, CancellationToken ct = default) =>
        db.Users.AsNoTracking()
            .Where(a => accounts.Contains(a.Id) && (a.LookIcon != null || a.LookColor != null || a.LookFrame != null || a.LookBackground != null))
            .ToDictionaryAsync(a => a.Id, a => new LookRow(a.Id, a.LookIcon, a.LookColor, a.LookFrame, a.LookBackground), ct);

    /// <summary>Puts on a value of a kind (icon, color, frame or background), or takes it off with null.</summary>
    public Task WearAsync(Guid me, string kind, string? value, CancellationToken ct = default)
    {
        var account = db.Users.Where(a => a.Id == me);
        return kind switch
        {
            "icon" => account.ExecuteUpdateAsync(s => s.SetProperty(a => a.LookIcon, value), ct),
            "color" => account.ExecuteUpdateAsync(s => s.SetProperty(a => a.LookColor, value), ct),
            "frame" => account.ExecuteUpdateAsync(s => s.SetProperty(a => a.LookFrame, value), ct),
            "background" => account.ExecuteUpdateAsync(s => s.SetProperty(a => a.LookBackground, value), ct),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    // ── Admin ──

    public async Task<List<ShopItemRow>> AllAsync(CancellationToken ct = default) =>
        [.. (await db.ShopItems.AsNoTracking().OrderBy(i => i.Kind).ThenBy(i => i.Order).ThenBy(i => i.CreatedAt)
            .Select(i => new { Item = i, Bought = db.Purchases.Count(p => p.ItemId == i.Id) }).ToListAsync(ct))
            .Select(r => new ShopItemRow(r.Item, r.Bought))];

    public async Task AddAsync(ShopItem item, CancellationToken ct = default)
    {
        db.ShopItems.Add(item);
        await db.SaveChangesAsync(ct);
        await ChangedAsync(ct);
    }

    /// <summary>Saves an item's value, price, rarity, order and whether it is for sale; false when it is gone.</summary>
    public async Task<bool> SaveAsync(ShopItem changed, CancellationToken ct = default)
    {
        var saved = await db.ShopItems.Where(i => i.Id == changed.Id).ExecuteUpdateAsync(s => s
            .SetProperty(i => i.Value, changed.Value).SetProperty(i => i.Price, changed.Price).SetProperty(i => i.Rarity, changed.Rarity)
            .SetProperty(i => i.Order, changed.Order).SetProperty(i => i.Hidden, changed.Hidden).SetProperty(i => i.Soon, changed.Soon), ct) == 1;
        await ChangedAsync(ct);
        return saved;
    }

    /// <summary>Deletes an item nobody bought; false for the others (hide those instead).</summary>
    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var deleted = await db.ShopItems.Where(i => i.Id == id && !db.Purchases.Any(p => p.ItemId == id)).ExecuteDeleteAsync(ct) == 1;
        await ChangedAsync(ct);
        return deleted;
    }

    private ValueTask ChangedAsync(CancellationToken ct) => cache?.RemoveAsync(ItemsKey, ct) ?? ValueTask.CompletedTask;
}
