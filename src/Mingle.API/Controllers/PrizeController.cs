using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Mingle.API.Admin;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.DAL.Entities;
using Mingle.Engine;

namespace Mingle.API.Controllers;

/// <summary>The weekly prize: play on enough days of a week and choose one of two new decks.</summary>
[ApiController]
[Authorize]
[Route("api/prize")]
public sealed class PrizeController(PrizeStore prizes, StarterDeckStore decks, GameConfigStore config, TimeProvider clock) : ControllerBase
{
    private Guid? Me => AccountController.AccountId(User);

    /// <summary>The pair this player can win or has just won; nothing (204) before the first pair starts.</summary>
    [HttpGet]
    [AllowAnonymous]
    public Task<PrizeState?> Get(CancellationToken ct) => StateAsync(ct);

    /// <summary>Every prize deck this account won or bought, by id: they are its own to play, but not to share.</summary>
    [HttpGet("won")]
    public async Task<List<string>> Won(CancellationToken ct) => [.. (await prizes.OwnedDecksAsync(Me!.Value, ct)).Select(id => id.ToString())];

    [HttpPost]
    [EnableRateLimiting(DecksController.WritePolicy)]
    public async Task<ActionResult<PrizeState?>> Choose(PrizeChoiceBody body, CancellationToken ct)
    {
        if (await StateAsync(ct) is not { } state) return NotFound();
        // Chosen already on another phone, or an old screen: the state as it is now comes back, nothing is saved.
        if (state.PairId != body.PairId || state.Chosen is not null) return state;
        if (!state.Ready || state.Decks.All(d => d.Id != body.DeckId)) return BadRequest();
        await prizes.ChooseAsync(Guid.Parse(state.PairId), Me!.Value, Guid.Parse(body.DeckId), clock.GetUtcNow(), ct);
        return await StateAsync(ct, Guid.Parse(state.PairId));
    }

    /// <param name="justChosen">Show this pair, with the choice that was just made from it.</param>
    private async Task<PrizeState?> StateAsync(CancellationToken ct, Guid? justChosen = null)
    {
        var today = MingleDay.Of(clock.GetUtcNow());
        var all = await prizes.PairsAsync(ct);
        var started = all.Where(p => p.StartsOn <= today).ToList();
        if (started.Count == 0) return null;

        var need = config.Current.PrizeDays;
        var now = started[^1];
        if (Me is not { } me) return await ShowAsync(now, null, false, null);

        var chosen = await prizes.ChoicesAsync(me, ct);
        var played = await prizes.GameDaysAsync(me, started[0].StartsOn, ct);
        // A prize that was earned waits, also when a newer pair has started.
        var ready = started.FirstOrDefault(p => !chosen.ContainsKey(p.Id) && PrizeRules.Earned(played, p.StartsOn, Until(p), need));
        var pair = started.FirstOrDefault(p => p.Id == justChosen) ?? ready ?? now;
        return await ShowAsync(pair, Math.Min(need, played.Count(d => d >= PrizeRules.Monday(today))), pair == ready, chosen.TryGetValue(pair.Id, out var mine) ? mine : null);

        DateOnly? Until(PrizePair pair) => all.FirstOrDefault(p => p.StartsOn > pair.StartsOn)?.StartsOn;

        async Task<PrizeState> ShowAsync(PrizePair pair, int? days, bool ready, Guid? mine) =>
            new(pair.Id.ToString(), [.. (await decks.LabelsAsync([pair.FirstDeckId, pair.SecondDeckId], ct)).Select(Describe)], need, days, ready, mine?.ToString(),
                all.FirstOrDefault(p => p.StartsOn > today)?.StartsOn);
    }

    private static PrizeDeck Describe(DeckLabel deck) => new(deck.Id.ToString(), deck.Names.ToDictionary(n => n.Key.Code(), n => n.Value), deck.Style.ToString());
}
