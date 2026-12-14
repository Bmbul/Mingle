using Microsoft.EntityFrameworkCore;
using Mingle.DAL.Entities;

namespace Mingle.DAL.Tests;

[Collection(PostgresCollection.Name)]
public class FriendStoreTests(PostgresFixture postgres)
{
    private static async Task<Guid> AccountAsync(MingleDbContext db, string name)
    {
        var account = new Account { UserName = name, NormalizedUserName = name.ToUpperInvariant(), Email = $"{name}@example.com" };
        db.Users.Add(account);
        await db.SaveChangesAsync();
        return account.Id;
    }

    [Fact]
    public async Task A_request_becomes_a_friendship_once_accepted()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new FriendStore(db);
        var (ani, arman, lilit) = (await AccountAsync(db, "Ani"), await AccountAsync(db, "Arman"), await AccountAsync(db, "Lilit"));

        Assert.Equal(FriendRequestResult.Sent, await store.RequestAsync(ani, "arman")); // any letter case
        Assert.Equal(FriendRequestResult.Already, await store.RequestAsync(ani, arman));
        Assert.Equal(FriendRequestResult.NotFound, await store.RequestAsync(ani, "nobody"));
        Assert.Equal(FriendRequestResult.Self, await store.RequestAsync(ani, ani));
        Assert.Equal("Ani", Assert.Single((await store.ListAsync(arman)).Incoming).Username);
        Assert.False(await store.AreFriendsAsync(ani, arman));

        Assert.True(await store.AcceptAsync(arman, ani));
        Assert.True(await store.AreFriendsAsync(arman, ani));
        var lists = await store.ListAsync(ani);
        Assert.Equal("Arman", Assert.Single(lists.Friends).Username);

        // Asking someone who already asked me makes us friends at once.
        await store.RequestAsync(lilit, ani);
        Assert.Equal(FriendRequestResult.BecameFriends, await store.RequestAsync(ani, lilit));

        await store.RemoveAsync(ani, arman);
        Assert.False(await store.AreFriendsAsync(ani, arman));
    }

    [Fact]
    public async Task Two_people_asking_each_other_at_the_same_moment_become_friends()
    {
        await using var db = await postgres.NewDatabaseAsync();
        await using var other = new MingleDbContext(new DbContextOptionsBuilder<MingleDbContext>().UseNpgsql(db.Database.GetConnectionString()).UseSnakeCaseNamingConvention().Options);
        for (var i = 0; i < 10; i++)
        {
            var (ani, arman) = (await AccountAsync(db, $"Ani{i}"), await AccountAsync(db, $"Arman{i}"));
            var results = await Task.WhenAll(new FriendStore(db).RequestAsync(ani, arman), new FriendStore(other).RequestAsync(arman, ani));
            Assert.Equal([FriendRequestResult.Sent, FriendRequestResult.BecameFriends], results.Order());
            var lists = await new FriendStore(db).ListAsync(ani);
            Assert.Equal((1, 0, 0), (lists.Friends.Count, lists.Incoming.Count, lists.Outgoing.Count));
        }
    }

    [Fact]
    public async Task A_friend_link_makes_friends_at_once()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new FriendStore(db);
        var (ani, arman, lilit) = (await AccountAsync(db, "Ani"), await AccountAsync(db, "Arman"), await AccountAsync(db, "Lilit"));

        Assert.Equal(FriendRequestResult.BecameFriends, await store.BefriendAsync(arman, ani)); // Arman opened Ani's link
        Assert.True(await store.AreFriendsAsync(ani, arman));
        Assert.Equal(FriendRequestResult.Already, await store.BefriendAsync(arman, ani));
        Assert.Equal(FriendRequestResult.Self, await store.BefriendAsync(ani, ani));
        Assert.Equal(FriendRequestResult.NotFound, await store.BefriendAsync(ani, Guid.NewGuid()));

        await store.RequestAsync(ani, lilit); // a request still waiting: the link answers it
        Assert.Equal(FriendRequestResult.BecameFriends, await store.BefriendAsync(lilit, ani));
        Assert.True(await store.AreFriendsAsync(ani, lilit));
        Assert.Equal("Ani", (await store.AccountAsync(ani))!.Name);
    }

    [Fact]
    public async Task Only_friends_get_invites_and_they_fade_after_a_while()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new FriendStore(db);
        var (ani, arman, stranger) = (await AccountAsync(db, "Ani"), await AccountAsync(db, "Arman"), await AccountAsync(db, "Stranger"));
        await store.RequestAsync(ani, arman);
        await store.AcceptAsync(arman, ani);
        var now = DateTimeOffset.UtcNow;

        Assert.Equal(1, await store.InviteAsync(ani, "ABCD", [arman, stranger], now));
        Assert.Equal(1, await store.InviteAsync(ani, "ABCD", [arman], now.AddMinutes(1))); // again: still one invite
        var invite = Assert.Single(await store.InvitesAsync(arman, now.AddMinutes(2)));
        Assert.Equal(("Ani", "ABCD"), (invite.From, invite.RoomCode));
        Assert.Equal(1, await store.InviteAsync(ani, "WXYZ", [arman], now.AddMinutes(2))); // a new room replaces the old invite
        invite = Assert.Single(await store.InvitesAsync(arman, now.AddMinutes(3)));
        Assert.Equal("WXYZ", invite.RoomCode);
        Assert.Empty(await store.InvitesAsync(stranger, now));
        Assert.Empty(await store.InvitesAsync(arman, now + FriendStore.InviteLife + TimeSpan.FromMinutes(5)));

        await store.DismissAsync(arman, invite.Id);
        Assert.Empty(await store.InvitesAsync(arman, now.AddMinutes(2)));
    }
}
