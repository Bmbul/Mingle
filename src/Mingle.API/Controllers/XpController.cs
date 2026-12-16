using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mingle.Contracts;

namespace Mingle.API.Controllers;

/// <summary>The signed-in account's XP. Online games give it by themselves; one-phone games are reported here.</summary>
[ApiController]
[Authorize]
[Route("api/xp")]
public sealed class XpController(XpAwards xp) : ControllerBase
{
    private Guid Me => AccountController.AccountId(User) ?? throw new UnauthorizedAccessException();

    [HttpGet]
    public async Task<XpState> Get(CancellationToken ct) => new((await xp.TotalsAsync([Me], ct)).GetValueOrDefault(Me));

    /// <summary>My day streak and badges, earned or not.</summary>
    [HttpGet("progress")]
    public Task<Progress> Progress([FromServices] PlayerProgress progress, CancellationToken ct) => progress.GetAsync(Me, ct);

    [HttpPost]
    public async Task<ActionResult<XpGain>> Finished(FinishedGame body)
    {
        if (body.Game is not { Length: > 0 and <= 32 }) return BadRequest();
        // Not cancelled when the phone leaves the page: the game was finished.
        return (await xp.GiveAsync(body.Game, online: false, new Dictionary<Guid, bool> { [Me] = false }, ct: CancellationToken.None))[Me];
    }
}
