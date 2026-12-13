using System.Collections.Immutable;

namespace Mingle.Engine.Tests;

public class HaveTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 14, 20, 0, 0, TimeSpan.Zero);

    private static Card W(int i) => new($"w{i}", "spy", 1, [], new[] { Lang.Hy, Lang.En }.ToImmutableDictionary(l => l, l => new CardText($"{l}{i}")));

    private static HaveGame Game(int players, HaveSettings? settings = null, int words = 60) =>
        new(Enumerable.Range(0, players).Select(i => new Player($"p{i}", $"P{i}", i == 1 ? Lang.En : Lang.Hy)), Enumerable.Range(0, words).Select(W), settings ?? new(), 1, T0);

    private static HaveView V(HaveGame game, int player = 0) => game.ForPlayer($"p{player}", Lang.Hy, T0);

    /// <summary>Everyone takes the first word offered; returns what each has.</summary>
    private static int[] ChooseAll(HaveGame game, int players)
    {
        var things = Enumerable.Range(0, players).Select(i => V(game, i).Offer[0]).ToArray();
        for (var i = 0; i < players; i++) game.Choose($"p{i}", things[i], T0);
        return things;
    }

    [Fact]
    public void Two_players_ask_in_turns_and_the_first_to_find_the_other_takes_the_board()
    {
        var game = Game(2, new(Boards: 2));
        Assert.Equal(16, V(game).Words.Length);
        Assert.Throws<HaveRuleException>(() => game.Choose("p0", V(game, 1).Offer[0], T0)); // somebody else's word
        var things = ChooseAll(game, 2);

        var view = V(game);
        Assert.Equal((HaveStage.Asking, "p0", "p1"), (view.Stage, view.AskerId, view.TargetId)); // nobody else to ask
        Assert.Empty(view.Things); // nothing given away
        Assert.Equal(things[0], view.MyWord);
        Assert.Throws<HaveRuleException>(() => game.Answer("p0", HaveAnswer.Yes, T0));
        game.Answer("p1", HaveAnswer.SortOf, T0);
        Assert.Equal(new HaveNews("p0", "p1", HaveAnswer.SortOf), V(game).News);

        // A wrong guess costs the next turn: p0 asks, and asks again.
        game.Guess("p1", "p0", things[1], T0);
        Assert.Equal("p0", V(game).AskerId);
        game.Answer("p1", HaveAnswer.No, T0);
        Assert.Equal("p0", V(game).AskerId);
        Assert.Throws<HaveRuleException>(() => game.Guess("p1", "p0", things[0], T0));

        game.Guess("p0", "p1", things[1], T0);
        view = V(game);
        Assert.Equal(HaveStage.Result, view.Stage);
        Assert.Equal([("p0", 1), ("p1", 0)], view.Scores.Select(s => (s.PlayerId, s.Points))); // no prize for staying hidden in two
        Assert.Equal([("p0", things[0], null), ("p1", things[1], "p0")], view.Things.Select(t => (t.PlayerId, t.Word, t.FinderId)));

        game.Next(T0);
        ChooseAll(game, 2);
        Assert.Equal("p1", V(game).AskerId); // the other one starts
        game.Guess("p1", "p0", V(game, 0).MyWord!.Value, T0);
        game.Next(T0);
        Assert.Equal(HaveStage.Ended, game.Stage);
        Assert.Equal(32, game.PlayedCardIds.Count());
    }

    [Fact]
    public void In_a_group_the_found_play_on_and_the_last_one_hidden_gets_points()
    {
        var game = Game(4);
        var things = ChooseAll(game, 4);
        Assert.Equal(4, things.Distinct().Count());
        Assert.Null(V(game).TargetId);
        Assert.Throws<HaveRuleException>(() => game.Ask("p0", "p0"));
        game.Ask("p0", "p2");
        game.Ask("p0", "p3"); // changed their mind
        Assert.Throws<HaveRuleException>(() => game.Answer("p2", HaveAnswer.Yes, T0));
        game.Answer("p3", HaveAnswer.Yes, T0);

        game.Guess("p1", "p2", things[2], T0);
        Assert.Equal("p2", V(game).AskerId); // found, and still asks
        Assert.Equal(things[2], Assert.Single(V(game, 3).Things).Word);
        Assert.Throws<HaveRuleException>(() => game.Ask("p2", "p2"));
        game.Guess("p2", "p1", things[1], T0);
        Assert.Throws<HaveRuleException>(() => game.Ask("p3", "p1")); // no secret left
        game.Guess("p3", "p0", things[0], T0);

        Assert.Equal(HaveStage.Result, game.Stage);
        Assert.Equal([0, 1, 1, 1 + HaveGame.HiddenPoints], V(game).Scores.Select(s => s.Points));
    }

    [Fact]
    public void Time_moves_the_game_on()
    {
        var game = Game(3);
        game.Choose("p1", V(game, 1).Offer[2], T0);
        game.TimeUp(T0.AddSeconds(29));
        Assert.Equal(HaveStage.Choosing, game.Stage);
        game.TimeUp(T0.AddSeconds(30));
        Assert.Equal(HaveStage.Asking, game.Stage);
        Assert.Equal(V(game, 1).Offer[2], V(game, 1).MyWord);
        Assert.Contains(V(game, 2).MyWord!.Value, V(game, 2).Offer);
        game.TimeUp(T0.AddSeconds(90));
        Assert.Equal("p1", V(game).AskerId);
    }

    [Fact]
    public void Who_leaves_is_skipped_and_can_come_back_for_the_next_board()
    {
        var game = Game(4);
        var things = ChooseAll(game, 4);
        game.Ask("p0", "p1");
        game.Leave("p1", T0);
        Assert.Null(V(game).TargetId);
        game.Leave("p0", T0);
        Assert.Equal(("p2", "p3"), (V(game).AskerId, V(game).TargetId));
        game.Guess("p2", "p3", things[3], T0);
        Assert.Equal(HaveStage.Result, game.Stage);

        game.Next(T0);
        game.Choose("p0", V(game, 0).Offer[0], T0);
        game.Choose("p2", V(game, 2).Offer[0], T0);
        game.Choose("p3", V(game, 3).Offer[0], T0);
        Assert.Equal((HaveStage.Asking, 3), (game.Stage, V(game).Hidden.Length));

        game.Leave("p0", T0);
        game.Leave("p2", T0);
        Assert.Equal(HaveStage.Ended, game.Stage);
    }

    [Fact]
    public void A_big_group_has_a_thing_each_and_a_small_deck_starts_over()
    {
        var game = Game(20, new(Boards: 2), words: 25);
        Assert.Equal(20, ChooseAll(game, 20).Distinct().Count());
        for (var i = 1; i < 20; i++)
        {
            var view = V(game);
            var asker = view.AskerId!;
            var target = view.Hidden.First(id => id != asker);
            game.Guess(asker, target, game.ForPlayer(target, Lang.Hy, T0).MyWord!.Value, T0);
        }
        game.Next(T0);
        Assert.Equal(20, V(game).Words.Distinct().Count());
        Assert.Throws<HaveRuleException>(() => Game(2, words: 15));
    }
}
