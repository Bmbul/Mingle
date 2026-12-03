using System.Collections.Immutable;

namespace Mingle.Engine.Tests;

public class MeYouTests
{
    private static readonly Player[] Two = [new("a", "Ani", Lang.En), new("b", "Arman", Lang.En)];

    /// <summary>Ten cards at each depth, named by it ("d2-…"), so a test can see the level.</summary>
    private static readonly Card[] Pool = [.. Enumerable.Range(1, 3).SelectMany(d => Enumerable.Range(1, 10).Select(i =>
        new Card($"d{d}-{i}", "meyou", d, [], ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText($"d{d}-{i}")))))];

    private static MeYouGame Game(int cards = 20) => new(Two, Pool, new MeYouSettings(cards), seed: 3);

    private static void Agree(MeYouGame g) { g.Pick("a", "a"); g.Pick("b", "a"); }
    private static void Split(MeYouGame g) { g.Pick("a", "a"); g.Pick("b", "b"); }

    [Fact]
    public void Agreeing_scores_and_splitting_loses_but_never_below_zero()
    {
        var g = Game();
        Split(g);
        Assert.Equal(0, g.Score);
        g.Next();
        Agree(g);
        Assert.Equal(1, g.Score);
        Assert.True(g.ForPlayer("a", Lang.En).Reveal!.Same);
        g.Next();
        Split(g);
        Assert.Equal(0, g.Score);
        Assert.Equal(1, g.Best);
    }

    [Fact]
    public void The_cards_get_trickier_as_the_score_rises_and_easier_when_it_drops()
    {
        var g = Game();
        Assert.StartsWith("d1", g.ForPlayer("a", Lang.En).Text);
        for (var i = 0; i < 3; i++) { Agree(g); g.Next(); }
        Assert.Equal(2, g.Level);
        Assert.StartsWith("d2", g.ForPlayer("a", Lang.En).Text);
        for (var i = 0; i < 3; i++) { Agree(g); g.Next(); }
        Assert.StartsWith("d3", g.ForPlayer("a", Lang.En).Text);
        Split(g); g.Next();
        Assert.StartsWith("d2", g.ForPlayer("a", Lang.En).Text);
    }

    [Fact]
    public void The_other_pick_stays_hidden_until_both_are_in()
    {
        var g = Game();
        g.Pick("a", "b");
        var view = g.ForPlayer("b", Lang.En);
        Assert.Null(view.MyPick);
        Assert.Null(view.Reveal);
        Assert.Equal("a", Assert.Single(view.PickedIds));
        Assert.Throws<MeYouRuleException>(g.Next);
    }

    [Fact]
    public void The_game_ends_after_its_cards_with_every_card_listed()
    {
        var g = Game(cards: 3);
        for (var i = 0; i < 3; i++) { Agree(g); g.Next(); }
        Assert.Equal(MeYouStage.Ended, g.Stage);
        Assert.Equal(3, g.ForPlayer("a", Lang.En).Played.Length);
    }

    [Fact]
    public void Only_two_players_can_play()
    {
        Assert.Throws<MeYouRuleException>(() => new MeYouGame([.. Two, new Player("c", "C", Lang.En)], Pool, new MeYouSettings(), 1));
        Assert.Throws<MeYouRuleException>(() => Game().Pick("a", "c"));
    }
}
