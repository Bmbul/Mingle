using System.Collections.Immutable;

namespace Mingle.Engine.Tests;

public class MapTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 20, 0, 0, TimeSpan.Zero);

    private static Player[] People(int n) => [.. Enumerable.Range(0, n).Select(i => new Player($"p{i}", $"P{i}", Lang.En))];

    private static Card Q(int i) => new($"q{i}", "quiz", 1, [],
        ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText($"Question {i}?", ["right", "w1", "w2", "w3"])));

    private static MapGame Started(int players = 4)
    {
        var game = new MapGame(People(players), new MapSettings(), Enumerable.Range(0, 60).Select(Q), seed: 3);
        game.Begin();
        return game;
    }

    private static MapView View(MapGame g, string id = "p0") => g.ForPlayer(id, Lang.En, Now);

    /// <summary>Every player of <paramref name="team"/> taps the right answer, or a wrong one.</summary>
    private static void TeamAnswers(MapGame g, int team, bool right)
    {
        var view = View(g);
        var q = view.Questions.Single(q => q.Team == team);
        var correct = Array.IndexOf([.. q.Options], "right");
        foreach (var id in view.Teams[team].PlayerIds) g.Answer(id, right ? correct : (correct + 1) % 4, Now);
    }

    private static string Member(MapGame g, int team) => View(g).Teams[team].PlayerIds[0];

    [Fact]
    public void Teams_are_even_and_each_starts_with_an_outer_district()
    {
        var game = new MapGame(People(7), new MapSettings(), [Q(1)], seed: 1);
        Assert.Equal(3, game.TeamCount);
        Assert.Equal([3, 2, 2], View(game).Teams.Select(t => t.PlayerIds.Length).OrderDescending());
        Assert.Throws<MapRuleException>(() => game.Shuffle(5)); // four teams at most
        game.Shuffle(2);
        game.Begin();
        var view = View(game);
        Assert.Equal(MapStage.Choosing, view.Stage);
        Assert.All(view.Teams, t => Assert.Equal(1, t.Points));
        Assert.Throws<MapRuleException>(() => new MapGame(People(1), new MapSettings(), [Q(1)], seed: 1));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    [InlineData(4, 2)]
    public void Two_or_three_players_each_play_as_their_own_team(int players, int teams)
    {
        var game = new MapGame(People(players), new MapSettings(), [Q(1)], seed: 1);
        Assert.Equal(teams, game.TeamCount);
        Assert.All(View(game).Teams, t => Assert.Equal(players / teams, t.PlayerIds.Length));
    }

    [Fact]
    public void A_team_only_goes_next_to_its_land_and_a_right_answer_takes_an_empty_district()
    {
        var game = Started();
        var view = View(game);
        var home = view.Districts.Single(d => d.Owner == 0).Id;
        Assert.All(view.Choosable, d => Assert.Contains(MapGame.Borders, b => (b.A == home && b.B == d) || (b.B == home && b.A == d)));
        Assert.Throws<MapRuleException>(() => game.Choose(Member(game, 1), view.Choosable[0], Now)); // not their turn
        Assert.Throws<MapRuleException>(() => game.Choose(Member(game, 0), "kentron", Now));          // not next to them

        var target = view.Choosable[0];
        game.Choose(Member(game, 0), target, Now);
        Assert.Single(View(game).Questions);
        TeamAnswers(game, 0, right: true);
        Assert.Equal(MapOutcome.Took, View(game).Outcome);
        Assert.Equal(0, View(game).Districts.Single(d => d.Id == target).Owner);
    }

    [Fact]
    public void A_tie_in_the_team_counts_as_wrong_and_time_up_reveals_what_was_picked()
    {
        var game = Started();
        game.Choose(Member(game, 0), View(game).Choosable[0], Now);
        var team = View(game).Teams[0].PlayerIds;
        game.Answer(team[0], 0, Now);
        game.Answer(team[1], 1, Now);
        Assert.Equal(MapOutcome.Missed, View(game).Outcome); // 1–1: no team answer

        game.Next(Now);
        game.Choose(Member(game, 1), View(game).Choosable[0], Now);
        var correct = View(game).Questions[0].Options.IndexOf("right");
        game.Answer(View(game).Teams[1].PlayerIds[0], correct, Now);
        game.TimeUp(Now.AddSeconds(5));                     // too early: nothing happens
        Assert.Equal(MapStage.Answering, game.Stage);
        game.TimeUp(Now.AddSeconds(MapGame.AnswerSeconds)); // the one pick is the team's answer
        Assert.Equal(MapOutcome.Took, View(game).Outcome);
    }

    /// <summary>
    /// Team 0 marches from its corner toward team 1 (which always misses) until it is team 0's turn next to team 1's
    /// land; returns that district.
    /// </summary>
    private static string MarchToBattle(MapGame game)
    {
        string[] path = ["ajapnyak", "arabkir", "kentron", "erebuni", "shengavit", "norkmarash", "kanaker"];
        while (game.Stage != MapStage.Ended)
        {
            var view = View(game);
            var owner = (string d) => view.Districts.Single(x => x.Id == d).Owner;
            if (view.TurnTeam == 0 && view.Choosable.FirstOrDefault(d => owner(d) == 1) is { } enemy) return enemy;
            var empty = view.Choosable.Where(d => owner(d) is null).ToList();
            game.Choose(Member(game, view.TurnTeam), path.FirstOrDefault(empty.Contains) ?? empty[0], Now);
            TeamAnswers(game, view.TurnTeam, right: view.TurnTeam == 0);
            game.Next(Now);
        }
        throw new InvalidOperationException("Team 0 never reached team 1.");
    }

    [Fact]
    public void Each_side_of_a_battle_gets_its_own_question_and_the_attacker_needs_the_defender_to_miss()
    {
        var game = Started();
        var battle = MarchToBattle(game);
        game.Choose(Member(game, 0), battle, Now);
        var questions = View(game).Questions;
        Assert.Equal(2, questions.Length);
        Assert.NotEqual(questions[0].Text, questions[1].Text);
        Assert.Empty(View(game, View(game).Teams[1].PlayerIds[0]).Questions.Single(q => q.Team == 0).Votes); // the rivals don't see picks

        TeamAnswers(game, 0, right: true);
        TeamAnswers(game, 1, right: true);
        Assert.Equal(MapOutcome.Again, View(game).Outcome);
        game.Next(Now);
        Assert.Equal(2, View(game).Pair);
        TeamAnswers(game, 0, right: true);
        TeamAnswers(game, 1, right: false);
        Assert.Equal(MapOutcome.Took, View(game).Outcome);
        Assert.Equal(0, View(game).Districts.Single(d => d.Id == battle).Owner);
    }

    [Fact]
    public void After_three_pairs_both_right_the_defender_keeps_it()
    {
        var game = Started();
        var battle = MarchToBattle(game);
        game.Choose(Member(game, 0), battle, Now);
        for (var pair = 1; pair <= MapGame.MaxPairs; pair++)
        {
            TeamAnswers(game, 0, right: true);
            TeamAnswers(game, 1, right: true);
            if (pair < MapGame.MaxPairs) { Assert.Equal(MapOutcome.Again, game.Outcome); game.Next(Now); }
        }
        Assert.Equal(MapOutcome.Kept, game.Outcome);
        Assert.Equal(1, View(game).Districts.Single(d => d.Id == battle).Owner);
    }

    [Fact]
    public void The_game_ends_after_every_teams_turns_and_ties_share_the_win()
    {
        var game = new MapGame(People(4), new MapSettings(1), Enumerable.Range(0, 30).Select(Q), seed: 3);
        game.Begin();
        game.Choose(Member(game, 0), View(game).Choosable[0], Now);
        TeamAnswers(game, 0, right: false);
        game.Next(Now);
        game.Choose(Member(game, 1), View(game).Choosable[0], Now);
        TeamAnswers(game, 1, right: false);
        game.Next(Now);
        Assert.Equal(MapStage.Ended, game.Stage);
        Assert.Equal([0, 1], View(game).WinnerTeams.ToArray()); // 1 point each
    }
}
