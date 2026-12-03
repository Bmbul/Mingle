using System.Collections.Immutable;

namespace Mingle.Engine.Tests;

public class PickTests
{
    private static readonly Player[] Two = [new("a", "Ani", Lang.En), new("b", "Arman", Lang.En)];

    private static readonly Card[] Pool = [.. Enumerable.Range(1, 30).Select(i =>
        new Card($"i{i}", "idea", 1, [], ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText($"Idea {i}"))))];

    private static PickGame Game() => new(Two, Pool, new PickSettings(), seed: 5);

    private static ImmutableArray<string> Dealt(PickGame g) => [.. g.ForPlayer("a", Lang.En).Dealt.Select(d => d.Id)];

    /// <summary>Both keep the first <paramref name="shared"/> dealt cards, and different ones for the rest.</summary>
    private static void Choose(PickGame g, int shared)
    {
        var d = Dealt(g);
        g.Choose("a", [.. d.Take(10)]);
        g.Choose("b", [.. d.Take(shared), .. d.Skip(10).Take(10 - shared)]);
    }

    /// <summary>Both vote the first card of every match until one is left.</summary>
    private static void PlayOut(PickGame g)
    {
        while (g.Stage == PickStage.Bracket)
        {
            var view = g.ForPlayer("a", Lang.En);
            var first = view.Rounds[view.RoundIndex].Matches[view.MatchIndex].Items[0].Id;
            g.Vote("a", first);
            g.Vote("b", first);
        }
    }

    [Fact]
    public void Twenty_cards_are_dealt_and_each_keeps_exactly_ten()
    {
        var g = Game();
        Assert.Equal(20, Dealt(g).Length);
        Assert.Throws<PickRuleException>(() => g.Choose("a", [.. Dealt(g).Take(9)]));
        Assert.Throws<PickRuleException>(() => g.Choose("a", [.. Dealt(g).Take(9), "nope"]));
        g.Choose("a", [.. Dealt(g).Take(10)]);
        Assert.Equal(PickStage.Choosing, g.Stage);
        Assert.Empty(g.ForPlayer("b", Lang.En).MyChoices); // a's choices stay hidden
    }

    [Fact]
    public void The_cards_both_kept_play_a_bracket_of_twos_and_a_three_when_odd()
    {
        var g = Game();
        Choose(g, shared: 5);
        var view = g.ForPlayer("a", Lang.En);
        Assert.Equal(PickStage.Bracket, g.Stage);
        Assert.Equal(5, view.Both.Length);
        Assert.Equal([2, 3], view.Rounds[0].Matches.Select(m => m.Items.Length));

        PlayOut(g);
        view = g.ForPlayer("a", Lang.En);
        Assert.Equal(PickStage.Ended, g.Stage);
        Assert.Equal([2, 1], view.Rounds.Select(r => r.Matches.Length)); // 5 → 2 → 1
        Assert.Contains(view.Winner!.Id, view.Both.Select(b => b.Id));
    }

    [Fact]
    public void A_split_vote_shows_both_picks_and_votes_again()
    {
        var g = Game();
        Choose(g, shared: 4);
        var items = g.ForPlayer("a", Lang.En).Rounds[0].Matches[0].Items;
        g.Vote("a", items[0].Id);
        g.Vote("b", items[1].Id);
        var view = g.ForPlayer("a", Lang.En);
        Assert.Equal(2, view.Split.Length);
        Assert.Null(view.MyVote);
        Assert.Equal(0, view.MatchIndex);

        g.Vote("a", items[1].Id);
        g.Vote("b", items[1].Id);
        view = g.ForPlayer("a", Lang.En);
        Assert.Equal(items[1].Id, view.Rounds[0].Matches[0].WinnerId);
        Assert.Empty(view.Split);
        Assert.Equal(1, view.MatchIndex);
    }

    [Fact]
    public void With_fewer_than_two_shared_cards_everything_either_kept_plays()
    {
        var g = Game();
        Choose(g, shared: 1);
        Assert.Equal(19, g.ForPlayer("a", Lang.En).Rounds[0].Matches.Sum(m => m.Items.Length));
        PlayOut(g);
        Assert.NotNull(g.ForPlayer("b", Lang.En).Winner);
    }

    [Fact]
    public void Only_two_players_can_play()
    {
        Assert.Throws<PickRuleException>(() => new PickGame([.. Two, new Player("c", "C", Lang.En)], Pool, new PickSettings(), 1));
    }
}
