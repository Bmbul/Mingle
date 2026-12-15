using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.DAL.Entities;

namespace Mingle.API.Tests;

/// <summary>Leaderboards through the API, on a real database (needs Docker).</summary>
public sealed class LeadersTests(GoogleSignInTests.App app) : IClassFixture<GoogleSignInTests.App>
{
    private async Task<(HttpClient Phone, Guid Id)> PlayerAsync(string name)
    {
        var phone = app.CreateClient(new() { BaseAddress = new("https://localhost") });
        (await phone.PostAsJsonAsync("/api/account/register", new RegisterRequest($"{name}@test.dev", name, "long enough"))).EnsureSuccessStatusCode();
        return (phone, Guid.Parse((await phone.GetFromJsonAsync<AccountInfo>("/api/account/me"))!.Id));
    }

    [Fact]
    public async Task Boards_give_each_their_own_place_by_xp_of_all_time_and_games_this_week_of_everyone_or_of_friends()
    {
        var (me, mine) = await PlayerAsync("LdMe");
        var (ada, adaId) = await PlayerAsync("LdAda");
        var (bea, beaId) = await PlayerAsync("LdBea");
        var (_, strangerId) = await PlayerAsync("LdCara");
        foreach (var (friend, name) in new[] { (ada, "LdAda"), (bea, "LdBea") })
        {
            await me.PostAsJsonAsync("/api/friends/requests", new FriendRequestBody(name, null));
            await friend.PostAsJsonAsync("/api/friends/requests", new FriendRequestBody("LdMe", null));
        }

        // Ada played only long ago; Bea twice now; the stranger has the most XP of all.
        var now = DateTimeOffset.UtcNow;
        GameFinish Finish(Guid who, int xp, DateTimeOffset at) => new() { AccountId = who, Game = "spy", Online = false, Xp = xp, At = at };
        using (var scope = app.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<IXpStore>().AddAsync([
                Finish(mine, 100, now), Finish(adaId, 300, now.AddDays(-10)), Finish(beaId, 50, now), Finish(beaId, 50, now.AddMinutes(-1)),
                Finish(strangerId, 100000, now)]);

        async Task<List<LeaderRow>> Board(bool week, bool friends) => (await me.GetFromJsonAsync<List<LeaderRow>>($"/api/leaders?week={week}&mine={friends}"))!;

        var xp = await Board(week: false, friends: true);
        // Bea and I have the same XP: she played more games, so she is ahead and nobody shares a place.
        Assert.Equal([("LdAda", 300, 1), ("LdBea", 100, 2), ("LdMe", 100, 3)], xp.Select(r => (r.Name, r.Value, r.Rank)));
        Assert.True(Assert.Single(xp, r => r.Me).Name == "LdMe");

        // Only games from Monday on count, and nobody without one is listed.
        Assert.Equal([("LdBea", 2, 1), ("LdMe", 1, 2)], (await Board(week: true, friends: true)).Select(r => (r.Name, r.Value, r.Rank)));

        var everyone = await Board(week: false, friends: false);
        Assert.Contains(everyone, r => r.Name == "LdCara" && r.Value == 100000 && !r.Me);
        Assert.Contains(everyone, r => r.Me && r.Value == 100);

        // The profile gets this week's three, my friends, XP and badges in one call.
        var overview = (await me.GetFromJsonAsync<ProfileOverview>("/api/account/overview"))!;
        Assert.InRange(overview.Leaders!.Count, 1, 4); // three, and me after them when lower
        Assert.Equal(1, Assert.Single(overview.Leaders, r => r.Me).Value);
        Assert.Equal(["LdAda", "LdBea"], overview.Friends.Friends.Select(f => f.Username).Order());
        Assert.Equal(100, overview.Xp);
        Assert.NotEmpty(overview.Progress.Badges);

        var guest = app.CreateClient(new() { BaseAddress = new("https://localhost") });
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync("/api/leaders")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync("/api/account/overview")).StatusCode);
    }
}
