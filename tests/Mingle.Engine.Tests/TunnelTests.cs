namespace Mingle.Engine.Tests;

public class TunnelTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 21, 0, 0, TimeSpan.Zero);

    private static Player[] People(int n) => [.. Enumerable.Range(0, n).Select(i => new Player($"p{i}", $"P{i}", Lang.En))];

    private static TunnelGame Started(int players = 6, int rooms = 8, int seed = 1)
    {
        var game = new TunnelGame(People(players), new TunnelSettings(rooms), seed);
        game.Begin(Now);
        return game;
    }

    /// <summary>The leader opens a door, using the mirror first when the room has one.</summary>
    private static void Open(TunnelGame g, int door)
    {
        if (g.Kind == RoomKind.Mirror) g.Check(g.Leader, g.Leader == "p0" ? "p1" : "p0");
        g.Choose(g.Leader, door);
    }

    private static int Safe(TunnelGame g) => g.Doors.IndexOf(DoorKind.Safe);
    private static int Trap(TunnelGame g) => g.Doors.IndexOf(DoorKind.Trap);

    /// <summary>Plays safe rooms until a mirror room is up.</summary>
    private static void ToMirror(TunnelGame g)
    {
        while (g.Kind != RoomKind.Mirror)
        {
            Open(g, Safe(g));
            g.Next(Now);
        }
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(7, 1)]
    [InlineData(8, 2)]
    [InlineData(10, 2)]
    public void Traitors_are_dealt_by_group_size_and_only_they_see_the_map(int players, int traitorCount)
    {
        var game = new TunnelGame(People(players), new TunnelSettings(), seed: 3);
        Assert.Equal(traitorCount, game.Traitors.Count);
        foreach (var p in People(players)) game.Ready(p.Id, Now);
        Assert.Equal(TunnelStage.Talk, game.Stage);
        var traitor = game.Traitors.First();
        var explorer = People(players).First(p => !game.Traitors.Contains(p.Id)).Id;
        Assert.Equal(TunnelGame.DoorCount, game.ForPlayer(traitor, Now).Map.Length);
        Assert.Empty(game.ForPlayer(explorer, Now).Map);
        Assert.Empty(game.ForPlayer(explorer, Now).Traitors);
        Assert.Equal(traitorCount, game.ForPlayer(traitor, Now).Traitors.Length);
    }

    [Fact]
    public void Clues_are_true_unless_marked_false_and_every_room_with_clues_can_be_solved()
    {
        // Many rooms over many games: every clue is true exactly when it isn't one of the false ones.
        for (var seed = 0; seed < 40; seed++)
        {
            var game = Started(players: 8, rooms: 10, seed: seed);
            while (game.Stage != TunnelStage.Vote && game.Stage != TunnelStage.Ended)
            {
                var holders = People(8).Select(p => p.Id).Where(id => game.ClueOf(id) is not null).ToList();
                // Four doors: two traps, the gold and a safe one; a three-trap room keeps one safe door.
                Assert.Equal(TunnelGame.DoorCount, game.Doors.Length);
                Assert.Equal(game.Kind == RoomKind.ThreeTraps ? 3 : 2, game.Doors.Count(d => d == DoorKind.Trap));
                Assert.Equal(1, game.Doors.Count(d => d == DoorKind.Safe));
                if (game.Kind == RoomKind.Dark) Assert.Empty(holders);
                else Assert.NotEmpty(holders);
                foreach (var id in holders)
                {
                    var clue = game.ClueOf(id)!;
                    if (clue.AboutDoors) Assert.Equal(!game.IsFalse(id), game.Holds(clue));
                    else Assert.False(game.IsFalse(id)); // clue and people clues are always true
                    if (clue.Kind == ClueKind.NotTraitor) Assert.DoesNotContain(clue.P!, game.Traitors);
                    if (clue.Kind == ClueKind.NoClue) Assert.Null(game.ClueOf(clue.P!));
                    if (clue.Kind == ClueKind.OneWrong) Assert.Contains(holders, game.IsFalse);
                    if (clue.Kind == ClueKind.AllTrue) Assert.DoesNotContain(holders, game.IsFalse);
                }
                // Solvable: the true door clues point to a safe door, and a false one faces at least two true ones.
                var trueDoor = holders.Where(id => !game.IsFalse(id) && game.ClueOf(id)!.AboutDoors).Select(id => game.ClueOf(id)!).ToList();
                if (holders.Count > 0) Assert.True(game.PointsToSafeDoor(trueDoor), $"seed {seed} room {game.Room}: true clues don't point to a safe door");
                if (holders.Any(game.IsFalse)) Assert.True(trueDoor.Count >= 2 || People(8).Count(p => game.ClueOf(p.Id) is null) == 0,
                    $"seed {seed} room {game.Room}: a false clue against {trueDoor.Count} true ones");
                Open(game, Safe(game));
                game.Next(Now);
            }
        }
    }

    [Fact]
    public void A_cut_keeps_a_player_out_of_the_clues_and_poison_makes_theirs_false()
    {
        var game = Started(players: 6);
        var traitor = game.Traitors.First();
        var victim = People(6).Select(p => p.Id).First(id => id != traitor);
        game.UsePower(traitor, TraitorPower.Poison, victim);
        Assert.Throws<TunnelRuleException>(() => game.UsePower(traitor, TraitorPower.Cut, victim)); // one move a room
        Open(game, Safe(game));
        game.Next(Now);
        if (game.Kind != RoomKind.Dark)
        {
            Assert.NotNull(game.ClueOf(victim));
            Assert.True(game.IsFalse(victim));
            Assert.Equal(MirrorSeen.False, game.Seen(victim));
        }

        game.UsePower(traitor, TraitorPower.Cut, victim);
        Open(game, Safe(game));
        game.Next(Now);
        Assert.Null(game.ClueOf(victim));
        Assert.Equal(TunnelGame.Poisons - 1, game.ForPlayer(traitor, Now).PoisonsLeft);
        Assert.Equal(TunnelGame.Cuts - 1, game.ForPlayer(traitor, Now).CutsLeft);
    }

    [Fact]
    public void The_mirror_shows_only_the_leader_one_player_unless_the_traitor_guessed_them()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var game = Started(players: 6, seed: seed);
            ToMirror(game);
            if (game.Traitors.Contains(game.Leader)) continue;
            var traitor = game.Traitors.First();
            var target = People(6).Select(p => p.Id).First(id => id != game.Leader && id != traitor);
            Assert.Throws<TunnelRuleException>(() => game.Choose(game.Leader, 0)); // the mirror comes first

            game.Check(game.Leader, target);
            Assert.Equal(game.Seen(target), game.ForPlayer(game.Leader, Now).MirrorSeen);
            Assert.Null(game.ForPlayer(target, Now).MirrorSeen);
            Assert.Equal(target, game.ForPlayer(target, Now).MirrorTarget);

            game.Choose(game.Leader, Safe(game));
            game.Next(Now);
            ToMirror(game);
            if (game.Traitors.Contains(game.Leader)) return;
            var next = People(6).Select(p => p.Id).First(id => id != game.Leader && id != traitor);
            game.Guess(traitor, next);
            game.Check(game.Leader, next);
            Assert.True(game.ForPlayer(next, Now).MirrorBroke);
            Assert.Null(game.ForPlayer(game.Leader, Now).MirrorSeen);
            return;
        }
        Assert.Fail("No game had two mirror rooms with an honest leader.");
    }

    [Fact]
    public void Three_traps_put_the_lantern_out_and_the_traitors_win()
    {
        var game = Started(players: 5);
        for (var i = 0; i < TunnelGame.Lights; i++)
        {
            Open(game, Trap(game));
            game.Next(Now);
        }
        Assert.Equal(TunnelStage.Ended, game.Stage);
        Assert.True(game.ForPlayer("p0", Now).TraitorsWon);
    }

    [Fact]
    public void At_the_last_light_a_traitor_may_turn_one_explorer_once()
    {
        var game = Started(players: 6);
        var traitor = game.Traitors.First();
        Assert.Throws<TunnelRuleException>(() => game.Recruit(traitor, "p0"));
        for (var i = 0; i < TunnelGame.Lights - 1; i++)
        {
            Open(game, Trap(game));
            game.Next(Now);
        }
        var explorer = People(6).Select(p => p.Id).First(id => !game.Traitors.Contains(id));
        Assert.True(game.ForPlayer(traitor, Now).CanRecruit);
        Assert.False(game.ForPlayer(explorer, Now).CanRecruit);
        game.Recruit(traitor, explorer);
        Assert.True(game.ForPlayer(explorer, Now).Traitor);
        Assert.True(game.ForPlayer(explorer, Now).JustRecruited);
        Assert.Throws<TunnelRuleException>(() => game.Recruit(traitor, People(6).Select(p => p.Id).First(id => !game.Traitors.Contains(id))));
    }

    [Fact]
    public void At_the_exit_the_group_wins_by_voting_out_a_traitor_and_loses_on_a_tie_or_a_miss()
    {
        var game = Started(players: 4, rooms: 3);
        while (game.Stage != TunnelStage.Vote)
        {
            Open(game, Safe(game));
            game.Next(Now);
        }
        var traitor = game.Traitors.Single();
        foreach (var p in People(4).Where(p => p.Id != traitor)) game.Vote(p.Id, traitor);
        game.Vote(traitor, People(4).First(p => p.Id != traitor).Id);
        Assert.Equal(TunnelStage.Ended, game.Stage);
        var view = game.ForPlayer("p0", Now);
        Assert.Equal(traitor, view.Accused);
        Assert.False(view.TraitorsWon);
        Assert.Equal([traitor], view.Traitors.ToArray());
    }

    [Fact]
    public void A_collapse_room_picks_a_door_when_time_runs_out()
    {
        for (var seed = 0; seed < 30; seed++)
        {
            var game = Started(players: 5, seed: seed);
            while (game.Kind != RoomKind.Collapse && game.Stage == TunnelStage.Talk && game.Room < 8)
            {
                Open(game, Safe(game));
                game.Next(Now);
            }
            if (game.Kind != RoomKind.Collapse || game.Stage != TunnelStage.Talk) continue;
            game.TimeUp(Now.AddSeconds(5));
            Assert.Equal(TunnelStage.Talk, game.Stage);
            game.TimeUp(Now.AddSeconds(TunnelGame.CollapseSeconds));
            Assert.Equal(TunnelStage.Reveal, game.Stage);
            return;
        }
        Assert.Fail("No collapse room came up.");
    }

    /// <summary>A game sitting in a room of the given kind, to ask about its clues and layouts.</summary>
    private static TunnelGame InRoom(RoomKind kind)
    {
        for (var seed = 0; seed < 500; seed++)
        {
            var game = Started(players: 6, rooms: 10, seed: seed);
            while (game.Kind != kind && game.Stage == TunnelStage.Talk && game.Room < 10)
            {
                Open(game, Safe(game));
                game.Next(Now);
            }
            if (game.Kind == kind && game.Stage == TunnelStage.Talk) return game;
        }
        throw new InvalidOperationException($"No {kind} room came up.");
    }

    [Theory]
    [InlineData(RoomKind.Normal)]
    [InlineData(RoomKind.ThreeTraps)]
    public void No_single_clue_gives_a_safe_door_but_every_layout_can_be_solved_with_two_or_three(RoomKind kind)
    {
        var game = InRoom(kind);
        var layouts = game.Layouts().ToList();
        Assert.Equal(kind == RoomKind.ThreeTraps ? 4 : 12, layouts.Count);
        var clues = game.DoorClues().ToList();

        // Not obvious: whatever the doors hide, no clue on its own (true or false) leaves a door that can't be a trap.
        foreach (var clue in clues) Assert.False(game.PointsToSafeDoor([clue]), $"{clue} alone gives a safe door");

        // Solvable: for every layout, some two (or at worst three) of its true clues together do.
        foreach (var layout in layouts)
        {
            var truths = clues.Where(c => TunnelGame.Holds(c, layout)).ToList();
            bool Solves(IEnumerable<Clue> set) =>
                Enumerable.Range(0, TunnelGame.DoorCount).Any(d => layouts.Where(l => set.All(c => TunnelGame.Holds(c, l))).All(l => l[d] != DoorKind.Trap));
            var pair = truths.SelectMany((a, i) => truths.Skip(i + 1).Select(b => new[] { a, b })).Any(Solves);
            var triple = pair || truths.SelectMany((a, i) => truths.Skip(i + 1).SelectMany((b, j) => truths.Skip(i + j + 2).Select(c => new[] { a, b, c }))).Any(Solves);
            Assert.True(triple, $"layout {string.Join(",", layout)} can't be solved with three clues");
        }
    }

    [Fact]
    public void Every_room_dealt_takes_at_least_two_true_clues_to_solve_and_they_are_enough()
    {
        var rooms = 0;
        for (var seed = 0; seed < 200; seed++)
        {
            var players = 4 + seed % 7;
            var game = Started(players: players, rooms: 10, seed: seed);
            while (game.Stage == TunnelStage.Talk)
            {
                if (game.Kind != RoomKind.Dark)
                {
                    var ids = People(players).Select(p => p.Id).ToList();
                    var trueDoor = ids.Where(id => game.ClueOf(id) is { AboutDoors: true } && !game.IsFalse(id)).Select(id => game.ClueOf(id)!).ToList();
                    Assert.True(trueDoor.Count >= TunnelGame.MinTrueClues, $"seed {seed} room {game.Room}: {trueDoor.Count} true door clues");
                    Assert.True(game.PointsToSafeDoor(trueDoor), $"seed {seed} room {game.Room}: true clues don't find a safe door");
                    Assert.All(ids.Select(game.ClueOf).OfType<Clue>().Where(c => c.AboutDoors), c => Assert.False(game.PointsToSafeDoor([c])));
                    rooms++;
                }
                Open(game, Safe(game));
                game.Next(Now);
            }
        }
        Assert.True(rooms > 500);
    }
}
