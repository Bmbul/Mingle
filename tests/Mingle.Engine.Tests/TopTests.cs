using System.Collections.Immutable;
using Mingle.DAL.Content;

namespace Mingle.Engine.Tests;

public class TopTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 15, 20, 0, 0, TimeSpan.Zero);
    /// <summary>After the time to read the question.</summary>
    private static readonly DateTimeOffset Open = T0.AddSeconds(3);

    private static Card Q(int i) => new($"q{i}", "top", 1, [], new[] { Lang.Hy, Lang.En }.ToImmutableDictionary(l => l,
        l => new CardText($"{l}{i}", [.. Enumerable.Range(1, 6).Select(a => $"{l}{i}-{a}")])));

    private static TopGame Game(int players, TopSettings? settings = null, int questions = 20) =>
        new(Enumerable.Range(0, players).Select(i => new Player($"p{i}", $"P{i}", i == 1 ? Lang.En : Lang.Hy)), Enumerable.Range(0, questions).Select(Q), settings ?? new(), 1, T0);

    private static TopView V(TopGame game, string player = "p0") => game.ForPlayer(player, Lang.Hy, T0);
    private static TopView Checker(TopGame game) => V(game, V(game).CheckerId!);
    private static void Tap(TopGame game, int? answer) => game.Check(V(game).CheckerId!, answer, Open);
    private static int[] Points(TopGame game) => [.. V(game).Teams.Select(t => t.Points)];
    private static int PointsOf(TopGame game, string player) => V(game).Teams.Single(t => t.PlayerIds.Contains(player)).Points;

    [Fact]
    public void The_first_to_press_answers_and_only_the_checker_sees_the_answers()
    {
        var game = Game(2);
        Assert.Equal(3, V(game).OpensIn);
        Assert.Throws<TopRuleException>(() => game.Press("p0", T0)); // still reading
        game.Press("p0", Open);
        Assert.Throws<TopRuleException>(() => game.Press("p1", Open));

        var mine = V(game);
        Assert.Equal((TopStage.Answering, "p0", "p1"), (mine.Stage, mine.SpeakerId, mine.CheckerId));
        Assert.All(mine.Answers, a => Assert.Null(a.Text));
        var hers = game.ForPlayer("p1", Lang.En, T0);
        Assert.All(hers.Answers, a => Assert.StartsWith("En", a.Text));

        Assert.Throws<TopRuleException>(() => game.Check("p0", 0, Open)); // not the checker
        game.Check("p1", 1, Open);
        Assert.Equal([false, true, false, false, false, false], V(game).Answers.Select(a => a.Text is not null));
        Assert.Equal(25, V(game).Bank);
        Assert.Throws<TopRuleException>(() => game.Check("p1", 1, Open)); // found already
    }

    [Fact]
    public void With_two_the_other_gets_twice_the_rest_after_three_mistakes_and_nobody_takes_three_in_a_row()
    {
        var game = Game(2);
        game.Press("p0", Open);
        foreach (var said in new int?[] { 0, null, null, null }) Tap(game, said);
        Assert.Equal((TopStage.Result, 35, 65 * 2), (game.Stage, PointsOf(game, "p0"), PointsOf(game, "p1")));
        Assert.All(V(game).Answers, a => Assert.NotNull(a.Text)); // the whole board is open

        game.Next(T0);
        game.Press("p0", Open);
        for (var i = 0; i < 6; i++) Tap(game, i);
        Assert.Equal(35 + 100, PointsOf(game, "p0"));
        game.Next(T0);
        Assert.Equal((false, true), (V(game).MayPress, V(game, "p1").MayPress));
        Assert.Throws<TopRuleException>(() => game.Press("p0", Open));
        // The other one lets it pass: then both can press again.
        game.TimeUp(Open.AddSeconds(30));
        Assert.Equal((TopStage.Result, 0), (game.Stage, V(game).Gains.Sum()));
        game.Next(T0);
        Assert.True(V(game).MayPress);
    }

    [Fact]
    public void With_three_the_one_who_has_not_seen_the_board_steals_and_checking_goes_round()
    {
        var game = Game(3);
        game.Press("p0", Open);
        var first = V(game).CheckerId!;
        var thief = first == "p1" ? "p2" : "p1";
        foreach (var said in new int?[] { 0, 1, null, null, null }) Tap(game, said);
        var view = V(game);
        Assert.Equal((TopStage.Steal, thief, first), (view.Stage, view.SpeakerId, view.CheckerId));
        Assert.All(V(game, thief).Answers.Skip(2), a => Assert.Null(a.Text));
        Assert.Equal((16 + 12 + 8 + 4) * 2, view.Bank); // everything still hidden is at stake, twice
        Tap(game, 2);
        Assert.Equal((35 + 25, 80), (PointsOf(game, "p0"), PointsOf(game, thief)));
        game.Undo(first, Open); // a wrong tap: both sides' points come back
        Assert.Equal((TopStage.Steal, 0, 0), (game.Stage, PointsOf(game, "p0"), PointsOf(game, thief)));
        Tap(game, 5); // any hidden answer wins all of them
        Assert.Equal((35 + 25, 80), (PointsOf(game, "p0"), PointsOf(game, thief)));

        game.Next(T0);
        game.Press("p0", Open);
        Assert.Equal(thief, V(game).CheckerId);
        foreach (var said in new int?[] { 0, null, null, null, null }) Tap(game, said);
        Assert.Equal((60 + 35, 80, 0), (PointsOf(game, "p0"), PointsOf(game, thief), PointsOf(game, first))); // the steal was wrong
    }

    [Fact]
    public void Teams_stay_and_take_turns_to_answer_and_to_check()
    {
        var game = Game(5);
        Assert.Equal((TopStage.Teams, 2), (game.Stage, V(game).Teams.Length));
        Assert.Equal("", V(game).Question);
        game.Begin(T0);
        var teams = V(game).Teams.Select(t => t.PlayerIds).ToArray();
        Assert.Equal([2, 3], teams.Select(t => t.Length).Order());
        var (side, others) = (teams[0], teams[1]);

        List<string> checkers = [];
        for (var round = 0; round < others.Length; round++)
        {
            game.Press(side[1], Open);
            List<string> speakers = [];
            checkers.Add(V(game).CheckerId!);
            for (var i = 0; i < side.Length; i++)
            {
                speakers.Add(V(game).SpeakerId!);
                Tap(game, i);
            }
            Assert.Equal(side.Order(), speakers.Order());
            Assert.Equal(side[1], speakers[0]);
            for (var i = side.Length; i < 6; i++) Tap(game, i);
            game.Next(T0);
        }
        Assert.Equal(others.Order(), checkers.Order());
        Assert.Equal(teams, V(game).Teams.Select(t => t.PlayerIds));
    }

    [Fact]
    public void The_checker_can_take_back_a_wrong_tap_even_one_that_ended_the_round()
    {
        var game = Game(2);
        game.Press("p0", Open);
        foreach (var said in new int?[] { 0, null, null, null }) Tap(game, said);
        Assert.Equal((false, true), (V(game).CanUndo, Checker(game).CanUndo));
        Assert.Throws<TopRuleException>(() => game.Undo("p0", Open));
        game.Undo("p1", Open);
        Assert.Equal((TopStage.Answering, 2, 0, "p0"), (game.Stage, V(game).Mistakes, PointsOf(game, "p0"), V(game).SpeakerId));
        Assert.Throws<TopRuleException>(() => game.Undo("p1", Open)); // one step only
        Tap(game, 1);
        Assert.Equal(60, V(game).Bank);
    }

    [Fact]
    public void Silence_is_a_mistake_and_later_rounds_count_more()
    {
        var game = Game(2, new(Rounds: 4));
        List<int> times = [];
        for (var round = 0; round < 4; round++)
        {
            times.Add(V(game).Times);
            game.Press(round % 2 == 0 ? "p0" : "p1", Open);
            game.TimeUp(Open); // too early
            Assert.Equal(0, V(game).Mistakes);
            Tap(game, 5);
            for (var i = 1; i <= 3; i++) game.TimeUp(Open.AddSeconds(30 * i));
            Assert.False(V(game).News!.InTime);
            Assert.Equal((TopStage.Result, (4 + 96 * 2) * times[^1]), (game.Stage, V(game).Gains.Sum()));
            game.Next(T0);
        }
        Assert.Equal([1, 1, 2, 3], times);
        Assert.Equal((TopStage.Ended, 1), (game.Stage, V(game).WinnerTeams.Length));
        Assert.Equal(4, game.PlayedCardIds.Distinct().Count());
    }

    [Fact]
    public void Whoever_leaves_is_replaced_and_the_game_ends_when_one_side_is_empty()
    {
        var game = Game(4);
        game.Begin(T0);
        var (side, others) = (V(game).Teams[0].PlayerIds, V(game).Teams[1].PlayerIds);
        game.Press(side[0], Open);
        game.Leave(side[0], Open);
        Assert.Equal(side[1], V(game).SpeakerId);
        var checker = V(game).CheckerId!;
        game.Leave(checker, Open);
        Assert.Equal(others.Single(id => id != checker), V(game).CheckerId);
        // The one left there has seen the board, so after the mistakes the rest is just theirs.
        foreach (var said in new int?[] { 0, null, null, null }) Tap(game, said);
        Assert.Equal([35, 130], Points(game));

        game.Next(T0);
        game.Press(side[0], Open); // back
        game.Leave(side[0], Open);
        game.Leave(side[1], Open);
        Assert.Equal(TopStage.Ended, game.Stage);
    }

    [Fact]
    public void A_question_must_be_in_everyones_language_and_comes_once()
    {
        Assert.Throws<TopRuleException>(() => new TopGame([new("a", "A", Lang.Ru), new("b", "B", Lang.Hy)], [Q(1)], new(), 1, T0));
        Assert.Throws<TopRuleException>(() => Game(1));
        Assert.Equal(3, V(Game(2, questions: 3)).Rounds); // a small deck makes a short game
    }

    [Fact]
    public void Every_starter_question_has_six_different_answers_in_every_language()
    {
        var cards = StarterContent.Current().Decks.Where(d => d.Style == DeckStyle.Top).SelectMany(d => d.Cards).ToList();
        Assert.True(cards.Count >= 60);
        Assert.All(cards, c => Assert.All(Langs.All, lang =>
        {
            var text = c.Texts[lang];
            Assert.Equal(6, text.Options.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.Matches(lang switch { Lang.Hy => "^Ասա ", Lang.Ru => "^Назови ", _ => "^Name " }, text.Text);
            Assert.All(text.Options, o => Assert.InRange(o.Length, 1, 32)); // fits the board on a phone
        }));
    }
}
