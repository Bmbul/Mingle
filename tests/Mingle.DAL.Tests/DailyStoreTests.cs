using Microsoft.EntityFrameworkCore;
using Mingle.DAL.Entities;

namespace Mingle.DAL.Tests;

[Collection(PostgresCollection.Name)]
public class DailyStoreTests(PostgresFixture postgres)
{
    private static readonly DateOnly Day = new(2026, 12, 14);
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 8, 0, 0, TimeSpan.Zero);

    private static async Task<Guid> AccountAsync(MingleDbContext db, string name)
    {
        var account = new Account { UserName = name, NormalizedUserName = name.ToUpperInvariant(), Email = $"{name}@example.com", DisplayName = name + "!" };
        db.Users.Add(account);
        await db.SaveChangesAsync();
        return account.Id;
    }

    private static async Task BefriendAsync(MingleDbContext db, Guid one, Guid other) =>
        Assert.Equal(FriendRequestResult.BecameFriends, await new FriendStore(db).BefriendAsync(one, other));

    [Fact]
    public async Task The_first_questions_are_complete_in_every_language_and_come_up_in_order_then_again()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new DailyStore(db);
        var every = await store.AllAsync();
        var all = every.Where(q => q.Question.Approved).ToList();
        Assert.Equal((30, 41), (all.Count, every.Count));
        Assert.All(every, q =>
        {
            Assert.All(new[] { q.Question.Text.Hy, q.Question.Text.Ru, q.Question.Text.En }, Assert.NotNull);
            Assert.InRange(q.Question.OptionsHy.Length, 2, 4);
            Assert.Equal((q.Question.OptionsHy.Length, q.Question.OptionsHy.Length), (q.Question.OptionsRu.Length, q.Question.OptionsEn.Length));
        });

        // The New Year ones have their days already, and come up on no other.
        var newYear = new List<Guid>();
        for (var day = new DateOnly(2026, 12, 21); day.Year == 2026; day = day.AddDays(1)) newYear.Add((await store.QuestionAsync(day, choose: false))!.Id);
        Assert.Equal(every.Where(q => !q.Question.Approved).Select(q => q.Question.Id), newYear);

        var start = new DateOnly(2027, 1, 1);
        Assert.Null(await store.QuestionAsync(start, choose: false)); // nobody asked for it yet
        var asked = new List<Guid>();
        for (var i = 0; i < 31; i++) asked.Add((await store.QuestionAsync(start.AddDays(i), choose: true))!.Id);
        Assert.Equal(all.Select(q => q.Question.Id), asked.Take(30));
        Assert.Equal(asked[0], asked[30]); // all used: the longest unused one again
        Assert.Equal(asked[0], (await store.QuestionAsync(start, choose: true))!.Id); // a day keeps its question
    }

    [Fact]
    public async Task Only_approved_questions_come_up_and_an_asked_one_stays()
    {
        await using var db = await postgres.NewDatabaseAsync();
        await db.DailyDays.ExecuteDeleteAsync();
        await db.DailyQuestions.ExecuteDeleteAsync();
        var store = new DailyStore(db);
        DailyQuestion Question() => new() { Text = new() { Hy = "Հ", Ru = "Р", En = "E" }, OptionsHy = ["ա", "բ"], OptionsRu = ["а", "б"], OptionsEn = ["a", "b"] };
        var question = Question();
        await store.AddAsync([question]);
        Assert.Null(await store.QuestionAsync(Day, choose: true));

        db.ChangeTracker.Clear();
        var changed = Question();
        (changed.Id, changed.Approved, changed.Text.En) = (question.Id, true, "Better");
        Assert.True(await store.SaveAsync(changed));
        Assert.Equal("Better", (await store.QuestionAsync(Day, choose: true))!.Text.En);

        Assert.False(await store.DeleteAsync(question.Id));
        changed.OptionsHy = changed.OptionsRu = changed.OptionsEn = ["a", "b", "c"];
        Assert.False(await store.SaveAsync(changed)); // answers were given to two options
        var other = Question();
        await store.AddAsync([other]);
        Assert.True(await store.DeleteAsync(other.Id));
    }

    [Fact]
    public async Task Answers_show_only_after_your_own_and_only_friends_by_name()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new DailyStore(db);
        var (ani, arman, stranger) = (await AccountAsync(db, "Ani"), await AccountAsync(db, "Arman"), await AccountAsync(db, "Vahe"));
        await BefriendAsync(db, ani, arman);
        await store.QuestionAsync(Day, choose: true);
        Assert.True(await store.AnswerAsync(Day, arman, 1, 18, 0, Now));
        Assert.True(await store.AnswerAsync(Day, stranger, 1, 22, 0, Now));
        Assert.Empty(await store.ResultsAsync([Day], ani));

        Assert.True(await store.AnswerAsync(Day, ani, 0, 20, 0, Now));
        Assert.False(await store.AnswerAsync(Day, ani, 2, 20, 0, Now)); // the first answer stays

        // Another day she answered, and one she did not: each day has its own numbers, the second stays hidden.
        await store.QuestionAsync(Day.AddDays(1), choose: true);
        await store.AnswerAsync(Day.AddDays(1), ani, 1, 0, 0, Now);
        await store.QuestionAsync(Day.AddDays(2), choose: true);
        await store.AnswerAsync(Day.AddDays(2), arman, 1, 0, 0, Now);
        var days = await store.ResultsAsync([Day, Day.AddDays(1), Day.AddDays(2)], ani);
        Assert.Equal([Day, Day.AddDays(1)], days.Keys.Order());
        Assert.Equal((1, 1), (days[Day.AddDays(1)].Mine, days[Day.AddDays(1)].Counts.Values.Sum()));
        Assert.Empty(days[Day.AddDays(1)].Friends);
        Assert.Equal([Day, Day.AddDays(1)], (await store.QuestionsAsync([Day, Day.AddDays(1), Day.AddDays(3)])).Keys.Order());

        var hers = days[Day];
        Assert.Equal((0, 1, 2), (hers.Mine, hers.Counts[0], hers.Counts[1]));
        Assert.Equal(new(arman, "Arman", "Arman!", 1), Assert.Single(hers.Friends));
        Assert.Empty((await store.ResultsAsync([Day], stranger))[Day].Friends);

        Assert.Equal(new XpRow(20, 0, 0), (await new XpStore(db).GetAsync([ani], Now))[ani]); // XP without a finished game
    }

    [Fact]
    public async Task Progress_counts_days_games_people_and_decks()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var (ani, arman, vahe) = (await AccountAsync(db, "Ani"), await AccountAsync(db, "Arman"), await AccountAsync(db, "Vahe"));
        var late = new DateTimeOffset(2026, 12, 13, 21, 30, 0, TimeSpan.Zero); // 01:30 on the 14th in Armenia
        GameFinish Finish(Guid who, string game, bool online, DateTimeOffset at) => new() { AccountId = who, Game = game, Online = online, Xp = 50, At = at };
        await new XpStore(db).AddAsync([
            Finish(ani, "spy", true, late), Finish(arman, "spy", true, late),
            Finish(ani, "mafia", true, Now), Finish(arman, "mafia", true, Now), Finish(vahe, "mafia", true, Now),
            Finish(ani, "alias", false, Now.AddDays(-3)), Finish(vahe, "alias", false, Now.AddDays(-3))]);
        var daily = new DailyStore(db);
        await daily.QuestionAsync(Day.AddDays(1), choose: true);
        await daily.AnswerAsync(Day.AddDays(1), ani, 0, 20, 0, Now);
        await new CardPlayStore(db).RecordAsync([ani], ["c1", "c2"], Now);

        var store = new ProgressStore(db);
        Assert.Equal([Day.AddDays(-3), Day, Day.AddDays(1)], (await store.DaysAsync(ani)).Order());
        Assert.Equal(new(Games: 3, DifferentGames: 3, NightGames: 1, People: 2, Closest: 2, SharedDecks: 0, Likes: 0, Cards: 2), await store.CountsAsync(ani));
        Assert.Equal(new(0, 0, 0, 0, 0, 0, 0, 0), await store.CountsAsync(await AccountAsync(db, "New")));
        Assert.Equal((2, 1), (await store.TogetherAsync(ani, arman), await store.TogetherAsync(ani, vahe))); // one-phone games do not count
    }

    [Fact]
    public async Task Who_played_with_me_comes_the_most_recent_first()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var (ani, arman, vahe, lilit) = (await AccountAsync(db, "Ani"), await AccountAsync(db, "Arman"), await AccountAsync(db, "Vahe"), await AccountAsync(db, "Lilit"));
        GameFinish Finish(Guid who, bool online, DateTimeOffset at) => new() { AccountId = who, Game = "spy", Online = online, Xp = 50, At = at };
        await new XpStore(db).AddAsync([
            Finish(ani, true, Now.AddDays(-5)), Finish(vahe, true, Now.AddDays(-5)), Finish(arman, true, Now.AddDays(-5)),
            Finish(ani, true, Now), Finish(arman, true, Now),
            Finish(ani, false, Now.AddDays(1)), Finish(lilit, false, Now.AddDays(1))]); // one phone: not together
        Assert.Equal([arman, vahe], await new ProgressStore(db).PlayedWithAsync(ani));
    }
}
