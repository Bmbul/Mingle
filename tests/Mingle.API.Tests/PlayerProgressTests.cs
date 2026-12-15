using Mingle.DAL;

namespace Mingle.API.Tests;

public class PlayerProgressTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);

    /// <summary>A day a character, from Monday: "x" something was done, "." nothing; the last one is today.</summary>
    [Theory]
    [InlineData(".", 0, 0, false)]
    [InlineData("x", 1, 1, true)]
    [InlineData("xxx", 3, 3, true)]
    [InlineData("xx.", 2, 2, false)]        // today is not over yet
    [InlineData("xx..", 2, 2, false)]       // yesterday can be forgiven
    [InlineData("xx...", 0, 2, false)]      // two days missed
    [InlineData("xx.x", 3, 3, true)]        // forgiven, but a missed day does not count
    [InlineData("xx.x.x", 1, 3, true)]      // the second one in the same week is not
    [InlineData("xx.x..", 0, 3, false)]
    [InlineData("xx.xxxxxx.x", 9, 9, true)] // a week later it is again
    [InlineData("xx.xxxxx.x", 1, 7, true)]
    [InlineData("xxxx..xx", 2, 4, true)]
    public void A_streak_forgives_one_missed_day_a_week(string days, int current, int best, bool today)
    {
        var done = days.Select((c, i) => (c, Day: Monday.AddDays(i))).Where(d => d.c == 'x').Select(d => d.Day);
        Assert.Equal(new(current, best, today), PlayerProgress.Streak(done, Monday.AddDays(days.Length - 1)));
    }

    [Fact]
    public void Badges_have_steps_and_say_what_the_next_one_needs()
    {
        var badges = PlayerProgress.Badges(new(Games: 60, DifferentGames: 4, NightGames: 1, People: 10, Closest: 4, SharedDecks: 0, Likes: 0, Cards: 0), bestStreak: 100)
            .ToDictionary(b => b.Id);
        Assert.Equal(new("veteran", 2, 60, 200, 50, 3), badges["veteran"]);
        Assert.Equal(new("explorer", 0, 4, 5, 0, 3), badges["explorer"]);
        Assert.Equal(new("streak", 3, 100, 30, 30, 3), badges["streak"]);
        Assert.Equal((2, 1, 0, 0), (badges["company"].Level, badges["owl"].Level, badges["maker"].Level, badges["pair"].Level));
    }

    [Fact]
    public void A_day_starts_at_midnight_in_Armenia()
    {
        Assert.Equal(new DateOnly(2026, 12, 13), MingleDay.Of(new(2026, 12, 13, 19, 59, 0, TimeSpan.Zero)));
        Assert.Equal(new DateOnly(2026, 12, 14), MingleDay.Of(new(2026, 12, 13, 20, 0, 0, TimeSpan.Zero)));
        Assert.Equal(new(2026, 12, 13, 20, 0, 0, TimeSpan.Zero), MingleDay.Start(new(2026, 12, 14)));
    }
}
