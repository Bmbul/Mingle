using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Mingle.API.Admin;
using Mingle.Contracts;
using Mingle.DAL;

namespace Mingle.API.Controllers;

/// <summary>The daily question: everyone may read it; answering, the answers of others and reactions need an account and an answer of one's own.</summary>
[ApiController]
[Authorize]
[Route("api/daily")]
public sealed class DailyController(DailyStore daily, PlayerProgress progress, IXpStore xp, GameConfigStore config, TimeProvider clock) : ControllerBase
{
    private Guid? Me => AccountController.AccountId(User);

    private DateOnly Today => MingleDay.Of(clock.GetUtcNow());

    [HttpGet]
    [AllowAnonymous]
    public Task<DailyState> Get(CancellationToken ct) => StateAsync(ct);

    [HttpPost("answer")]
    [EnableRateLimiting(DecksController.WritePolicy)]
    public async Task<ActionResult<DailyState>> Answer(DailyAnswerBody body, CancellationToken ct)
    {
        // The question on the screen was yesterday's: the new one comes back, nothing is saved.
        if (body.Day != Today) return await StateAsync(ct);
        if (await daily.QuestionAsync(body.Day, choose: true, ct) is not { } question) return NotFound();
        if (body.Option < 0 || body.Option >= question.OptionsEn.Length) return BadRequest();

        var me = Me!.Value;
        var week = await WeekAsync(me, ct);
        var gives = week.Xp[week.Day - 1];
        var coins = config.Current.Features.Coins ? config.Current.Coins.RollDaily(Random.Shared) : 0;
        var saved = await daily.AnswerAsync(body.Day, me, body.Option, gives, coins, clock.GetUtcNow(), ct);
        var state = await StateAsync(ct);
        if (!saved) return state; // answered before, on another phone: the first one stays
        var total = (await xp.GetAsync([me], clock.GetUtcNow(), ct))[me].Total;
        var badges = config.Current.Features.Coins ? await progress.PayBadgesAsync(me, [.. config.Current.Coins.Badge], ct) : null;
        return state with { Gain = new(gives, total, Coins: coins, Badges: badges) };
    }

    /// <summary>Leaves an emoji on a friend's answer of today or yesterday, or takes it back.</summary>
    [HttpPut("reaction")]
    [EnableRateLimiting(DecksController.WritePolicy)]
    public async Task<IActionResult> React(DailyReactionBody body, CancellationToken ct)
    {
        if (body.Emoji is not null && !DailyRules.Emojis.Contains(body.Emoji)) return BadRequest();
        if (!Guid.TryParse(body.FriendId, out var friend) || (body.Day != Today && body.Day != Today.AddDays(-1))) return NotFound();
        return await daily.ReactAsync(body.Day, Me!.Value, friend, body.Emoji, ct) ? NoContent() : NotFound();
    }

    private async Task<DailyState> StateAsync(CancellationToken ct)
    {
        var today = await DayAsync(Today, choose: true, ct);
        if (Me is not { } me) return new(today);
        var yesterday = await DayAsync(Today.AddDays(-1), choose: false, ct);
        return new(today, yesterday is { Mine: not null } ? yesterday : null, await progress.StreakAsync(me, ct), Week: await WeekAsync(me, ct));
    }

    private async Task<RewardWeek> WeekAsync(Guid me, CancellationToken ct) =>
        PlayerProgress.Week(await daily.DaysAsync(me, ct), Today, me, config.Current.Xp);

    private async Task<DailyDay?> DayAsync(DateOnly day, bool choose, CancellationToken ct)
    {
        if (await daily.QuestionAsync(day, choose, ct) is not { } q) return null;
        var results = Me is { } me ? await daily.ResultsAsync(day, me, ct) : null;
        return new(day, SharedDecksController.Names(q.Text), Options(q), results?.Mine,
            results is null ? [] : [.. q.OptionsEn.Select((_, i) => results.Counts.GetValueOrDefault(i))],
            results is null ? [] : [.. results.Friends.Select(f => new FriendAnswer(f.Id.ToString(), f.Username, f.Name, f.Option, f.Reaction, ShopController.ToLook(f.Look)))],
            results is null ? [] : [.. results.Reactions.Select(r => new ReactionInfo(r.Name, r.Emoji))]);
    }

    public static Dictionary<string, List<string>> Options(DAL.Entities.DailyQuestion q) =>
        new() { ["hy"] = [.. q.OptionsHy], ["ru"] = [.. q.OptionsRu], ["en"] = [.. q.OptionsEn] };
}
