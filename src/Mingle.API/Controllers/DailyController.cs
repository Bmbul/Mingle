using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Mingle.API.Admin;
using Mingle.Contracts;
using Mingle.DAL;

namespace Mingle.API.Controllers;

/// <summary>The daily question: everyone may read it; answering and the answers of others need an account and an answer of one's own.</summary>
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

    /// <summary>The last days I answered, the newest first. Apart from the state, which the main page asks for too and needs only today.</summary>
    [HttpGet("past")]
    [AllowAnonymous]
    public async Task<List<DailyDay>> Past(CancellationToken ct)
    {
        if (Me is not { } me) return [];
        List<DateOnly> days = [.. Enumerable.Range(1, DailyRules.PastDays).Select(d => Today.AddDays(-d))];
        var results = await daily.ResultsAsync(days, me, ct);
        if (results.Count == 0) return [];
        var questions = await daily.QuestionsAsync(results.Keys, ct);
        return [.. days.Where(results.ContainsKey).Select(d => Day(d, questions[d], results[d]))];
    }

    private async Task<DailyState> StateAsync(CancellationToken ct)
    {
        var question = await daily.QuestionAsync(Today, choose: true, ct);
        if (Me is not { } me) return new(question is null ? null : Day(Today, question, null));
        var today = question is null ? null : Day(Today, question, (await daily.ResultsAsync([Today], me, ct)).GetValueOrDefault(Today));
        return new(today, await progress.StreakAsync(me, ct), Week: await WeekAsync(me, ct));
    }

    private async Task<RewardWeek> WeekAsync(Guid me, CancellationToken ct) =>
        PlayerProgress.Week(await daily.DaysAsync(me, ct), Today, me, config.Current.Xp);

    private static DailyDay Day(DateOnly day, DAL.Entities.DailyQuestion q, DailyResults? results) =>
        new(day, SharedDecksController.Names(q.Text), Options(q), results?.Mine,
            results is null ? [] : [.. q.OptionsEn.Select((_, i) => results.Counts.GetValueOrDefault(i))],
            results is null ? [] : [.. results.Friends.Select(f => new FriendAnswer(f.Id.ToString(), f.Username, f.Name, f.Option, ShopController.ToLook(f.Look)))]);

    public static Dictionary<string, List<string>> Options(DAL.Entities.DailyQuestion q) =>
        new() { ["hy"] = [.. q.OptionsHy], ["ru"] = [.. q.OptionsRu], ["en"] = [.. q.OptionsEn] };
}
