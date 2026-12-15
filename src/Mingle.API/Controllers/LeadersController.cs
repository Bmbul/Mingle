using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mingle.API.Admin;
using Mingle.Contracts;
using Mingle.DAL;

namespace Mingle.API.Controllers;

/// <summary>Leaderboards: the most XP of all time, or the most games this week (from Monday, Armenian time).</summary>
[ApiController]
[Authorize]
[Route("api/leaders")]
public sealed class LeadersController(ProgressStore progress, FriendStore friends, GameConfigStore config, TimeProvider clock) : ControllerBase
{
    public const int Top = 100;

    /// <summary>The top <see cref="Top"/>, and my own place after them when I am lower.</summary>
    /// <param name="week">Games this week instead of XP.</param>
    /// <param name="mine">Only my friends and me.</param>
    [HttpGet]
    public async Task<ActionResult<List<LeaderRow>>> Get([FromQuery] bool week, [FromQuery] bool mine, CancellationToken ct)
    {
        if (!config.Current.Features.Leaders || AccountController.AccountId(User) is not { } me) return NotFound();
        Guid[]? among = mine ? [me, .. (await friends.ListAsync(me, ct)).Friends.Select(f => f.Id)] : null;
        var since = week ? MingleDay.Start(PrizeRules.Monday(MingleDay.Of(clock.GetUtcNow()))) : (DateTimeOffset?)null;
        return (await progress.LeadersAsync(me, since, among, Top, ct)).Select(p => new LeaderRow(p.Name, p.Value, p.Rank, p.Id == me)).ToList();
    }
}
