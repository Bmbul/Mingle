using System.Net;
using System.Net.Http.Json;
using Mingle.API.Admin;
using Microsoft.Extensions.DependencyInjection;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.DAL.Entities;

namespace Mingle.API.Tests;

/// <summary>The daily question and friends' profiles through the API, on a real database (needs Docker).</summary>
public sealed class DailyTests(GoogleSignInTests.App app) : IClassFixture<GoogleSignInTests.App>
{
    private HttpClient Guest() => app.CreateClient(new() { BaseAddress = new("https://localhost") });

    private async Task<(HttpClient Phone, string Id)> PlayerAsync(string name)
    {
        var phone = Guest();
        var response = await phone.PostAsJsonAsync("/api/account/register", new RegisterRequest($"{name}@test.dev", name, "long enough"));
        response.EnsureSuccessStatusCode();
        return (phone, name);
    }

    [Theory]
    [InlineData("2026-12-16T19:59:59Z", "2026-12-16")]
    [InlineData("2026-12-16T20:00:00Z", "2026-12-17")] // midnight in Armenia
    public void The_app_and_the_server_change_the_day_together(string moment, string day)
    {
        var at = DateTimeOffset.Parse(moment);
        Assert.Equal(DateOnly.Parse(day), DailyRules.Today(at));
        Assert.Equal(MingleDay.Of(at), DailyRules.Today(at));
    }

    [Fact]
    public async Task Friends_see_each_others_answers_and_profiles_and_nobody_else_does()
    {
        var guest = Guest();
        var question = (await guest.GetFromJsonAsync<DailyState>("/api/daily"))!;
        Assert.NotNull(question.Today);
        Assert.Null(question.Streak);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsJsonAsync("/api/daily/answer", new DailyAnswerBody(question.Today.Day, 0))).StatusCode);

        var (ani, _) = await PlayerAsync("DailyAni");
        var (arman, _) = await PlayerAsync("DailyArman");
        var (stranger, _) = await PlayerAsync("DailyVahe");
        await ani.PostAsJsonAsync("/api/friends/requests", new FriendRequestBody("DailyArman", null));
        await arman.PostAsJsonAsync("/api/friends/requests", new FriendRequestBody("DailyAni", null));
        var friend = Assert.Single((await ani.GetFromJsonAsync<FriendsOverview>("/api/friends"))!.Friends);

        async Task<HttpResponseMessage> Answer(HttpClient who, int option, int days = 0) =>
            await who.PostAsJsonAsync("/api/daily/answer", new DailyAnswerBody(question.Today.Day.AddDays(days), option));
        Assert.Equal(HttpStatusCode.BadRequest, (await Answer(arman, 9)).StatusCode);
        Assert.Null((await (await Answer(arman, 1, days: -1)).Content.ReadFromJsonAsync<DailyState>())!.Today!.Mine); // yesterday's screen
        var his = (await (await Answer(arman, 1)).Content.ReadFromJsonAsync<DailyState>())!;
        Assert.InRange(his.Gain!.Xp, 15, 25);
        Assert.Equal((1, his.Gain.Xp), (his.Week!.Day, his.Week.Xp[0]));
        Assert.Equal((new StreakInfo(1, 1, true), his.Gain.Xp), (his.Streak!, his.Gain.Total));
        Assert.Null((await (await Answer(arman, 0)).Content.ReadFromJsonAsync<DailyState>())!.Gain); // once a day

        var before = (await ani.GetFromJsonAsync<DailyState>("/api/daily"))!.Today!;
        Assert.Empty(before.Counts); // nothing of the others before her own answer
        Assert.Empty(before.Friends);
        var hers = (await (await Answer(ani, 0)).Content.ReadFromJsonAsync<DailyState>())!.Today!;
        Assert.Equal((1, 1), (hers.Counts[0], hers.Counts[1]));
        Assert.Equal((friend.Id, 1), (Assert.Single(hers.Friends).Id, hers.Friends[0].Option));

        // Her answer two days ago is on the page of the question, a day she missed is not, and a guest has none.
        using (var scope = app.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<DailyStore>();
            var me = Guid.Parse((await ani.GetFromJsonAsync<AccountInfo>("/api/account/me"))!.Id);
            foreach (var ago in new[] { 1, 2, DailyRules.PastDays + 1 }) await store.QuestionAsync(question.Today.Day.AddDays(-ago), choose: true);
            foreach (var ago in new[] { 2, DailyRules.PastDays + 1 }) await store.AnswerAsync(question.Today.Day.AddDays(-ago), me, 1, 0, 0, DateTimeOffset.UtcNow);
        }
        var past = Assert.Single((await ani.GetFromJsonAsync<List<Contracts.DailyDay>>("/api/daily/past"))!);
        Assert.Equal((question.Today.Day.AddDays(-2), 1, 1), (past.Day, past.Mine, past.Counts[1]));
        Assert.Empty((await guest.GetFromJsonAsync<List<Contracts.DailyDay>>("/api/daily/past"))!);

        var profile = (await ani.GetFromJsonAsync<FriendProfile>($"/api/friends/{friend.Id}?lang=hy"))!;
        Assert.Equal(("DailyArman", his.Gain.Total, 0, 1, 0), (profile.Username, profile.Xp, profile.Games, profile.Streak.Current, profile.Together));
        Assert.Equal(9, profile.Badges.Count); // the missing ones too
        Assert.All(profile.Badges, b => Assert.Equal(b.Reached, b.Have));
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/friends/{friend.Id}")).StatusCode);
        Assert.Equal(9, (await ani.GetFromJsonAsync<Progress>("/api/xp/progress"))!.Badges.Count);
    }

    [Theory]
    [InlineData(new int[0], 1)]
    [InlineData(new[] { 1 }, 2)]
    [InlineData(new[] { 0 }, 1)] // answered today already
    [InlineData(new[] { 0, 1, 2 }, 3)]
    [InlineData(new[] { 1, 2, 3, 4, 5, 6 }, 7)]
    [InlineData(new[] { 0, 1, 2, 3, 4, 5, 6 }, 7)]
    [InlineData(new[] { 1, 2, 3, 4, 5, 6, 7 }, 1)] // the seven start again
    [InlineData(new[] { 2, 3 }, 3)] // one missed day is forgiven
    [InlineData(new[] { 3, 4 }, 1)] // two are not
    public void Seven_days_of_answers_give_more_and_more(int[] daysAgo, int day)
    {
        var today = new DateOnly(2026, 12, 14);
        var (account, xp) = (Guid.NewGuid(), new XpSettings());
        var days = daysAgo.Select(d => today.AddDays(-d)).ToList();
        var week = PlayerProgress.Week(days, today, account, xp);
        Assert.Equal(day, week.Day);
        Assert.Equal(week.Xp, PlayerProgress.Week(days, today, account, xp).Xp); // the screen's promise is kept
        Assert.Equal(week.Xp.Order(), week.Xp);
        Assert.Equal([20, 30, 40, 50, 60, 70, 150], Enumerable.Range(1, 7).Select(xp.DailyOn));
        Assert.All(week.Xp.Select((x, i) => (x, Average: xp.DailyOn(i + 1))), p => Assert.InRange(p.x, p.Average * 3 / 4, p.Average * 5 / 4));
    }

    [Fact]
    public void Broken_questions_from_the_ai_are_left_out()
    {
        const string good = """{"hy":"Սուրճ, թե՞ թեյ","ru":"Кофе или чай?","en":"Coffee or tea?","hy_options":["Սուրճ","Թեյ"],"ru_options":["Кофе","Чай"],"en_options":["Coffee","Tea"]}""";
        var uneven = good.Replace("\"Кофе\",\"Чай\"", "\"Кофе\"");
        var empty = good.Replace("Coffee or tea?", " ");
        var question = Assert.Single(DailyPrompt.Parse($$"""{"questions":[{{uneven}},{{good}},{{empty}}]}"""));
        Assert.False(question.Approved);
        Assert.Equal(["Սուրճ", "Թեյ"], question.OptionsHy);
    }

    [Fact]
    public async Task Friends_to_invite_come_most_recently_played_first_then_by_name()
    {
        var (me, _) = await PlayerAsync("InvMe");
        foreach (var name in new[] { "InvBea", "InvAda", "InvDan", "InvCara" })
        {
            var (friend, _) = await PlayerAsync(name);
            await me.PostAsJsonAsync("/api/friends/requests", new FriendRequestBody(name, null));
            await friend.PostAsJsonAsync("/api/friends/requests", new FriendRequestBody("InvMe", null));
        }
        var ids = (await me.GetFromJsonAsync<FriendsOverview>("/api/friends"))!.Friends.ToDictionary(f => f.Username, f => Guid.Parse(f.Id));
        var mine = (await me.GetFromJsonAsync<AccountInfo>("/api/account/me"))!.Id;

        // Dan two days ago, Cara yesterday; Ada and Bea never.
        using (var scope = app.Services.CreateScope())
        {
            var now = DateTimeOffset.UtcNow;
            GameFinish Finish(Guid who, DateTimeOffset at) => new() { AccountId = who, Game = "spy", Online = true, Xp = 50, At = at };
            await scope.ServiceProvider.GetRequiredService<IXpStore>().AddAsync([
                Finish(Guid.Parse(mine), now.AddDays(-2)), Finish(ids["InvDan"], now.AddDays(-2)),
                Finish(Guid.Parse(mine), now.AddDays(-1)), Finish(ids["InvCara"], now.AddDays(-1))]);
        }

        var order = (await me.GetFromJsonAsync<List<FriendInfo>>("/api/friends/invite"))!.Select(f => f.Username);
        Assert.Equal(["InvCara", "InvDan", "InvAda", "InvBea"], order);
    }
}
