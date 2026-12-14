using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.DAL.Entities;
using Mingle.Engine;

namespace Mingle.API.Controllers;

/// <summary>Decks players share with everyone: looking is open to all, sharing, getting, liking and reporting need an account.</summary>
[ApiController]
[Authorize]
[Route("api/shared")]
public sealed class SharedDecksController(SharedDeckStore shared, TimeProvider clock) : ControllerBase
{
    private Guid Me => AccountController.AccountId(User) ?? throw new UnauthorizedAccessException();

    /// <param name="lang">Only decks with cards in this language.</param>
    /// <param name="game">A deck style ("Quiz"), or none for every game.</param>
    /// <param name="best">The most liked first, instead of the newest.</param>
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List([FromQuery] string lang, [FromQuery] string? game, [FromQuery] int skip, [FromQuery] bool best, CancellationToken ct)
    {
        if (!Langs.TryParse(lang, out var l)) return BadRequest(new { error = "Unknown language." });
        DeckStyle? style = null;
        if (game is { Length: > 0 })
        {
            if (!Enum.TryParse<DeckStyle>(game, out var s) || !Enum.IsDefined(s)) return BadRequest(new { error = "Unknown game." });
            style = s;
        }
        var (decks, more) = await shared.ListAsync(AccountController.AccountId(User), l, style, skip, best, ct: ct);
        return Ok(new SharedDeckPage([.. decks.Select(Info)], more));
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<IActionResult> State(Guid id, CancellationToken ct)
    {
        if (await shared.StateAsync(id, AccountController.AccountId(User), ct) is not { } s) return NotFound();
        // Whoever got the deck still sees whose it is after the owner stops sharing it.
        return Ok(new SharedDeckState(s.Shared, s.Hidden && s.Mine, s.Mine, s.Got, s.Reported, s.Shared || s.Got ? s.Owner : null, s.Shared || s.Mine ? s.Gets : 0,
            s.Shared || s.Mine ? s.Likes : 0, s.Liked, s.Shared ? Names(s.Name) : null));
    }

    /// <summary>The shared decks this account got, and whose they are.</summary>
    [HttpGet("got")]
    public async Task<List<GotDeck>> Got(CancellationToken ct) => [.. (await shared.GotAsync(Me, ct)).Select(d => new GotDeck(d.Id.ToString(), d.Owner))];

    [HttpPut("{id:guid}")]
    [EnableRateLimiting(DecksController.WritePolicy)]
    public Task<IActionResult> Share(Guid id, CancellationToken ct) => SetShared(id, true, ct);

    [HttpDelete("{id:guid}")]
    [EnableRateLimiting(DecksController.WritePolicy)]
    public Task<IActionResult> Unshare(Guid id, CancellationToken ct) => SetShared(id, false, ct);

    private async Task<IActionResult> SetShared(Guid id, bool share, CancellationToken ct) =>
        await shared.ShareAsync(id, Me, share, clock.GetUtcNow(), ct) switch
        {
            ShareResult.Done => NoContent(),
            ShareResult.TooFewCards => BadRequest(new { error = $"A shared deck needs at least {SharedDeckStore.MinCards} cards." }),
            _ => NotFound(),
        };

    [HttpPost("{id:guid}/get")]
    [EnableRateLimiting(DecksController.WritePolicy)]
    public async Task<IActionResult> GetDeck(Guid id, CancellationToken ct) =>
        await shared.GetAsync(id, Me, clock.GetUtcNow(), ct) ? NoContent() : NotFound();

    [HttpDelete("{id:guid}/get")]
    public async Task<IActionResult> Drop(Guid id, CancellationToken ct)
    {
        await shared.DropAsync(id, Me, ct);
        return NoContent();
    }

    [HttpPut("{id:guid}/like")]
    [EnableRateLimiting(DecksController.WritePolicy)]
    public async Task<IActionResult> Like(Guid id, CancellationToken ct) =>
        await shared.LikeAsync(id, Me, clock.GetUtcNow(), ct) ? NoContent() : NotFound();

    [HttpDelete("{id:guid}/like")]
    [EnableRateLimiting(DecksController.WritePolicy)]
    public async Task<IActionResult> Unlike(Guid id, CancellationToken ct)
    {
        await shared.UnlikeAsync(id, Me, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/report")]
    [EnableRateLimiting(DecksController.WritePolicy)]
    public async Task<IActionResult> Report(Guid id, CancellationToken ct) =>
        await shared.ReportAsync(id, Me, clock.GetUtcNow(), ct) ? NoContent() : NotFound();

    public static SharedDeckInfo Info(SharedDeckRow d) =>
        new(d.Id.ToString(), Names(d.Name), StyleOf(d.KindId), d.Cards, d.Owner, d.Gets, d.Mine, d.Got, d.Likes);

    public static Dictionary<string, string> Names(LocalizedText name) => name.Present().ToDictionary(n => n.Lang.Code(), n => n.Value);

    /// <summary>The game of a deck, from its first card (an empty deck counts as questions, as in the engine).</summary>
    public static string StyleOf(short kindId) =>
        (kindId == 0 ? DeckStyle.Questions : CardKinds.Get(DAL.Entities.CardKind.CodeOf(kindId)).Style).ToString();
}
