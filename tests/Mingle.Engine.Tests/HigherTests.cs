using System.Collections.Immutable;

namespace Mingle.Engine.Tests;

public class HigherTests
{
    private static readonly Player[] Three = [.. Enumerable.Range(1, 3).Select(i => new Player($"p{i}", $"P{i}", Lang.En))];

    private static readonly Card[] Traits = [.. Enumerable.Range(1, 4).Select(i => new Card($"t{i}", "trait", 1, [],
        ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText($"Trait {i}"))))];

    /// <summary>A game where p1, p2 and p3 rated themselves 7, 4 and 1 on both traits.</summary>
    private static HigherGame Rated(bool difference = false, Player[]? players = null)
    {
        players ??= Three;
        var game = new HigherGame(players, Traits, new HigherSettings(2, difference), seed: 1);
        int[] scores = [7, 4, 1];
        for (var i = 0; i < players.Length; i++) game.Rate(players[i].Id, [scores[i], scores[i]]);
        return game;
    }

    private static int ScoreOf(Player p) => p.Id switch { "p1" => 7, "p2" => 4, _ => 1 };

    /// <summary>The player who is on neither card this round.</summary>
    private static Player Outsider(HigherGame game) => Three.Single(p => p.Id != game.First.Id && p.Id != game.Second.Id);

    [Fact]
    public void Everyone_rates_first_and_the_cards_start_face_down()
    {
        var game = new HigherGame(Three, Traits, new HigherSettings(2), seed: 1);
        game.Rate("p1", [5, 5]);
        Assert.Equal(HigherStage.Rating, game.Stage);
        game.Rate("p2", [5, 5]);
        game.Rate("p3", [5, 5]);
        Assert.Equal(HigherStage.Guessing, game.Stage);
        Assert.Equal(4, game.Rounds); // 2 traits × (3 players − 1)

        var outsider = Outsider(game).Id;
        var view = game.ForPlayer(outsider, Lang.En);
        Assert.Null(view.FirstScore);
        Assert.Null(view.SecondScore);
        Assert.False(view.Halved);
        Assert.Equal(5, game.ForPlayer(game.Second.Id, Lang.En).SecondScore); // you see your own card
    }

    [Fact]
    public void A_right_who_is_higher_earns_two_and_the_players_on_the_cards_earn_half()
    {
        var game = Rated();
        var right = ScoreOf(game.Second) > ScoreOf(game.First) ? HigherGuess.Second : HigherGuess.First;
        foreach (var p in Three) game.Guess(p.Id, right);

        Assert.Equal(HigherStage.Revealed, game.Stage);
        Assert.Equal(HigherGame.WhoPoints, game.Scores.Single(s => s.PlayerId == Outsider(game).Id).Points);
        Assert.Equal(1, game.Scores.Single(s => s.PlayerId == game.First.Id).Points);
        Assert.Equal(1, game.Scores.Single(s => s.PlayerId == game.Second.Id).Points);
    }

    [Fact]
    public void Opening_the_first_card_shows_it_and_halves_the_points()
    {
        var game = Rated();
        var outsider = Outsider(game).Id;
        game.Open(outsider);
        var view = game.ForPlayer(outsider, Lang.En);
        Assert.Equal(ScoreOf(game.First), view.FirstScore);
        Assert.True(view.Halved);

        game.Guess(outsider, ScoreOf(game.Second) > ScoreOf(game.First) ? HigherGuess.Second : HigherGuess.First);
        Assert.Throws<HigherRuleException>(() => game.Open(outsider)); // only before guessing
        game.Reveal();
        Assert.Equal(HigherGame.WhoPoints / 2, game.Scores.Single(s => s.PlayerId == outsider).Points);
    }

    [Fact]
    public void The_difference_game_scores_by_how_close_the_guess_is()
    {
        var game = Rated(difference: true);
        var outsider = Outsider(game).Id;
        var truth = ScoreOf(game.Second) - ScoreOf(game.First);
        Assert.Throws<HigherRuleException>(() => game.Guess(outsider, HigherGuess.Equal));
        Assert.Throws<HigherRuleException>(() => game.GuessDifference(outsider, 10));

        game.GuessDifference(outsider, truth + 1);
        game.Reveal();
        Assert.Equal(3, game.Scores.Single(s => s.PlayerId == outsider).Points); // one off
        Assert.Equal(0, HigherGame.DifferencePoints(4));
    }

    [Fact]
    public void An_equal_guess_is_right_only_when_the_scores_are_the_same()
    {
        var game = new HigherGame(Three, Traits, new HigherSettings(2), seed: 1);
        foreach (var p in Three) game.Rate(p.Id, [5, 5]);
        var outsider = Outsider(game).Id;
        game.Guess(outsider, HigherGuess.Equal);
        game.Reveal();
        Assert.Equal(HigherGame.WhoPoints, game.Scores.Single(s => s.PlayerId == outsider).Points);
    }

    [Fact]
    public void The_second_card_moves_to_first_and_the_game_ends_after_every_trait()
    {
        var game = Rated();
        var shown = new List<(string First, string Second)>();
        while (game.Stage != HigherStage.Ended)
        {
            shown.Add((game.First.Id, game.Second.Id));
            game.Reveal();
            game.Next();
        }
        Assert.Equal(4, shown.Count);
        Assert.Equal(shown[0].Second, shown[1].First);
        Assert.Equal(2, game.ForPlayer("p1", Lang.En).Results.Length);
    }

    [Fact]
    public void Two_players_both_guess_every_round_for_half()
    {
        var game = Rated(players: [Three[0], Three[1]]); // p1 is 7, p2 is 4
        var right = game.First.Id == "p1" ? HigherGuess.First : HigherGuess.Second;
        game.Guess("p1", right);
        game.Guess("p2", right);
        Assert.Equal(HigherStage.Revealed, game.Stage);
        Assert.All(game.Scores, s => Assert.Equal(1, s.Points));
    }

    [Fact]
    public void With_the_first_card_open_everyone_sees_it_and_the_second_player_sits_out_at_full_points()
    {
        var game = new HigherGame(Three, Traits, new HigherSettings(2, FirstOpen: true), seed: 1);
        int[] scores = [7, 4, 1];
        for (var i = 0; i < 3; i++) game.Rate(Three[i].Id, [scores[i], scores[i]]);

        var outsider = Outsider(game).Id;
        Assert.Equal(ScoreOf(game.First), game.ForPlayer(outsider, Lang.En).FirstScore);
        Assert.Throws<HigherRuleException>(() => game.Open(outsider));
        Assert.Throws<HigherRuleException>(() => game.Guess(game.Second.Id, HigherGuess.Second));

        var right = ScoreOf(game.Second) > ScoreOf(game.First) ? HigherGuess.Second : HigherGuess.First;
        game.Guess(outsider, right);
        game.Guess(game.First.Id, right);
        Assert.Equal(HigherStage.Revealed, game.Stage); // the second player was not waited for
        Assert.Equal(HigherGame.WhoPoints, game.Scores.Single(s => s.PlayerId == outsider).Points);
        Assert.Equal(HigherGame.WhoPoints, game.Scores.Single(s => s.PlayerId == game.First.Id).Points);
    }

    [Fact]
    public void The_host_can_start_without_a_player_who_never_rated()
    {
        var game = new HigherGame(Three, Traits, new HigherSettings(2), seed: 1);
        game.Rate("p1", [7, 7]);
        Assert.Throws<HigherRuleException>(game.Begin); // one is not enough
        game.Rate("p2", [4, 4]);
        game.Begin();
        Assert.Equal(HigherStage.Guessing, game.Stage);
        Assert.Equal(2, game.Rounds); // 2 traits × (2 players on the cards − 1)
        Assert.DoesNotContain("p3", new[] { game.First.Id, game.Second.Id });
        Assert.Throws<HigherRuleException>(() => game.Guess("p3", HigherGuess.First)); // sits the game out
        game.Guess("p1", HigherGuess.First);
        game.Guess("p2", HigherGuess.First);
        Assert.Equal(HigherStage.Revealed, game.Stage); // nobody waits for p3
    }

    [Fact]
    public void Ratings_must_cover_every_trait_within_the_scale()
    {
        var game = new HigherGame(Three, Traits, new HigherSettings(2), seed: 1);
        Assert.Throws<HigherRuleException>(() => game.Rate("p1", [5]));
        Assert.Throws<HigherRuleException>(() => game.Rate("p1", [5, 11]));
    }

    [Fact]
    public void The_finish_screen_gets_everyones_total_after_each_round()
    {
        var game = Rated();
        Assert.Null(game.ForPlayer("p1", Lang.En).Race); // only once the game is over
        while (game.Stage != HigherStage.Ended)
        {
            foreach (var p in Three) game.Guess(p.Id, HigherGuess.First);
            game.Next();
        }
        var race = game.ForPlayer("p1", Lang.En).Race!;
        Assert.Equal(game.Rounds, race.Rounds.Length);
        var final = game.Scores.ToDictionary(s => s.PlayerId, s => s.Points);
        Assert.Equal(race.PlayerIds.Select(id => final[id]), race.Rounds[^1].Totals); // last round = final totals, leader first
        Assert.True(race.Rounds[^1].Totals.SequenceEqual(race.Rounds[^1].Totals.OrderByDescending(t => t)));
    }

    [Fact]
    public void A_race_with_no_scored_round_is_empty()
    {
        Assert.Null(ScoreRace.From([]));
    }
}
