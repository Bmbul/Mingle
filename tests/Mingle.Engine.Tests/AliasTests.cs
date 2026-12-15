using System.Collections.Immutable;

namespace Mingle.Engine.Tests;

public class AliasTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 12, 20, 0, 0, TimeSpan.Zero);

    private static Card W(string id, params Lang[] langs) =>
        new(id, "alias", 1, [], langs.ToImmutableDictionary(l => l, l => new CardText($"{id}-{l}")));

    private static ImmutableArray<Card> Words(int count, Lang lang = Lang.En) => [.. Enumerable.Range(0, count).Select(i => W($"{lang}{i}", lang))];

    private static Player[][] Teams(int teams, int each = 2, Lang lang = Lang.En) =>
        [.. Enumerable.Range(0, teams).Select(t => Enumerable.Range(0, each).Select(p => new Player($"{t}{p}", $"{t}{p}", lang)).ToArray())];

    private static AliasGame Game(AliasSettings? settings = null, int teams = 2, int each = 2) =>
        new(Teams(teams, each), Words(50), settings ?? new(), 1);

    /// <summary>A whole turn; the last word goes to <paramref name="last"/>.</summary>
    private static void Play(AliasGame game, int guessed, int skipped = 0, int? last = null)
    {
        game.Begin(T0);
        for (var i = 0; i < guessed; i++) game.Guessed();
        for (var i = 0; i < skipped; i++) game.Skip();
        game.TimeUp(T0.AddSeconds(60));
        game.LastWord(last);
        game.Accept();
    }

    [Fact]
    public void A_guessed_word_gives_a_point_and_a_skipped_one_costs_one()
    {
        var game = Game();
        Play(game, 7, 2);
        Assert.Equal([5, 0], game.Scores);
        Play(game, 1, 4); // never below zero
        Assert.Equal([5, 0], game.Scores);

        var free = Game(new(SkipCost: 0));
        Play(free, 7, 2);
        Assert.Equal([7, 0], free.Scores);
    }

    [Fact]
    public void The_last_word_is_open_to_every_team_and_costs_nothing()
    {
        var game = Game();
        Play(game, 3, last: 1);
        Assert.Equal([3, 1], game.Scores);
        Play(game, 3, last: null);
        Assert.Equal([3, 4], game.Scores);
    }

    [Fact]
    public void The_turn_ends_only_when_its_time_is_up()
    {
        var game = Game();
        game.Begin(T0);
        Assert.Equal(60, game.SecondsLeft(T0));
        game.TimeUp(T0.AddSeconds(59));
        Assert.Equal(AliasStage.Explaining, game.Stage);
        game.TimeUp(T0.AddSeconds(60));
        Assert.Equal(AliasStage.LastWord, game.Stage);
        Assert.Throws<AliasRuleException>(game.Guessed); // a late swipe
    }

    [Fact]
    public void A_wrong_swipe_can_be_put_right_before_the_turn_counts()
    {
        var game = Game();
        game.Begin(T0);
        game.Guessed();
        game.Skip();
        game.TimeUp(T0.AddSeconds(60));
        game.LastWord(1);
        Assert.Equal((0, 1), (game.TurnPoints(0), game.TurnPoints(1)));
        game.Flip(1);
        Assert.Equal(2, game.TurnPoints(0));
        game.Flip(2); // the other team did not guess it after all
        Assert.Equal((1, 0), (game.TurnPoints(0), game.TurnPoints(1)));
        game.Accept();
        Assert.Equal([1, 0], game.Scores);
    }

    [Fact]
    public void Teams_take_turns_and_so_do_the_members_even_in_teams_of_different_sizes()
    {
        var game = new AliasGame([Teams(1, 3)[0], Teams(2, 2)[1]], Words(50), new(), 1);
        var explainers = new List<string>();
        for (var i = 0; i < 8; i++) { explainers.Add(game.Explainer.Id); Play(game, 1); }
        Assert.Equal(["00", "10", "01", "11", "02", "10", "00", "11"], explainers);
    }

    [Fact]
    public void The_round_is_finished_before_anyone_wins_and_a_tie_plays_on()
    {
        var game = Game(new(Target: 5));
        Play(game, 6);
        Assert.Equal(AliasStage.Ready, game.Stage); // the other team still has its turn
        Play(game, 6);
        Assert.Equal(AliasStage.Ready, game.Stage); // level
        Assert.Equal(2, game.Round);
        Play(game, 1);
        Play(game, 2);
        Assert.Equal(AliasStage.Ended, game.Stage);
        Assert.Equal(1, Assert.Single(game.Winners));
    }

    [Fact]
    public void Nobody_wins_a_game_stopped_before_the_first_point()
    {
        var game = Game();
        game.End();
        Assert.Empty(game.Winners);
    }

    [Fact]
    public void Words_come_in_the_explainers_language_and_none_repeats_until_all_were_played()
    {
        var teams = new[] { Teams(1, 2, Lang.Hy)[0], Teams(2, 2, Lang.Ru)[1] };
        var game = new AliasGame(teams, [.. Words(5, Lang.Hy), .. Words(5, Lang.En), W("both", Lang.Hy, Lang.Ru)], new(), 3);
        game.Begin(T0);
        var seen = new List<string>();
        for (var i = 0; i < 6; i++)
        {
            Assert.True(game.Word!.Supports(Lang.Hy));
            seen.Add(game.Word.Id);
            game.Guessed();
        }
        Assert.Equal(6, seen.Distinct().Count());
        Assert.NotNull(game.Word); // all played: they start over
    }

    [Fact]
    public void New_words_come_before_the_ones_played_last_time()
    {
        var words = Words(10);
        var fresh = new CardFreshness(words.Take(7).ToDictionary(w => w.Id, _ => new CardSeen(1, T0)));
        var game = new AliasGame(Teams(2), words, new(), 5, fresh);
        game.Begin(T0);
        var first = new List<string>();
        for (var i = 0; i < 3; i++) { first.Add(game.Word!.Id); game.Guessed(); }
        Assert.Equal(words.Skip(7).Select(w => w.Id).Order(), first.Order());
    }

    [Fact]
    public void It_needs_two_teams_of_two()
    {
        Assert.Throws<AliasRuleException>(() => Game(teams: 1, each: 4));
        Assert.Throws<AliasRuleException>(() => Game(each: 1));
        Assert.Throws<AliasRuleException>(() => new AliasGame(Teams(2), [], new(), 1));
    }

    [Fact]
    public void On_your_forehead_everyone_plays_alone_and_the_most_words_win()
    {
        var game = new AliasGame(Teams(3, 1), Words(50), new(Way: AliasWay.Explain, Turns: 2), 1);
        foreach (var (guessed, skipped) in new[] { (3, 2), (1, 0), (0, 4), (2, 0), (1, 0), (0, 0) })
        {
            Assert.Equal(AliasStage.Ready, game.Stage);
            game.Begin(T0);
            for (var i = 0; i < guessed; i++) game.Guessed();
            for (var i = 0; i < skipped; i++) game.Skip();
            Assert.False(game.Acted);
            game.TimeUp(T0.AddSeconds(60));
            Assert.Equal(AliasStage.Review, game.Stage); // nobody else could guess the last word
            game.Accept();
        }
        Assert.Equal(AliasStage.Ended, game.Stage);
        Assert.Equal([5, 2, 0], game.Scores); // skipping is free
        Assert.Equal(0, Assert.Single(game.Winners));

        Assert.Throws<AliasRuleException>(() => new AliasGame(Teams(1, 1), Words(5), new(Way: AliasWay.Act), 1));
        Assert.Throws<AliasRuleException>(() => new AliasGame(Teams(2, 2), Words(5), new(Way: AliasWay.Act), 1));
    }

    [Fact]
    public void Unheard_is_played_in_teams()
    {
        var game = new AliasGame(Teams(2), Words(20), new(Way: AliasWay.Unheard), 1);
        Assert.False(game.Forehead);
        game.Begin(T0);
        Assert.False(game.Acted); // the word is said out loud
        Assert.Throws<AliasRuleException>(() => new AliasGame(Teams(3, 1), Words(5), new(Way: AliasWay.Unheard), 1)); // teams of 2 or more, like Alias
    }

    [Fact]
    public void A_theme_keeps_the_turn_to_its_own_words()
    {
        var food = new Deck("food", ImmutableDictionary<Lang, string>.Empty, Words(10));
        var game = new AliasGame(Teams(2, 1), [.. food.Cards, .. Words(40, Lang.Ru)], new(Way: AliasWay.Mix), 1);
        game.Begin(T0, food);
        var acted = 0;
        for (var i = 0; i < 25; i++) // more than the theme has: it starts over
        {
            Assert.Contains(game.Word!, food.Cards);
            if (game.Acted) acted++;
            game.Guessed();
        }
        Assert.InRange(acted, 1, 24);
    }
}
