using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mingle.Contracts;
using Mingle.DAL;

namespace Mingle.API.Controllers;

/// <summary>The locked games and decks the signed-in account has unlocked, and unlocking one more.</summary>
[ApiController]
[Authorize]
[Route("api/unlocks")]
public sealed class UnlocksController(IUnlockStore unlocks, CardPlayStore cardPlays, Admin.GameConfigStore config, TimeProvider clock) : ControllerBase
{
    private Guid Me => AccountController.AccountId(User) ?? throw new UnauthorizedAccessException();

    [HttpGet]
    public async Task<UnlockState> Get(CancellationToken ct) =>
        new([.. await unlocks.GetAsync([Me], ct)], await cardPlays.CountAsync(Me, ct));

    /// <summary>Unlocks an item whose condition the account meets; 409 when it does not (or it is not locked).</summary>
    [HttpPost("{item}")]
    public async Task<IActionResult> Unlock(string item, CancellationToken ct)
    {
        if (!config.Current.CanUnlock(item, await cardPlays.CountAsync(Me, ct))) return Conflict();
        await unlocks.AddAsync(Me, item, clock.GetUtcNow(), ct);
        return NoContent();
    }
}
