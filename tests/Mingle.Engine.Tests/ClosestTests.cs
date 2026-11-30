using System.Collections.Immutable;
using Mingle.Engine;

namespace Mingle.Engine.Tests;

public class ClosestTests
{
    private static readonly Player Ani = new("ani", "Ani", Lang.En);
    private static readonly Player Arman = new("arman", "Arman", Lang.En);
    private static readonly Player Lilit = new("lilit", "Lilit", Lang.En);

    private static Card Fact(string id, string answer) =>
        new(id, "number", 1, [], ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText("How many?", [answer, "Fun fact."])));

    private static Card Live(string id) =>
        new(id, "live", 1, [], ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText("{@}, how many photos?")));

    [Fact]
    public void A_fact_card_reveals_once_everyone_has_guessed_and_scores_exact_closest_and_near()
    {
        var game = new ClosestGame([Ani, Arman, Lilit], [Fact("f", "100")], new ClosestSettings(), 1);

        game.Guess(Ani.Id, 100);
        game.Guess(Arman.Id, 93);
        Assert.Equal(ClosestStage.Guessing, game.Stage);
        game.Guess(Lilit.Id, 150);

        Assert.Equal(ClosestStage.Revealed, game.Stage);
        var reveal = game.ForPlayer(Ani.Id, Lang.En).Reveal!;
        Assert.Equal(100, reveal.Answer);
        Assert.Equal("Fun fact.", reveal.Note);
        Assert.Equal([93.0, 100, 150], reveal.Guesses.Select(g => g.Value));
        Assert.Equal(5, reveal.Guesses.Single(g => g.PlayerId == Ani.Id).Points);
        Assert.Equal(1, reveal.Guesses.Single(g => g.PlayerId == Arman.Id).Points); // within 10%, not the closest (Ani is)
        Assert.Equal(0, reveal.Guesses.Single(g => g.PlayerId == Lilit.Id).Points);
    }

    [Fact]
    public void Tied_closest_guesses_both_score()
    {
        var game = new ClosestGame([Ani, Arman], [Fact("f", "50")], new ClosestSettings(), 1);
        game.Guess(Ani.Id, 40);
        game.Guess(Arman.Id, 60);
        Assert.All(game.ForPlayer(Ani.Id, Lang.En).Reveal!.Guesses, g => Assert.Equal(ClosestGame.ClosestPoints, g.Points));
    }

    [Fact]
    public void A_live_card_is_answered_by_the_player_it_names_who_does_not_guess()
    {
        var game = new ClosestGame([Ani, Arman, Lilit], [Live("l")], new ClosestSettings(), 7);
        var subject = game.SubjectId!;
        var others = new[] { Ani, Arman, Lilit }.Where(p => p.Id != subject).ToList();

        Assert.Contains(new[] { Ani, Arman, Lilit }.Single(p => p.Id == subject).Name, game.Prompt(Lang.En));
        Assert.Throws<ClosestRuleException>(() => game.Guess(subject, 10));
        Assert.Throws<ClosestRuleException>(() => game.Answer(others[0].Id, 10));
        others.ForEach(p => game.Guess(p.Id, p == others[0] ? 2_000 : 9_000));
        Assert.Equal(ClosestStage.Guessing, game.Stage); // waiting for the real number
        Assert.True(game.ForPlayer(others[0].Id, Lang.En).GuessedIds.Length == 2);

        game.Answer(subject, 2_150);

        var view = game.ForPlayer(others[0].Id, Lang.En);
        Assert.Equal(ClosestStage.Revealed, view.Stage);
        Assert.Equal(2_150, view.Reveal!.Answer);
        Assert.Null(view.Reveal.Note);
        Assert.Equal(3, view.Reveal.Guesses.Single(g => g.PlayerId == others[0].Id).Points);
        Assert.DoesNotContain(view.Reveal.Guesses, g => g.PlayerId == subject);
    }

    [Fact]
    public void Live_cards_take_turns_over_the_players()
    {
        var game = new ClosestGame([Ani, Arman], [Live("a"), Live("b"), Live("c"), Live("d")], new ClosestSettings(4), 3);
        var subjects = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            subjects.Add(game.SubjectId!);
            game.Next();
        }
        Assert.Equal(2, subjects.Distinct().Count());
        Assert.Equal(subjects[0], subjects[2]);
        Assert.Equal(ClosestStage.Ended, game.Stage);
    }

    [Fact]
    public void The_host_can_reveal_early_and_scores_add_up()
    {
        var game = new ClosestGame([Ani, Arman, Lilit], [Fact("a", "10"), Fact("b", "10")], new ClosestSettings(2), 1);
        Assert.False(game.CanReveal);
        game.Guess(Ani.Id, 10);
        game.Reveal();
        game.Next();
        game.Guess(Ani.Id, 30);
        game.Guess(Arman.Id, 11);
        game.Reveal();

        var scores = game.Scores;
        Assert.Equal([Ani.Id, Arman.Id, Lilit.Id], scores.Select(s => s.PlayerId));
        Assert.Equal(ClosestGame.ExactPoints, scores[0].Points); // 5 + 0
        Assert.Equal(ClosestGame.ClosestPoints, scores[1].Points);
        Assert.Equal(1, scores[0].Exact);
    }

    [Fact]
    public void Answers_are_plain_numbers_and_cards_without_one_are_not_played()
    {
        Assert.True(ClosestGame.TryParseNumber("100 000", out var spaced) && spaced == 100_000);
        Assert.True(ClosestGame.TryParseNumber("5.5", out var half) && half == 5.5);
        Assert.False(ClosestGame.TryParseNumber("about 15", out _));
        Assert.False(ClosestGame.Playable(Fact("x", "lots")));
        Assert.False(ClosestGame.Playable(new Card("y", "live", 1, [], ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText("How many?")))));
        Assert.Throws<ClosestRuleException>(() => new ClosestGame([Ani, Arman], [Fact("x", "lots")], new ClosestSettings(), 1));
    }
}
