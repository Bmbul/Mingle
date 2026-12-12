using Mingle.Engine;

namespace Mingle.Engine.Tests;

public class SpyTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 12, 20, 0, 0, TimeSpan.Zero);

    private static readonly SpySettings Defaults = new();

    private static SpyGame Started(int players = 4, int seed = 1)
    {
        var game = new SpyGame(People(players), Defaults, seed);
        game.Begin(T0);
        return game;
    }

    private static IEnumerable<Player> People(int count) => Enumerable.Range(0, count).Select(i => new Player($"p{i}", $"P{i}", Lang.Hy));

    private static SpyView View(SpyGame game, string id = "p0") => game.ForPlayer(id, Lang.Hy, T0);

    private static string Spy(SpyGame game) => People(12).Select(p => p.Id).First(game.IsSpy);

    private static void AskAll(SpyGame game)
    {
        while (game.Stage == SpyStage.Asking) game.Asked(View(game).AskerId!, T0);
    }

    private static List<string> Innocents(SpyGame game) => [.. View(game).Order.Where(id => !game.IsSpy(id))];

    private static void EveryoneVotes(SpyGame game, string target, string fallback)
    {
        foreach (var id in View(game).Order) game.Vote(id, id == target ? fallback : target, T0);
    }

    [Fact]
    public void Only_the_spy_does_not_know_the_place_and_everyone_gets_the_same_list()
    {
        for (var seed = 0; seed < 30; seed++)
        {
            var game = Started(5, seed: seed);
            var views = People(5).Select(p => View(game, p.Id)).ToList();
            var spy = Assert.Single(views, v => v.IsSpy);
            Assert.Null(spy.Place);
            Assert.All(views, v => Assert.Equal(v.IsSpy, !v.Spies.IsEmpty));
            var place = Assert.Single(views.Where(v => !v.IsSpy).Select(v => v.Place).Distinct());
            Assert.Contains(place, spy.Places);
            Assert.Equal(Defaults.Places, spy.Places.Distinct().Count());
            Assert.All(views, v => Assert.True(spy.Places.SequenceEqual(v.Places)));
            Assert.Null(View(game, "stranger").Place);
        }
    }

    [Fact]
    public void It_starts_when_everyone_is_ready()
    {
        var game = new SpyGame(People(3), Defaults, 1);
        game.Ready("p0", T0);
        game.Ready("p0", T0);
        game.Ready("p1", T0);
        Assert.Equal(SpyStage.Roles, game.Stage);
        game.Ready("p2", T0);
        Assert.Equal(SpyStage.Asking, game.Stage);
        Assert.Throws<SpyRuleException>(() => new SpyGame(People(2), Defaults, 1));
    }

    [Fact]
    public void Everyone_asks_once_a_round_in_an_order_that_changes()
    {
        var orders = new HashSet<string>();
        var game = Started(9);
        for (var round = 1; round <= 4; round++)
        {
            Assert.Equal(round, game.Round);
            var order = View(game).Order;
            Assert.Equal(9, order.Distinct().Count());
            orders.Add(string.Join(',', order));
            foreach (var id in order)
            {
                Assert.Equal(id, View(game).AskerId);
                Assert.Throws<SpyRuleException>(() => game.Asked(order.First(o => o != id), T0));
                game.Asked(id, T0);
            }
            Assert.Equal(SpyStage.Voting, game.Stage);
            game.Accuse(null, T0);
            game.Next(T0);
        }
        Assert.True(orders.Count > 1);
    }

    [Fact]
    public void A_wrong_pick_is_cleared_and_stays_in_the_game()
    {
        var game = Started();
        AskAll(game);
        var innocent = Innocents(game)[0];
        Assert.Throws<SpyRuleException>(() => game.Vote(innocent, innocent, T0));
        EveryoneVotes(game, innocent, Spy(game));
        var view = View(game, Spy(game));
        Assert.Equal((SpyStage.Result, innocent), (view.Stage, view.Accused));
        Assert.Null(view.Place);
        Assert.Empty(View(game, innocent).Spies);

        game.Next(T0);
        Assert.Contains(innocent, View(game).Order);
        AskAll(game);
        Assert.Throws<SpyRuleException>(() => game.Vote(Spy(game), innocent, T0));
    }

    [Fact]
    public void A_tie_picks_nobody()
    {
        var game = Started();
        AskAll(game);
        var i = Innocents(game);
        game.Vote(i[0], Spy(game), T0);
        game.Vote(i[1], Spy(game), T0);
        game.Vote(i[2], i[0], T0);
        Assert.Empty(View(game).Votes); // secret until the vote is closed
        game.Vote(Spy(game), i[0], T0);
        Assert.Equal(SpyStage.Result, game.Stage);
        Assert.Null(View(game).Accused);
        Assert.Empty(View(game).Cleared);
        Assert.Equal(4, View(game).Votes.Length);
    }

    [Fact]
    public void Surviving_the_last_vote_wins()
    {
        var game = Started();
        for (var i = 0; i < 2; i++)
        {
            AskAll(game);
            game.Accuse(null, T0);
            game.Next(T0);
        }
        AskAll(game);
        game.Accuse(Innocents(game)[0], T0);
        var view = View(game);
        Assert.Equal((SpyStage.Ended, SpyOutcome.Survived, Spy(game)), (view.Stage, view.Outcome!.Value, view.Spies.Single()));
        Assert.NotNull(View(game, Spy(game)).Place);
    }

    [Theory]
    [InlineData(true, SpyOutcome.Named)]
    [InlineData(false, SpyOutcome.Found)]
    public void A_caught_spy_gets_one_last_guess(bool right, SpyOutcome outcome)
    {
        var game = Started();
        AskAll(game);
        EveryoneVotes(game, Spy(game), Innocents(game)[0]);
        Assert.Equal((SpyStage.LastGuess, Spy(game)), (game.Stage, View(game).Accused));
        var place = View(game, Innocents(game)[0]).Place!;
        Assert.Throws<SpyRuleException>(() => game.Guess(Innocents(game)[0], place.Id, T0));
        game.Guess(Spy(game), right ? place.Id : View(game).Places.First(p => p != place).Id, T0);
        Assert.Equal((SpyStage.Ended, outcome), (game.Stage, View(game).Outcome!.Value));
    }

    [Theory]
    [InlineData(true, SpyOutcome.Named)]
    [InlineData(false, SpyOutcome.Found)]
    public void The_spy_can_name_the_place_at_any_moment(bool right, SpyOutcome outcome)
    {
        var game = Started();
        var place = View(game, Innocents(game)[0]).Place!;
        Assert.Throws<SpyRuleException>(() => game.Guess(Spy(game), "nowhere", T0));
        game.Guess(Spy(game), right ? place.Id : View(game).Places.First(p => p != place).Id, T0);
        Assert.Equal((SpyStage.Ended, outcome), (game.Stage, View(game).Outcome!.Value));
    }

    [Fact]
    public void A_big_group_has_two_spies_who_know_each_other_and_both_must_be_found()
    {
        Assert.Equal((1, 3, 2, 5), (Defaults.SpiesFor(7), Defaults.RoundsFor(7), Defaults.SpiesFor(8), Defaults.RoundsFor(8)));
        var game = Started(8);
        var spies = People(8).Select(p => p.Id).Where(game.IsSpy).ToArray();
        Assert.Equal(2, spies.Length);
        Assert.Equal(spies.Order(), View(game, spies[0]).Spies.Order());
        Assert.Empty(View(game, Innocents(game)[0]).Spies);

        AskAll(game);
        game.Accuse(spies[0], T0);
        Assert.Throws<SpyRuleException>(() => game.Guess(spies[1], View(game).Places[0].Id, T0)); // the caught one's turn
        game.TimeUp(T0.AddSeconds(Defaults.LastGuessSeconds + 10));
        var view = View(game, Innocents(game)[0]);
        Assert.Equal((SpyStage.Result, spies[0]), (view.Stage, view.JustFound));
        Assert.Equal(spies[0], Assert.Single(view.Found));
        Assert.Empty(view.Spies);

        game.Next(T0);
        Assert.DoesNotContain(spies[0], View(game).Order);
        AskAll(game);
        Assert.Throws<SpyRuleException>(() => game.Vote(spies[0], Innocents(game)[0], T0));
        EveryoneVotes(game, spies[1], Innocents(game)[0]); // seven votes are all of them now
        Assert.Equal(SpyStage.LastGuess, game.Stage);
        game.TimeUp(T0.AddSeconds(Defaults.LastGuessSeconds + 10));
        Assert.Equal(SpyOutcome.Found, View(game).Outcome);
    }

    [Fact]
    public void A_spy_cannot_burn_a_round_for_the_other_with_a_wrong_guess()
    {
        var game = Started(8);
        var place = View(game, Innocents(game)[0]).Place!;
        game.Guess(Spy(game), View(game).Places.First(p => p != place).Id, T0);
        Assert.Equal((SpyStage.Result, Spy(game)), (game.Stage, View(game).JustFound));
        game.Next(T0);
        Assert.Equal((SpyStage.Asking, 1), (game.Stage, game.Round));
        Assert.Null(View(game).Guessed);
    }

    [Fact]
    public void After_the_first_round_every_round_has_its_own_twist()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var game = Started(8, seed);
            var seen = new List<SpyTwist>();
            for (var round = 1; round <= 5; round++)
            {
                var view = View(game);
                if (round == 1) Assert.Null(view.Twist);
                else seen.Add(view.Twist!.Value);
                Assert.Equal(view.Twist == SpyTwist.SameTarget, view.TargetId is not null);
                AskAll(game);
                game.Accuse(null, T0);
                if (round < 5) game.Next(T0);
            }
            Assert.Equal(4, seen.Distinct().Count());
        }
    }

    [Fact]
    public void Only_the_allowed_twists_come_and_none_when_the_players_do_not_want_them()
    {
        SpyTwist? Second(SpySettings settings)
        {
            var game = new SpyGame(People(4), settings, 3);
            game.Begin(T0);
            AskAll(game);
            game.Accuse(null, T0);
            game.Next(T0);
            return View(game).Twist;
        }
        var onlyYesNo = new SpyTwists(false, true, false, false, false, false);
        Assert.Equal(SpyTwist.YesNo, Second(new SpySettings(Twists: onlyYesNo)));
        Assert.Null(Second(new SpySettings(Twists: onlyYesNo with { YesNo = false })));
        Assert.Null(Second(new SpySettings(WithTwists: false)));
        Assert.Null(Second(new SpySettings(TwistFrom: 3)));
    }

    [Fact]
    public void Naming_the_place_during_the_vote_leaves_no_half_made_vote_behind()
    {
        var game = Started();
        AskAll(game);
        game.Vote(Innocents(game)[0], Spy(game), T0);
        game.Guess(Spy(game), View(game, Innocents(game)[0]).Place!.Id, T0);
        Assert.Empty(View(game).Votes);
    }

    [Fact]
    public void The_clock_moves_every_step_on_so_a_player_who_left_does_not_stop_the_game()
    {
        var game = Started();
        var now = T0;
        game.TimeUp(now.AddSeconds(Defaults.QuestionSeconds - 1));
        Assert.Equal(View(game).Order[0], View(game).AskerId);
        for (var i = 0; i < 4; i++) game.TimeUp(now = now.AddSeconds(Defaults.QuestionSeconds));
        Assert.Equal(SpyStage.Voting, game.Stage);
        game.Vote(Innocents(game)[0], Spy(game), now);
        game.TimeUp(now = now.AddSeconds(Defaults.VoteSeconds)); // the one vote decides
        Assert.Equal(SpyStage.LastGuess, game.Stage);
        game.TimeUp(now.AddSeconds(Defaults.LastGuessSeconds + 10));
        Assert.Equal(SpyOutcome.Found, View(game).Outcome);
    }

    [Fact]
    public void A_place_played_before_comes_back_only_when_all_have_been()
    {
        var seen = SpyPlaces.All.Skip(1).ToDictionary(p => p.Id, _ => new CardSeen(1, T0));
        var game = new SpyGame(People(3), Defaults, 5, new CardFreshness(seen));
        Assert.Equal([SpyPlaces.All[0].Id], game.PlayedCardIds);
    }

    [Fact]
    public void Every_place_is_named_once_in_every_language()
    {
        Assert.True(SpyPlaces.All.Length >= 60);
        Assert.All(SpyPlaces.All, p => Assert.InRange(p.Id.Length, 5, 64)); // the history's column
        foreach (var lang in new[] { Lang.Hy, Lang.En, Lang.Ru })
            Assert.Equal(SpyPlaces.All.Length, SpyPlaces.All.Select(p => p.NameFor(lang)).Where(n => n.Length > 0).Distinct().Count());
        Assert.All(SpyPlaces.All, p => Assert.DoesNotMatch("[A-Za-zА-Яа-я]", p.Hy));
        Assert.All(SpyPlaces.All, p => Assert.DoesNotMatch("[A-Za-z]", p.Ru));
    }
}
