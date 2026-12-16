using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.DAL.Entities;
using Mingle.Engine;

namespace Mingle.API.Tests;

/// <summary>The weekly prize through the API, on a real database (needs Docker).</summary>
public sealed class PrizeTests(GoogleSignInTests.App app) : IClassFixture<GoogleSignInTests.App>
{
    private static readonly DateOnly Monday = new(2026, 12, 14);

    [Theory]
    [InlineData("14,16,20", true)] // Monday to Sunday is one week
    [InlineData("14,16,21", false)] // the third day is in the next week
    [InlineData("11,12,13", false)] // before the pair started
    [InlineData("28,29,30", false)] // the next pair's
    public void Three_days_of_one_week_earn_it(string days, bool earned) =>
        Assert.Equal(earned, PrizeRules.Earned(days.Split(',').Select(d => new DateOnly(2026, 12, int.Parse(d))), Monday, Monday.AddDays(14), 3));

    [Fact]
    public async Task Playing_three_days_opens_a_choice_and_only_the_chosen_deck_for_that_player()
    {
        await DecksAsync(Phone()); // the app caches its decks as it starts; wait for that, so adding the pair below clears it
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MingleDbContext>();
        var today = MingleDay.Of(DateTimeOffset.UtcNow);
        var monday = PrizeRules.Monday(today);
        // The test runs on any day: an old pair, played in its own week, and the pair that is there now.
        await db.PrizePairs.ExecuteUpdateAsync(p => p.SetProperty(x => x.StartsOn, monday.AddDays(-14)));
        var old = await db.PrizePairs.AsNoTracking().SingleAsync();
        var others = await db.Decks.Where(d => d.EditKeyHash == null && d.Id != old.FirstDeckId && d.Id != old.SecondDeckId).OrderBy(d => d.Id).Select(d => d.Id).Take(2).ToListAsync();
        Assert.Null(await scope.ServiceProvider.GetRequiredService<PrizeStore>().AddAsync(new() { StartsOn = monday, FirstDeckId = others[0], SecondDeckId = others[1] }));
        Assert.NotNull(await new PrizeStore(db).AddAsync(new() { StartsOn = monday.AddDays(7), FirstDeckId = others[0], SecondDeckId = old.FirstDeckId })); // a prize only once

        var guest = Phone();
        var shown = (await guest.GetFromJsonAsync<PrizeState>("/api/prize"))!;
        Assert.Equal((null, false, others[0].ToString()), (shown.Days, shown.Ready, shown.Decks[0].Id));
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsJsonAsync("/api/prize", new PrizeChoiceBody(shown.PairId, shown.Decks[0].Id))).StatusCode);

        var ani = Phone();
        (await ani.PostAsJsonAsync("/api/account/register", new RegisterRequest("PrizeAni@test.dev", "PrizeAni", "long enough"))).EnsureSuccessStatusCode();
        var me = await db.Users.Where(u => u.UserName == "PrizeAni").Select(u => u.Id).SingleAsync();
        await PlayAsync(-14, -13);
        var before = (await ani.GetFromJsonAsync<PrizeState>("/api/prize"))!;
        Assert.False(before.Ready);
        Assert.Equal(HttpStatusCode.BadRequest, (await ani.PostAsJsonAsync("/api/prize", new PrizeChoiceBody(before.PairId, before.Decks[0].Id))).StatusCode);
        Assert.DoesNotContain(await DecksAsync(ani), d => d == old.FirstDeckId.ToString());

        await PlayAsync(-12);
        var ready = (await ani.GetFromJsonAsync<PrizeState>("/api/prize"))!; // the old one waited
        Assert.Equal((old.Id.ToString(), true, null), (ready.PairId, ready.Ready, ready.Chosen));
        Assert.Equal(HttpStatusCode.BadRequest, (await ani.PostAsJsonAsync("/api/prize", new PrizeChoiceBody(ready.PairId, others[0].ToString()))).StatusCode);
        var won = (await (await ani.PostAsJsonAsync("/api/prize", new PrizeChoiceBody(ready.PairId, old.SecondDeckId.ToString()))).Content.ReadFromJsonAsync<PrizeState>())!;
        Assert.Equal((ready.PairId, old.SecondDeckId.ToString(), false), (won.PairId, won.Chosen, won.Ready));
        var after = (await (await ani.PostAsJsonAsync("/api/prize", new PrizeChoiceBody(ready.PairId, old.FirstDeckId.ToString()))).Content.ReadFromJsonAsync<PrizeState>())!;
        Assert.NotEqual(ready.PairId, after.PairId); // one choice a pair: now the new pair waits
        Assert.Null(after.Chosen);

        var hers = await DecksAsync(ani);
        Assert.Contains(old.SecondDeckId.ToString(), hers);
        Assert.DoesNotContain(hers, d => d == old.FirstDeckId.ToString() || others.Contains(Guid.Parse(d)));
        Assert.DoesNotContain(await DecksAsync(guest), d => d == old.SecondDeckId.ToString());
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync($"/api/decks/{old.SecondDeckId}")).StatusCode);

        async Task PlayAsync(params int[] days)
        {
            db.GameFinishes.AddRange(days.Select(d => new GameFinish { AccountId = me, Game = "alias", Xp = 1, At = MingleDay.Start(monday.AddDays(d)) }));
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task The_admin_plans_a_pair_and_takes_back_one_that_has_not_started()
    {
        await using var withPassword = app.WithWebHostBuilder(b => b.UseSetting("Admin:Password", "correct horse battery"));
        using var admin = withPassword.CreateClient();
        admin.DefaultRequestHeaders.Add(Mingle.API.Admin.AdminController.KeyHeader, "correct horse battery");
        var decks = DeckJson.ParseMany(await admin.GetStringAsync("/api/decks")).Select(d => d.Id).Order().TakeLast(2).ToList();
        var monday = PrizeRules.Monday(MingleDay.Of(DateTimeOffset.UtcNow)).AddDays(70);

        Assert.Equal(HttpStatusCode.BadRequest, await AddAsync(monday.AddDays(1), decks[0], decks[1])); // a Tuesday
        Assert.Equal(HttpStatusCode.BadRequest, await AddAsync(monday.AddDays(-77), decks[0], decks[1])); // last week
        Assert.Equal(HttpStatusCode.BadRequest, await AddAsync(monday, decks[0], decks[0]));
        Assert.Equal(HttpStatusCode.NoContent, await AddAsync(monday, decks[0], decks[1]));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.DeleteAsync($"/api/admin/decks/{decks[0]}")).StatusCode); // a prize stays
        Assert.DoesNotContain(decks[0], await DecksAsync(admin));

        var pairs = (await admin.GetFromJsonAsync<List<AdminPrize>>("/api/admin/prizes"))!;
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/admin/prizes/{pairs.Single(p => p.StartsOn == monday).Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.DeleteAsync($"/api/admin/prizes/{pairs[^1].Id}")).StatusCode); // started
        Assert.Contains(decks[0], await DecksAsync(admin)); // open to everyone again

        async Task<HttpStatusCode> AddAsync(DateOnly week, string first, string second) =>
            (await admin.PostAsJsonAsync("/api/admin/prizes", new AdminPrize(null, week, first, second))).StatusCode;
    }

    private HttpClient Phone() => app.CreateClient(new() { BaseAddress = new("https://localhost") });

    private static async Task<List<string>> DecksAsync(HttpClient phone) => [.. DeckJson.ParseMany(await phone.GetStringAsync("/api/decks")).Select(d => d.Id)];
}
