using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Mingle.API.Admin;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.Engine;

namespace Mingle.API.Controllers;

/// <summary>Coins and the shop: looks for the player's circle and profile, and the weekly prize decks a player did not get.</summary>
[ApiController]
[Authorize]
[Route("api/shop")]
public sealed class ShopController(CoinStore coins, PrizeStore prizes, StarterDeckStore decks, GameConfigStore config, PlayerProgress progress, TimeProvider clock) : ControllerBase
{
    private Guid Me => AccountController.AccountId(User)!.Value;

    [HttpGet]
    public async Task<ActionResult<ShopState>> Get(CancellationToken ct) =>
        config.Current.Features.Coins ? await StateAsync(ct) : NotFound();

    /// <summary>Buys a shop item or a prize deck; what the shop looks like after it, or 409 when there are not enough coins.</summary>
    [HttpPost("buy")]
    [EnableRateLimiting(DecksController.WritePolicy)]
    public async Task<ActionResult<ShopState>> Buy(BuyBody body, CancellationToken ct)
    {
        if (!config.Current.Features.Coins) return NotFound();
        if (!Guid.TryParse(body.Id, out var id)) return BadRequest();
        int price;
        if (await coins.ItemAsync(id, ct) is { } item)
        {
            if (item.Hidden) return NotFound();
            price = item.Price;
        }
        else
        {
            var deck = (await DecksAsync(ct)).FirstOrDefault(d => d.Deck.Id == body.Id);
            if (deck is null) return NotFound();
            price = deck.Price;
        }
        if (!await coins.BuyAsync(Me, id, price, clock.GetUtcNow(), ct) && !(await coins.OwnedAsync(Me, ct)).Contains(id))
            return Conflict(await StateAsync(ct));
        return await StateAsync(ct);
    }

    /// <summary>The drawings of the shop's icons by name, for the phone apps; the website has them built in.</summary>
    [HttpGet("art")]
    [AllowAnonymous]
    public Dictionary<string, string> Art() => ShopArt.Icons.Keys.ToDictionary(k => k, k => ShopArt.Svg(k)!);

    /// <summary>Puts on an item the player owns, or takes a kind off; works also while coins are off.</summary>
    [HttpPut("wear")]
    [EnableRateLimiting(DecksController.WritePolicy)]
    public async Task<ActionResult<Look>> Wear(WearBody body, CancellationToken ct)
    {
        if (!ShopRules.Kinds.Contains(body.Kind)) return BadRequest();
        string? value = null;
        if (body.Id is not null)
        {
            if (!Guid.TryParse(body.Id, out var id) || await coins.ItemAsync(id, ct) is not { } item || item.Kind != body.Kind
                || !(await coins.OwnedAsync(Me, ct)).Contains(id)) return NotFound();
            value = item.Value;
        }
        await coins.WearAsync(Me, body.Kind, value, ct);
        return ToLook(await coins.LookAsync(Me, ct)) ?? Look.None;
    }

    /// <summary>Null for the plain look, so lists of people stay small.</summary>
    public static Look? ToLook(LookRow? row) =>
        row is null || (row.Icon ?? row.Color ?? row.Frame ?? row.Background) is null ? null : new(row.Icon, row.Color, row.Frame, row.Background);

    private async Task<ShopState> StateAsync(CancellationToken ct)
    {
        var me = Me;
        var settings = config.Current.Coins;
        var lastWeek = PrizeRules.Monday(MingleDay.Of(clock.GetUtcNow())).AddDays(-7);
        await coins.PayWeekAsync(lastWeek, [.. settings.Week], ct);
        await progress.PayBadgesAsync(me, [.. settings.Badge], ct); // levels reached away from games, like likes on a deck
        var week = await coins.WeekAsync(me, lastWeek, ct);
        var owned = await coins.OwnedAsync(me, ct);
        var items = (await coins.ItemsAsync(hidden: true, ct))
            .Select(i => (Item: i, Owned: owned.Contains(i.Id)))
            .Where(i => !i.Item.Hidden || i.Owned || (i.Item.Soon && config.Current.Features.ShopSoon)) // a hidden item stays with those who bought it
            .Select(i => new ShopItemInfo(i.Item.Id.ToString(), i.Item.Kind, i.Item.Value, i.Item.Price, i.Owned, i.Item.Rarity, Soon: i.Item.Hidden && !i.Owned))
            .OrderBy(i => i.Soon); // what can be bought comes first
        return new(await coins.BalanceAsync(me, ct), ToLook(await coins.LookAsync(me, ct)) ?? Look.None, [.. items], await DecksAsync(ct),
            week is null ? null : new(week.Week, week.Place, week.Coins));
    }

    /// <summary>
    /// The prize decks of pairs that have started, that this player has or may buy: the other deck of a pair they chose
    /// from, and both decks of a pair whose weeks are over.
    /// </summary>
    private async Task<List<ShopDeck>> DecksAsync(CancellationToken ct)
    {
        if (!config.Current.Features.Prize) return [];
        var today = MingleDay.Of(clock.GetUtcNow());
        var pairs = await prizes.PairsAsync(ct);
        var chosen = await prizes.ChoicesAsync(Me, ct);
        var has = await prizes.OwnedDecksAsync(Me, ct);
        var shown = pairs.Where((p, i) => p.StartsOn <= today && (chosen.ContainsKey(p.Id) || (i + 1 < pairs.Count && pairs[i + 1].StartsOn <= today)))
            .SelectMany(p => new[] { p.FirstDeckId, p.SecondDeckId }).ToList();
        if (shown.Count == 0) return [];
        var price = config.Current.Coins.Deck;
        return [.. (await decks.LabelsAsync(shown, ct)).Select(d => new ShopDeck(
            new(d.Id.ToString(), d.Names.ToDictionary(n => n.Key.Code(), n => n.Value), d.Style.ToString()), price, has.Contains(d.Id)))];
    }
}
