using System.Collections.Immutable;

namespace Mingle.Engine.Tests;

public class MapTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 20, 0, 0, TimeSpan.Zero);

    private static Player[] People(int n) => [.. Enumerable.Range(0, n).Select(i => new Player($"p{i}", $"P{i}", Lang.En))];

    private static Card Q(int i) => new($"q{i}", "quiz", 1, [],
        ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText($"Question {i}?", ["right", "w1", "w2", "w3"])));

    private static MapGame Started(int players = 4, bool advanced = false)
    {
        var game = new MapGame(People(players), new MapSettings(Advanced: advanced), Enumerable.Range(0, 60).Select(Q), seed: 3);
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
        Assert.All(view.Teams, t => Assert.Equal(1, t.Points)); // classic: no capitals, an outer district is worth 1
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
        Assert.All(view.Choosable, d => Assert.Contains(d, MapBoards.Yerevan.Neighbours(home)));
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

    /// <summary>How many steps apart two districts are on the board.</summary>
    private static int Distance(MapBoard board, string from, string to)
    {
        var seen = new Dictionary<string, int> { [from] = 0 };
        var queue = new Queue<string>([from]);
        while (queue.TryDequeue(out var d))
            foreach (var n in board.Neighbours(d).Where(n => !seen.ContainsKey(n))) { seen[n] = seen[d] + 1; queue.Enqueue(n); }
        return seen[to];
    }

    /// <summary>
    /// Both teams take empty districts toward each other (team 1 succeeds on its first <paramref name="team1Takes"/>
    /// turns, then misses) until it is team 0's turn next to a district of team 1 that passes <paramref name="want"/>.
    /// </summary>
    private static string March(MapGame game, Func<string, bool> want, int team1Takes = 1)
    {
        var board = game.Board;
        var taken1 = 0;
        while (game.Stage != MapStage.Ended)
        {
            var view = View(game);
            var owner = (string d) => view.Districts.Single(x => x.Id == d).Owner;
            if (view.TurnTeam == 0 && view.Choosable.FirstOrDefault(d => owner(d) == 1 && want(d)) is { } enemy) return enemy;
            var goal = game.Capital(1 - view.TurnTeam);
            var empty = view.Choosable.Where(d => owner(d) is null).OrderBy(d => Distance(board, d, goal)).ToList();
            game.Choose(Member(game, view.TurnTeam), empty[0], Now);
            var right = view.TurnTeam == 0 || taken1++ < team1Takes;
            TeamAnswers(game, view.TurnTeam, right);
            game.Next(Now);
        }
        throw new InvalidOperationException("Team 0 never reached team 1.");
    }

    /// <summary>Team 0 marches next to a district of team 1 that isn't its capital.</summary>
    private static string MarchToBattle(MapGame game) => March(game, d => d != game.Capital(1));

    /// <summary>The team whose turn it is spends it on nothing: an empty district, answered wrong.</summary>
    private static void Pass(MapGame game)
    {
        var view = View(game);
        var empty = view.Choosable.First(d => view.Districts.Single(x => x.Id == d).Owner is null);
        game.Choose(Member(game, view.TurnTeam), empty, Now);
        TeamAnswers(game, view.TurnTeam, right: false);
        game.Next(Now);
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

    /// <summary>Team 0 lays siege to <paramref name="target"/>: a right answer starts it.</summary>
    private static void Besiege(MapGame game, string target)
    {
        game.Choose(Member(game, 0), target, Now, siege: true);
        Assert.Single(View(game).Questions); // only the besiegers answer
        TeamAnswers(game, 0, right: true);
        Assert.Equal(MapOutcome.Besieged, game.Outcome);
        game.Next(Now);
    }

    [Fact]
    public void A_siege_starts_with_a_right_answer_and_takes_the_district_unless_broken_within_two_turns()
    {
        var game = Started(advanced: true);
        var target = MarchToBattle(game);
        Assert.True(View(game).CanSiege);
        Besiege(game, target);
        Pass(game);                                     // team 1's first turn goes by
        Assert.Equal(1, Assert.Single(View(game).Sieges).TurnsLeft);
        Pass(game);                                     // team 0
        Pass(game);                                     // team 1's second turn: the siege wins
        Assert.Equal(0, game.OwnerOf(target));
        Assert.Contains(View(game).Events, e => e.Kind == MapEventKind.SiegeWon && e.District == target);
    }

    [Fact]
    public void A_wrong_answer_starts_no_siege()
    {
        var game = Started(advanced: true);
        var target = MarchToBattle(game);
        game.Choose(Member(game, 0), target, Now, siege: true);
        TeamAnswers(game, 0, right: false);
        Assert.Equal(MapOutcome.Missed, game.Outcome);
        Assert.Empty(View(game).Sieges);
    }

    [Fact]
    public void One_siege_at_a_time_and_a_turns_rest_after_it_ends()
    {
        var game = Started(advanced: true);
        var target = MarchToBattle(game);
        Besiege(game, target);
        Pass(game);                                     // team 1
        Assert.False(View(game).CanSiege);              // team 0 already has a siege going
        Pass(game);                                     // team 0
        Pass(game);                                     // team 1: the siege wins and ends
        Assert.False(View(game).CanSiege);              // team 0 rests this turn
        Pass(game);                                     // team 0
        Pass(game);                                     // team 1
        Assert.True(View(game).CanSiege);               // and may besiege again
    }

    [Fact]
    public void The_owner_breaks_a_siege_by_winning_a_battle_over_it()
    {
        var game = Started(advanced: true);
        var target = MarchToBattle(game);
        Besiege(game, target);
        Assert.Contains(target, View(game).Choosable); // team 1 may fight back for its own district
        game.Choose(Member(game, 1), target, Now);
        Assert.Equal(MapMove.Break, game.Move);
        TeamAnswers(game, 1, right: true);
        TeamAnswers(game, 0, right: false);
        Assert.Equal(MapOutcome.Broke, game.Outcome);
        Assert.Empty(View(game).Sieges);
        Assert.Equal(1, game.OwnerOf(target));
    }

    [Fact]
    public void A_capital_falls_when_its_team_misses_twice_first_and_that_team_starts_over_as_rebels()
    {
        var game = Started(advanced: true);
        var capital = March(game, d => d == game.Capital(1), team1Takes: 0);
        game.Choose(Member(game, 0), capital, Now, siege: true); // a capital can't be besieged: it is the duel
        Assert.Equal(MapMove.Capital, game.Move);
        TeamAnswers(game, 0, right: true);
        TeamAnswers(game, 1, right: false);
        Assert.Equal(MapOutcome.Again, game.Outcome);
        game.Next(Now);
        TeamAnswers(game, 0, right: false);
        TeamAnswers(game, 1, right: true);
        game.Next(Now);
        TeamAnswers(game, 0, right: true);
        TeamAnswers(game, 1, right: false);              // team 1's second miss, team 0 has one
        Assert.Equal(MapOutcome.CapitalFell, game.Outcome);
        Assert.Equal(0, game.OwnerOf(capital));
        var view = View(game);
        Assert.False(view.Teams[1].Out);                 // nobody sits out: a new capital somewhere free
        Assert.Contains(view.Events, e => e.Kind == MapEventKind.Rebels && e.Team == 1);
        Assert.Equal(game.Capital(1), Assert.Single(view.Districts, d => d.Owner == 1).Id);
        game.Next(Now);
        Assert.Equal(MapStage.Choosing, game.Stage);
    }

    [Fact]
    public void A_capital_holds_when_the_attacker_misses_twice_or_after_five_pairs()
    {
        var game = Started(advanced: true);
        var capital = March(game, d => d == game.Capital(1), team1Takes: 0);
        game.Choose(Member(game, 0), capital, Now);
        for (var pair = 1; pair <= MapGame.CapitalPairs; pair++)
        {
            TeamAnswers(game, 0, right: true);
            TeamAnswers(game, 1, right: true);
            if (pair < MapGame.CapitalPairs) { Assert.Equal(MapOutcome.Again, game.Outcome); game.Next(Now); }
        }
        Assert.Equal(MapOutcome.Kept, game.Outcome);
        Assert.False(View(game).Teams[1].Out);
    }

    [Fact]
    public void Land_cut_off_from_its_capital_becomes_no_ones()
    {
        // On Yerevan: Nubarashen's team holds Erebuni and, behind it, Nork-Marash; the other team takes Erebuni.
        var game = Started(advanced: true);
        var south = game.Capital(0) == "nubarashen" ? 0 : 1;
        var north = 1 - south;
        var plans = new Dictionary<int, Queue<(string District, bool Right)>>
        {
            [south] = new([("erebuni", true), ("norkmarash", true), ("shengavit", false), ("shengavit", false)]),
            [north] = new([("arabkir", true), ("kentron", true), ("erebuni", true)]),
        };
        while (plans[north].Count > 0)
        {
            var team = game.TurnTeam;
            var (district, right) = plans[team].Dequeue();
            game.Choose(Member(game, team), district, Now);
            TeamAnswers(game, team, right);
            if (game.Defender is { } defender) TeamAnswers(game, defender, right: false);
            if (plans[north].Count > 0) game.Next(Now);
        }
        Assert.Equal(north, game.OwnerOf("erebuni"));
        Assert.Null(game.OwnerOf("norkmarash"));
        Assert.Contains(View(game).Events, e => e.Kind == MapEventKind.CutOff && e.District == "norkmarash");
    }

    [Fact]
    public void Every_board_is_one_connected_map_with_spread_starts_and_room_for_its_circles()
    {
        foreach (var board in MapBoards.All)
        {
            var ids = board.Spots.Select(s => s.Id).ToList();
            Assert.Equal(ids.Count, ids.Distinct().Count());
            Assert.All(board.Borders, b => { Assert.Contains(b.A, ids); Assert.Contains(b.B, ids); });
            Assert.All(ids, id => Assert.Equal(ids.Count - 1, ids.Count(other => other != id && Distance(board, id, other) > 0)));
            foreach (var (count, starts) in board.Starts)
            {
                Assert.Equal(count, starts.Distinct().Count());
                Assert.All(starts, s => Assert.Contains(s, ids));
                // Starts never touch: every team gets at least one turn before it can be attacked.
                Assert.All(starts, a => Assert.All(starts.Where(b => b != a), b => Assert.True(Distance(board, a, b) >= 2, $"{board.Id}: {a}–{b}")));
            }
            foreach (var a in board.Spots)
            {
                Assert.InRange(a.X, 40, board.Width - 40);
                Assert.InRange(a.Y, 40, board.Height - 40);
                Assert.All(board.Spots.Where(b => b != a), b => Assert.True(Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2)) >= 80, $"{board.Id}: {a.Id} overlaps {b.Id}"));
            }
        }
    }

    [Theory]
    [InlineData("armenia")]
    [InlineData("great-armenia")]
    [InlineData("western-armenia")]
    [InlineData("world")]
    public void Every_board_plays(string board)
    {
        var game = new MapGame(People(8), new MapSettings(2, board, Advanced: true), Enumerable.Range(0, 60).Select(Q), seed: 5);
        game.Begin();
        Assert.Equal(board, View(game).Board);
        Assert.Equal(4, View(game).Teams.Count(t => t.Capital is not null));
        while (game.Stage != MapStage.Ended) Pass(game);
    }

    [Fact]
    public void A_whole_region_adds_its_bonus_in_the_advanced_game_only()
    {
        foreach (var advanced in new[] { false, true })
        {
            // Yerevan: the south (Erebuni, Nubarashen, Shengavit) is worth +2 to whoever holds all three.
            var game = Started(advanced: advanced);
            var south = game.Capital(0) == "nubarashen" ? 0 : 1;
            var plans = new Dictionary<int, Queue<string>> { [south] = new(["erebuni", "shengavit"]), [1 - south] = new(["ajapnyak", "ajapnyak"]) };
            while (plans[south].Count > 0)
            {
                var team = game.TurnTeam;
                game.Choose(Member(game, team), plans[team].Dequeue(), Now);
                TeamAnswers(game, team, right: team == south);
                game.Next(Now);
            }
            // Nubarashen 1 (double as a capital in the advanced game) + Erebuni 2 + Shengavit 2, and the region's 2.
            Assert.Equal(advanced ? 2 + 2 + 2 + 2 : 1 + 2 + 2, View(game).Teams[south].Points);
        }
    }

    [Fact]
    public void Every_region_is_made_of_neighbouring_districts_of_its_board()
    {
        foreach (var board in MapBoards.All)
        {
            Assert.NotEmpty(board.Regions);
            foreach (var region in board.Regions)
            {
                Assert.All(region.Districts, d => Assert.Contains(board.Spots, s => s.Id == d));
                // Joined: every district of the region touches another one of it.
                Assert.All(region.Districts, d => Assert.Contains(board.Neighbours(d), region.Districts.Contains));
                Assert.InRange(region.Bonus, 1, 2);
            }
            Assert.Equal(board.Regions.Sum(r => r.Districts.Length), board.Regions.SelectMany(r => r.Districts).Distinct().Count());
        }
    }

    [Fact]
    public void The_classic_game_has_no_capital_duel_no_siege_and_no_cut_off()
    {
        var game = Started();
        var capital = March(game, d => d == game.Capital(1), team1Takes: 0);
        Assert.False(View(game).CanSiege);
        Assert.Throws<MapRuleException>(() => game.Choose(Member(game, 0), capital, Now, siege: true));
        game.Choose(Member(game, 0), capital, Now);
        Assert.Equal(MapMove.Attack, game.Move);         // an ordinary battle
        TeamAnswers(game, 0, right: true);
        TeamAnswers(game, 1, right: false);
        Assert.Equal(MapOutcome.Took, game.Outcome);
        game.Next(Now);
        Assert.Contains(capital, View(game).Districts.Where(d => d.Owner == 0).Select(d => d.Id));
    }

    [Fact]
    public void Districts_worth_more_ask_harder_questions()
    {
        // Ten cards at each level; the question for a district has the district's value as its difficulty.
        var pool = Enumerable.Range(0, 30).Select(i => Q(i) with { Depth = 1 + i / 10 });
        var game = new MapGame(People(4), new MapSettings(), pool, seed: 3);
        game.Begin();
        var board = game.Board;
        for (var turn = 0; turn < 6 && game.Stage == MapStage.Choosing; turn++)
        {
            var view = View(game);
            var district = view.Choosable[0];
            game.Choose(Member(game, view.TurnTeam), district, Now);
            var depth = int.Parse(View(game).Questions[0].Text["Question ".Length..^1]) / 10 + 1;
            Assert.Equal(board.Value(district), depth);
            TeamAnswers(game, view.TurnTeam, right: true);
            if (game.Defender is { } d) TeamAnswers(game, d, right: false);
            game.Next(Now);
        }
    }
}
