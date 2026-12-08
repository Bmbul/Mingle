using System.Collections.Immutable;

namespace Mingle.Engine.Tests;

public class SabotageTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 20, 0, 0, TimeSpan.Zero);

    private static Player[] People(int n) => [.. Enumerable.Range(0, n).Select(i => new Player($"p{i}", $"P{i}", Lang.En))];

    private static Card Q(int i) => new($"q{i}", "quiz", 1, [],
        ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText($"Question {i}?", ["right", "w1", "w2", "w3"])));

    private static SabotageGame Started(int players = 6, int rounds = 5)
    {
        var game = new SabotageGame(People(players), new SabotageSettings(rounds), Enumerable.Range(0, 40).Select(Q), seed: 7);
        game.Begin(Now);
        return game;
    }

    private static SabotageView View(SabotageGame g, string id = "p0") => g.ForPlayer(id, Lang.En, Now);

    private static string Member(SabotageGame g, int team) => View(g).Teams[team].PlayerIds[0];

    /// <summary>Every player of <paramref name="team"/> taps the right answer, or a wrong one.</summary>
    private static void TeamAnswers(SabotageGame g, int team, bool right)
    {
        var member = Member(g, team);
        var q = View(g, member).Questions.Single();
        var correct = q.Options.IndexOf("right");
        foreach (var id in View(g).Teams[team].PlayerIds) g.Answer(id, right ? correct : (correct + 1) % 4, Now);
    }

    /// <summary>Plays a round where the listed teams are right and the rest wrong, then opens the shop.</summary>
    private static void Round(SabotageGame g, params int[] right)
    {
        for (var t = 0; t < g.TeamCount; t++) TeamAnswers(g, t, right.Contains(t));
        g.Next();
    }

    [Fact]
    public void Each_team_sees_only_its_own_question_and_a_right_answer_earns_coins()
    {
        var game = Started();
        Assert.Equal(3, game.TeamCount);
        Assert.Single(View(game, Member(game, 0)).Questions);
        Assert.NotEqual(View(game, Member(game, 0)).Questions[0].Text, View(game, Member(game, 1)).Questions[0].Text);

        TeamAnswers(game, 0, right: true);
        TeamAnswers(game, 1, right: false);
        Assert.Equal(SabotageStage.Answering, game.Stage); // team 2 is still answering
        TeamAnswers(game, 2, right: true);
        var view = View(game);
        Assert.Equal(SabotageStage.Result, view.Stage);
        Assert.Equal(3, view.Questions.Length);
        Assert.Equal([SabotageGame.Reward, 0, SabotageGame.Reward], view.Gains.ToArray());
    }

    [Fact]
    public void A_sabotage_costs_coins_and_needs_them_and_a_rival()
    {
        var game = Started();
        Round(game, 0);
        Assert.Equal(SabotageStage.Shop, game.Stage);
        Assert.Throws<SabotageRuleException>(() => game.Buy(Member(game, 1), Sabotage.Flip, 0, Now)); // team 1 has no coins
        Assert.Throws<SabotageRuleException>(() => game.Buy(Member(game, 0), Sabotage.Flip, 0, Now)); // not yourself
        game.Buy(Member(game, 0), Sabotage.Flip, 1, Now);
        game.Buy(Member(game, 0), Sabotage.HalfTime, 2, Now); // changed their mind
        game.Buy(Member(game, 1), null, null, Now);
        Assert.Equal(SabotageStage.Shop, game.Stage);
        game.Buy(Member(game, 2), null, null, Now);
        Assert.Equal(SabotageStage.Answering, game.Stage);
        Assert.Equal(SabotageGame.Reward - SabotageGame.Costs[Sabotage.HalfTime], game.Coins(0));
        var hit = Assert.Single(View(game).Hits);
        Assert.Equal(new SabotageHit(0, Sabotage.HalfTime, 2, false), hit);
        Assert.Equal(SabotageGame.AnswerSeconds / 2, View(game, Member(game, 2)).SecondsLeft);
        Assert.Equal(SabotageGame.AnswerSeconds, View(game, Member(game, 1)).SecondsLeft);
    }

    [Fact]
    public void A_steal_takes_the_reward_and_a_shield_blocks_it()
    {
        var game = Started(players: 4);
        Round(game, 0, 1);
        game.Buy(Member(game, 0), Sabotage.Steal, 1, Now);
        game.Buy(Member(game, 1), null, null, Now);
        Round(game, 0, 1); // team 1 is right, team 0 steals it
        Assert.Equal(100 - 80 + 100 + 100, game.Coins(0));
        Assert.Equal(100, game.Coins(1));

        game.Buy(Member(game, 0), Sabotage.Steal, 1, Now);
        game.Buy(Member(game, 1), Sabotage.Shield, null, Now);
        Assert.True(View(game).Hits.Single(h => h.Kind == Sabotage.Steal).Blocked);
        Round(game, 1);
        Assert.Equal(100 - 50 + 100, game.Coins(1));
        Assert.Equal(220 - 80, game.Coins(0));
    }

    [Fact]
    public void Time_runs_out_per_team_and_the_game_ends_after_the_last_round()
    {
        var game = Started(players: 4, rounds: 1);
        TeamAnswers(game, 0, right: true);
        Assert.Throws<SabotageRuleException>(() => game.Answer(Member(game, 1), 0, Now.AddSeconds(SabotageGame.AnswerSeconds)));
        game.TimeUp(Now.AddSeconds(5));
        Assert.Equal(SabotageStage.Answering, game.Stage);
        game.TimeUp(Now.AddSeconds(SabotageGame.AnswerSeconds));
        Assert.Equal(SabotageStage.Result, game.Stage);
        game.Next();
        Assert.Equal(SabotageStage.Ended, game.Stage);
        Assert.Equal([0], View(game).WinnerTeams.ToArray());
    }

    [Fact]
    public void Two_players_play_one_against_one()
    {
        var game = Started(players: 2);
        Assert.Equal(2, game.TeamCount);
        Round(game, 1);
        game.Buy(Member(game, 1), Sabotage.Fog, 0, Now);
        game.Buy(Member(game, 0), null, null, Now);
        Assert.Equal(Sabotage.Fog, Assert.Single(View(game).Hits).Kind);
    }

    [Fact]
    public void The_host_can_close_the_shop_for_teams_that_take_too_long()
    {
        var game = Started(players: 4);
        Round(game, 0);
        game.Buy(Member(game, 0), Sabotage.Flip, 1, Now);
        game.CloseShop(Now);
        Assert.Equal(SabotageStage.Answering, game.Stage);
        Assert.Equal(2, game.Round);
        Assert.Equal(Sabotage.Flip, Assert.Single(View(game).Hits).Kind);
    }
}
