using System.Collections.Immutable;

namespace Mingle.Engine;

public enum TunnelStage { Roles, Talk, Reveal, Vote, Ended }

public enum DoorKind { Safe, Gold, Trap }

/// <summary>Dark: no clues. ThreeTraps: only one door of four is safe. Collapse: 30 seconds to choose. Mirror: the leader
/// secretly checks one player's clue first.</summary>
public enum RoomKind { Normal, Dark, ThreeTraps, Collapse, Mirror }

/// <summary>
/// What a clue says. Door clues (<see cref="NotGold"/> to <see cref="SafeRightHalf"/>) can be false; none of them gives a safe door
/// on its own, (the old map
/// or the traitor's poison); clue and people clues are always true. Doors are 0 to 3, left to right (shown as 1 to 4).
/// </summary>
public enum ClueKind
{
    NotGold, OneTrapAmong, NotBothTraps, TrapsAdjacent, TrapsApart, OneTrapEachHalf, TrapsSameHalf, GoldNextToTrap,
    GoldNotNextToTrap, EndsHaveTrap, IsTrap, SafeAtEnd, SafeInMiddle, SafeLeftHalf, SafeRightHalf,
    OneWrong, AllTrue, Count, NobodyAbout,
    HasClue, NoClue, NotTraitor, OneOfTwo,
}

/// <param name="A">A door, or the number of clues for <see cref="ClueKind.Count"/>.</param>
/// <param name="B">The second door of a clue about two doors.</param>
/// <param name="P">A player, for people clues.</param>
/// <param name="Q">The second player of <see cref="ClueKind.OneOfTwo"/>.</param>
public sealed record Clue(ClueKind Kind, int A = 0, int B = 0, string? P = null, string? Q = null)
{
    /// <summary>A clue about the doors (the only kind that can be false).</summary>
    public bool AboutDoors => Kind <= ClueKind.SafeRightHalf;
}

/// <summary>What the mirror showed the leader about one player's clue this room.</summary>
public enum MirrorSeen { Real, False, None }

/// <summary>The traitor's moves on the next room: cut a player off from clues, or poison their clue.</summary>
public enum TraitorPower { Cut, Poison }

/// <param name="Rooms">How many rooms to the exit.</param>
/// <param name="CollapseSeconds">Time to choose a door in a collapsing room.</param>
public sealed record TunnelSettings(int Rooms = 8, int CollapseSeconds = TunnelGame.CollapseSeconds);

/// <summary>The traitors' move on the next room and its target.</summary>
public sealed record TunnelPower(TraitorPower Kind, string Target);

/// <summary>One room behind us: its kind, the door taken and what was behind each.</summary>
public sealed record TunnelRoom(int Room, RoomKind Kind, string LeaderId, int Door, ImmutableArray<DoorKind> Doors);

/// <param name="Traitor">Whether I am a traitor.</param>
/// <param name="Traitors">The traitors: for traitors, and for everyone at the end.</param>
/// <param name="MyClue">My clue this room; null when I got none.</param>
/// <param name="Map">What is behind each door: for traitors while talking, for everyone after the choice.</param>
/// <param name="MirrorTarget">In a mirror room, whom the leader checked (everyone sees that).</param>
/// <param name="MirrorBroke">The traitor guessed whom the leader would check: the mirror showed nothing.</param>
/// <param name="MirrorSeen">What the mirror showed: only for the leader.</param>
/// <param name="MyGuess">In a mirror room, the traitors' guess at whom the leader will check.</param>
/// <param name="Power">The traitors' power this room, if used (applies to the next room).</param>
/// <param name="CanRecruit">The traitors may still turn an explorer (the lantern is down to its last light).</param>
/// <param name="JustRecruited">I was just turned into a traitor.</param>
/// <param name="SecondsLeft">In a collapse room: seconds the leader has left when this view was made.</param>
/// <param name="Votes">At the end: who voted for whom.</param>
/// <param name="Accused">At the end: the player with the most votes, null for a tie.</param>
/// <param name="TraitorsWon">At the end: whether the traitors won.</param>
public sealed record TunnelView(
    TunnelStage Stage,
    int Room,
    int Rooms,
    RoomKind Kind,
    int Lantern,
    int Gold,
    string LeaderId,
    bool Traitor,
    ImmutableArray<string> Traitors,
    Clue? MyClue,
    ImmutableArray<DoorKind> Map,
    int? Chosen,
    string? MirrorTarget,
    bool MirrorBroke,
    MirrorSeen? MirrorSeen,
    string? MyGuess,
    TunnelPower? Power,
    int CutsLeft,
    int PoisonsLeft,
    bool CanRecruit,
    bool JustRecruited,
    int? SecondsLeft,
    ImmutableArray<string> ReadyIds,
    ImmutableArray<string> VotedIds,
    string? MyVote,
    ImmutableDictionary<string, string> Votes,
    string? Accused,
    bool? TraitorsWon,
    ImmutableArray<TunnelRoom> History);

public sealed class TunnelRuleException(string message) : Exception(message);

/// <summary>
/// «Թունելներ» (The tunnels): the group crawls through Yerevan's old tunnels to the exit with a lantern of
/// <see cref="Lights"/> lights; one or two secret traitors want it to go out. Every room has three doors: safe, gold
/// and a trap. A few players (nobody knows how many) get a private clue; the traitors see the whole map and lie. Some
/// clues are false without their holder knowing (the old map, or the traitor's poison), so a clash proves nothing.
/// The leader changes every room and alone picks the door. In mirror rooms the leader secretly learns whether one
/// player's clue was real, false or none, unless the traitors guessed whom. The traitors may cut a player off from
/// clues or poison their clue for the next room, and once turn an explorer when the lantern is down to one light. At
/// the exit everyone votes: catch a traitor and the explorers win; otherwise, or if the lantern goes out, the traitors
/// do. Not thread-safe: a room calls it under its lock.
/// </summary>
public sealed class TunnelGame : IPlaysCards
{
    public const int MinPlayers = 4;
    public const int DoorCount = 4;
    public const int Lights = 3;
    public const int Cuts = 2;
    public const int Poisons = 2;
    public const int CollapseSeconds = 30;
    /// <summary>The recruit needs enough explorers that one turning doesn't decide the game.</summary>
    public const int RecruitFrom = 6;

    private readonly ImmutableArray<Player> players;
    private readonly TunnelSettings settings;
    private readonly Random random;
    private readonly HashSet<string> traitors;
    private readonly List<string> leaders;
    private readonly List<RoomKind> kinds;
    private readonly List<TunnelRoom> history = [];
    private readonly HashSet<string> ready = [];
    private readonly Dictionary<string, string> votes = [];
    private readonly Dictionary<string, Clue> clues = [];
    private readonly HashSet<string> falseClues = [];
    private DoorKind[] doors = [];
    private int cutsLeft = Cuts, poisonsLeft = Poisons;
    private TunnelPower? power, pending;
    private bool recruitUsed;
    private string? recruited;
    private string? guess, mirrorTarget;
    private bool mirrorBroke;
    private DateTimeOffset deadline;

    public TunnelStage Stage { get; private set; } = TunnelStage.Roles;
    public int Room { get; private set; }
    public int Lantern { get; private set; } = Lights;
    public int Gold { get; private set; }
    public int? Chosen { get; private set; }

    public TunnelGame(IEnumerable<Player> players, TunnelSettings settings, int seed)
    {
        this.players = [.. players];
        if (this.players.Length < MinPlayers) throw new TunnelRuleException($"At least {MinPlayers} players are needed.");
        if (settings.Rooms is < 3 or > 15) throw new TunnelRuleException("3 to 15 rooms.");
        this.settings = settings;
        random = new Random(seed);
        traitors = [.. this.players.Select(p => p.Id).OrderBy(_ => random.Next()).Take(TraitorCount(this.players.Length))];
        leaders = [.. this.players.Select(p => p.Id).OrderBy(_ => random.Next())];
        kinds = PlanRooms();
    }

    /// <summary>One traitor up to seven players, two from eight.</summary>
    public static int TraitorCount(int players) => players >= 8 ? 2 : 1;

    /// <summary>How many clues a room deals around: 2 for up to 5 players, 3 up to 8, then 4 (give or take one).</summary>
    public static int ClueCount(int players) => players <= 5 ? 2 : players <= 8 ? 3 : 4;

    public IEnumerable<string> PlayedCardIds => [];

    public IReadOnlySet<string> Traitors => traitors;
    public string Leader => leaders[(Math.Max(Room, 1) - 1) % leaders.Count];
    public RoomKind Kind => Room == 0 ? RoomKind.Normal : kinds[Room - 1];
    public ImmutableArray<DoorKind> Doors => [.. doors];
    public Clue? ClueOf(string playerId) => clues.GetValueOrDefault(playerId);
    public bool IsFalse(string playerId) => falseClues.Contains(playerId);

    /// <summary>The first room is plain; at least two mirror rooms; the rest drawn with plain ones most likely.</summary>
    private List<RoomKind> PlanRooms()
    {
        RoomKind[] bag = [RoomKind.Normal, RoomKind.Normal, RoomKind.Normal, RoomKind.Normal, RoomKind.Mirror, RoomKind.Mirror,
            RoomKind.Dark, RoomKind.ThreeTraps, RoomKind.Collapse];
        var plan = Enumerable.Range(0, settings.Rooms).Select(i => i == 0 ? RoomKind.Normal : bag[random.Next(bag.Length)]).ToList();
        foreach (var at in Enumerable.Range(1, settings.Rooms - 1).OrderBy(_ => random.Next()))
        {
            if (plan.Count(k => k == RoomKind.Mirror) >= Math.Min(2, settings.Rooms - 1)) break;
            plan[at] = RoomKind.Mirror;
        }
        return plan;
    }

    /// <summary>Everyone has seen their role; when all are ready (or the host says so), the first room opens.</summary>
    public void Ready(string playerId, DateTimeOffset now)
    {
        if (Stage != TunnelStage.Roles) throw new TunnelRuleException("The game has started.");
        Me(playerId);
        ready.Add(playerId);
        if (ready.Count == players.Length) NextRoom(now);
    }

    public void Begin(DateTimeOffset now)
    {
        if (Stage != TunnelStage.Roles) throw new TunnelRuleException("The game has started.");
        NextRoom(now);
    }

    /// <summary>A traitor's move for the next room: once a room for the traitors together, while uses last.</summary>
    public void UsePower(string playerId, TraitorPower kind, string targetId)
    {
        RequireTraitor(playerId);
        if (power is not null) throw new TunnelRuleException("One move a room.");
        if (targetId == playerId) throw new TunnelRuleException("Pick someone else.");
        Me(targetId);
        if (kind == TraitorPower.Cut ? cutsLeft == 0 : poisonsLeft == 0) throw new TunnelRuleException("None left.");
        if (kind == TraitorPower.Cut) cutsLeft--; else poisonsLeft--;
        power = new TunnelPower(kind, targetId);
    }

    /// <summary>Once a game, when the lantern is down to its last light, a traitor turns an explorer.</summary>
    public void Recruit(string playerId, string targetId)
    {
        RequireTraitor(playerId);
        if (!CanRecruit) throw new TunnelRuleException("Not now.");
        Me(targetId);
        if (traitors.Contains(targetId)) throw new TunnelRuleException("Already a traitor.");
        traitors.Add(targetId);
        recruitUsed = true;
        recruited = targetId;
    }

    private bool CanRecruit => !recruitUsed && Lantern == 1 && players.Length >= RecruitFrom && Stage == TunnelStage.Talk;

    /// <summary>In a mirror room, before the leader looks: the traitors guess whom the leader will check.</summary>
    public void Guess(string playerId, string targetId)
    {
        RequireTraitor(playerId);
        if (Kind != RoomKind.Mirror || mirrorTarget is not null) throw new TunnelRuleException("Not now.");
        if (traitors.Contains(Leader)) throw new TunnelRuleException("The leader is one of you.");
        Me(targetId);
        guess = targetId;
    }

    /// <summary>The leader of a mirror room secretly checks one other player's clue; first, before choosing a door.</summary>
    public void Check(string playerId, string targetId)
    {
        if (Stage != TunnelStage.Talk || Kind != RoomKind.Mirror || mirrorTarget is not null) throw new TunnelRuleException("Not now.");
        if (playerId != Leader) throw new TunnelRuleException("Only the leader uses the mirror.");
        if (targetId == playerId) throw new TunnelRuleException("Check someone else.");
        Me(targetId);
        mirrorTarget = targetId;
        mirrorBroke = guess == targetId;
    }

    /// <summary>The leader opens a door (0 left, 1 middle, 2 right).</summary>
    public void Choose(string playerId, int door)
    {
        if (Stage != TunnelStage.Talk) throw new TunnelRuleException("Not now.");
        if (playerId != Leader) throw new TunnelRuleException("Only the leader chooses.");
        if (door is < 0 or >= DoorCount) throw new TunnelRuleException("No such door.");
        if (Kind == RoomKind.Mirror && mirrorTarget is null) throw new TunnelRuleException("Use the mirror first.");
        Open(door);
    }

    /// <summary>A collapse room's time is up: the tunnel picks a door at random. Too early does nothing.</summary>
    public void TimeUp(DateTimeOffset now)
    {
        if (Stage == TunnelStage.Talk && Kind == RoomKind.Collapse && now >= deadline) Open(random.Next(DoorCount));
    }

    /// <summary>Host, after the reveal: the next room, the vote at the exit, or the end when the lantern went out.</summary>
    public void Next(DateTimeOffset now)
    {
        if (Stage != TunnelStage.Reveal) throw new TunnelRuleException("Not now.");
        if (Lantern == 0) Stage = TunnelStage.Ended;
        else if (Room >= settings.Rooms) Stage = TunnelStage.Vote;
        else NextRoom(now);
    }

    /// <summary>At the exit: who was a traitor? One vote each; when everyone has voted (or the host closes it), the end.</summary>
    public void Vote(string playerId, string targetId)
    {
        if (Stage != TunnelStage.Vote) throw new TunnelRuleException("Not the time to vote.");
        Me(playerId);
        Me(targetId);
        if (targetId == playerId) throw new TunnelRuleException("Vote for someone else.");
        votes[playerId] = targetId;
        if (votes.Count == players.Length) Stage = TunnelStage.Ended;
    }

    public void CloseVote()
    {
        if (Stage != TunnelStage.Vote) throw new TunnelRuleException("Not the time.");
        Stage = TunnelStage.Ended;
    }

    public void End() => Stage = TunnelStage.Ended;

    /// <summary>The player with the most votes; null for a tie or no votes.</summary>
    public string? Accused
    {
        get
        {
            var counts = votes.Values.GroupBy(v => v).Select(g => (Id: g.Key, Count: g.Count())).OrderByDescending(g => g.Count).ToList();
            return counts.Count == 0 || (counts.Count > 1 && counts[0].Count == counts[1].Count) ? null : counts[0].Id;
        }
    }

    /// <summary>The lantern went out, or the vote missed every traitor.</summary>
    public bool TraitorsWon => Lantern == 0 || Accused is not { } a || !traitors.Contains(a);

    private void Open(int door)
    {
        Chosen = door;
        if (doors[door] == DoorKind.Trap) Lantern--;
        else if (doors[door] == DoorKind.Gold) Gold++;
        history.Add(new TunnelRoom(Room, Kind, Leader, door, [.. doors]));
        Stage = TunnelStage.Reveal;
    }

    private void NextRoom(DateTimeOffset now)
    {
        Room++;
        pending = power;
        power = null;
        guess = mirrorTarget = null;
        mirrorBroke = false;
        recruited = null;
        Chosen = null;
        doors = Kind == RoomKind.ThreeTraps
            ? [.. new[] { DoorKind.Trap, DoorKind.Trap, DoorKind.Trap, DoorKind.Safe }.OrderBy(_ => random.Next())]
            : [.. new[] { DoorKind.Trap, DoorKind.Trap, DoorKind.Gold, DoorKind.Safe }.OrderBy(_ => random.Next())];
        Deal();
        deadline = now.AddSeconds(settings.CollapseSeconds);
        Stage = TunnelStage.Talk;
    }

    /// <summary>
    /// A few random players get a clue (nobody is told how many); the traitors' cut keeps one out, their poison makes
    /// one false, and in some rooms one explorer gets a false clue from the old map. A false clue always faces at least
    /// two true door clues, so the odd one out can be found, and the true door clues together always point to a safe
    /// door: the room is solvable for a group that trusts the right people. Now and then a holder gets a clue about
    /// the clues or about the people instead.
    /// </summary>
    private void Deal()
    {
        clues.Clear();
        falseClues.Clear();
        if (Kind == RoomKind.Dark) return;
        var cut = pending is { Kind: TraitorPower.Cut } c ? c.Target : null;
        var poisoned = pending is { Kind: TraitorPower.Poison } p ? p.Target : null;
        var count = Math.Clamp(ClueCount(players.Length) + random.Next(-1, 2), 1, players.Length - (cut is null ? 0 : 1));
        var pool = players.Select(x => x.Id).Where(id => id != cut).OrderBy(_ => random.Next()).ToList();
        if (poisoned is not null && pool.Remove(poisoned)) pool.Insert(0, poisoned);
        var holders = pool.Take(count).ToList();

        if (poisoned is not null && holders.Contains(poisoned)) falseClues.Add(poisoned);
        var honest = holders.Where(h => !falseClues.Contains(h) && !traitors.Contains(h)).ToList();
        var oldMap = holders.Count >= 3 && honest.Count > 0 && random.Next(10) < 4 ? honest[random.Next(honest.Count)] : null;
        if (oldMap is not null) falseClues.Add(oldMap);

        // At least two true door clues in every room: a false one is outnumbered, and the room takes combining clues.
        const int needed = MinTrueClues;
        int TrueCount() => holders.Count(h => !falseClues.Contains(h));
        var extra = pool.Skip(holders.Count).ToList();
        while (TrueCount() < needed && extra.Count > 0) { holders.Add(extra[0]); extra.RemoveAt(0); }
        if (TrueCount() < needed && oldMap is not null) falseClues.Remove(oldMap);

        // A clue about the clues, or about people, only when two true door clues are still left beside it.
        var trueOnes = holders.Where(h => !falseClues.Contains(h)).OrderBy(_ => random.Next()).ToList();
        var meta = trueOnes.Count >= needed + 1 && random.Next(10) < 4 ? trueOnes[0] : null;
        var people = Room >= 2 && trueOnes.Count(h => h != meta) >= needed + 1 && random.Next(10) < 4 ? trueOnes.First(h => h != meta) : null;

        // True door clues that find a safe door together but not one by one; one more holder when two can't.
        var doorHolders = trueOnes.Where(h => h != meta && h != people).ToList();
        var set = SolvableSet(doorHolders.Count);
        while (set is null && extra.Count > 0)
        {
            holders.Add(extra[0]);
            doorHolders.Add(extra[0]);
            extra.RemoveAt(0);
            set = SolvableSet(doorHolders.Count);
        }
        set ??= [.. DoorClues().Where(Holds).OrderBy(_ => random.Next()).Take(doorHolders.Count)];
        for (var i = 0; i < doorHolders.Count; i++) clues[doorHolders[i]] = set[i];
        var used = new HashSet<Clue>(set);
        foreach (var h in falseClues) clues[h] = DoorClue(false, used);
        if (people is not null && PeopleClue(people, holders) is { } pc) clues[people] = pc;
        else if (people is not null) clues[people] = DoorClue(true, used);
        if (meta is not null) clues[meta] = MetaClue(holders);
    }

    /// <summary>The fewest true door clues a room deals: one is never enough to find a safe door.</summary>
    public const int MinTrueClues = 2;

    /// <summary><paramref name="count"/> different true door clues that point to a safe door together, while none
    /// does alone; null when a few hundred draws find none.</summary>
    private List<Clue>? SolvableSet(int count)
    {
        var options = DoorClues().Where(Holds).ToList();
        if (count < 2 || options.Count < count) return null;
        for (var attempt = 0; attempt < 300; attempt++)
        {
            var pick = options.OrderBy(_ => random.Next()).Take(count).ToList();
            if (PointsToSafeDoor(pick) && pick.All(c => !PointsToSafeDoor([c]))) return pick;
        }
        return null;
    }

    /// <summary>Whether some door is never the trap in any layout these door clues allow.</summary>
    public bool PointsToSafeDoor(IEnumerable<Clue> doorClues)
    {
        var fits = Layouts().Where(l => doorClues.All(c => Holds(c, l))).ToList();
        return Enumerable.Range(0, DoorCount).Any(d => fits.All(l => l[d] != DoorKind.Trap));
    }

    /// <summary>Every way this room's doors could be laid out: two traps, the gold and a safe door, or three traps.</summary>
    public IEnumerable<DoorKind[]> Layouts()
    {
        if (Kind == RoomKind.ThreeTraps)
        {
            for (var safe = 0; safe < DoorCount; safe++)
                yield return [.. Enumerable.Range(0, DoorCount).Select(d => d == safe ? DoorKind.Safe : DoorKind.Trap)];
            yield break;
        }
        for (var gold = 0; gold < DoorCount; gold++)
            for (var safe = 0; safe < DoorCount; safe++)
                if (safe != gold)
                    yield return [.. Enumerable.Range(0, DoorCount).Select(d => d == gold ? DoorKind.Gold : d == safe ? DoorKind.Safe : DoorKind.Trap)];
    }

    private Clue DoorClue(bool truth, HashSet<Clue> used)
    {
        var options = DoorClues().Where(c => Holds(c) == truth && !used.Contains(c)).ToList();
        if (options.Count == 0) options = [.. DoorClues().Where(c => Holds(c) == truth)];
        var clue = options[random.Next(options.Count)];
        used.Add(clue);
        return clue;
    }

    /// <summary>
    /// Every door clue that fits this room. None names a safe door outright (no "door 3 is not a trap"): each leaves
    /// at least two doors that could hide a trap, so finding a safe one always takes two clues or more.
    /// </summary>
    public IEnumerable<Clue> DoorClues()
    {
        var pairs = Enumerable.Range(0, DoorCount).SelectMany(a => Enumerable.Range(a + 1, DoorCount - a - 1).Select(b => (a, b))).ToList();
        if (Kind == RoomKind.ThreeTraps)
        {
            for (var d = 0; d < DoorCount; d++) yield return new Clue(ClueKind.IsTrap, d);
            foreach (var (a, b) in pairs) yield return new Clue(ClueKind.OneTrapAmong, a, b);
            foreach (var k in new[] { ClueKind.SafeAtEnd, ClueKind.SafeInMiddle, ClueKind.SafeLeftHalf, ClueKind.SafeRightHalf })
                yield return new Clue(k);
            yield break;
        }
        for (var d = 0; d < DoorCount; d++) yield return new Clue(ClueKind.NotGold, d);
        foreach (var (a, b) in pairs)
        {
            yield return new Clue(ClueKind.OneTrapAmong, a, b);
            yield return new Clue(ClueKind.NotBothTraps, a, b);
        }
        foreach (var k in new[] { ClueKind.TrapsAdjacent, ClueKind.TrapsApart, ClueKind.OneTrapEachHalf, ClueKind.TrapsSameHalf,
            ClueKind.GoldNextToTrap, ClueKind.GoldNotNextToTrap, ClueKind.EndsHaveTrap })
            yield return new Clue(k);
    }

    /// <summary>Whether a door clue is true in this room.</summary>
    public bool Holds(Clue clue) => Holds(clue, doors);

    public static bool Holds(Clue clue, IReadOnlyList<DoorKind> layout)
    {
        var traps = Enumerable.Range(0, layout.Count).Where(d => layout[d] == DoorKind.Trap).ToList();
        var gold = layout.ToList().IndexOf(DoorKind.Gold);
        var safe = layout.ToList().IndexOf(DoorKind.Safe);
        var nextToGold = gold >= 0 && traps.Any(t => Math.Abs(t - gold) == 1);
        var leftHalf = traps.Count(t => t < layout.Count / 2);
        bool Trap(int d) => layout[d] == DoorKind.Trap;
        return clue.Kind switch
        {
            ClueKind.NotGold => layout[clue.A] != DoorKind.Gold,
            ClueKind.OneTrapAmong => Trap(clue.A) != Trap(clue.B),
            ClueKind.NotBothTraps => !(Trap(clue.A) && Trap(clue.B)),
            ClueKind.TrapsAdjacent => traps.Count == 2 && traps[1] - traps[0] == 1,
            ClueKind.TrapsApart => traps.Count == 2 && traps[1] - traps[0] > 1,
            ClueKind.OneTrapEachHalf => traps.Count == 2 && leftHalf == 1,
            ClueKind.TrapsSameHalf => traps.Count == 2 && leftHalf != 1,
            ClueKind.GoldNextToTrap => gold >= 0 && nextToGold,
            ClueKind.GoldNotNextToTrap => gold >= 0 && !nextToGold,
            ClueKind.EndsHaveTrap => Trap(0) || Trap(layout.Count - 1),
            ClueKind.IsTrap => Trap(clue.A),
            ClueKind.SafeAtEnd => safe == 0 || safe == layout.Count - 1,
            ClueKind.SafeInMiddle => safe > 0 && safe < layout.Count - 1,
            ClueKind.SafeLeftHalf => safe < layout.Count / 2,
            ClueKind.SafeRightHalf => safe >= layout.Count / 2,
            _ => true,
        };
    }

    private Clue MetaClue(List<string> holders)
    {
        // "Nobody has a clue about door 2" only when every clue names its doors (none speaks of all of them).
        var named = new[] { ClueKind.NotGold, ClueKind.IsTrap, ClueKind.OneTrapAmong, ClueKind.NotBothTraps };
        var aboutDoors = clues.Values.Where(c => named.Contains(c.Kind))
            .SelectMany(c => c.Kind is ClueKind.OneTrapAmong or ClueKind.NotBothTraps ? [c.A, c.B] : new[] { c.A }).ToHashSet();
        var untouched = Enumerable.Range(0, DoorCount).Where(d => !aboutDoors.Contains(d)).ToList();
        return random.Next(3) switch
        {
            0 => new Clue(ClueKind.Count, holders.Count),
            1 when untouched.Count > 0 && clues.Values.All(c => named.Contains(c.Kind)) =>
                new Clue(ClueKind.NobodyAbout, untouched[random.Next(untouched.Count)]),
            _ => new Clue(falseClues.Count > 0 ? ClueKind.OneWrong : ClueKind.AllTrue),
        };
    }

    /// <summary>A true clue about someone else: they hold a real clue, they hold none, they're not a traitor, or late in
    /// the game one of two is.</summary>
    private Clue? PeopleClue(string holder, List<string> holders)
    {
        var others = players.Select(x => x.Id).Where(id => id != holder).ToList();
        var options = new List<Clue>();
        foreach (var id in others.Where(id => holders.Contains(id) && !falseClues.Contains(id))) options.Add(new Clue(ClueKind.HasClue, P: id));
        foreach (var id in others.Where(id => !holders.Contains(id))) options.Add(new Clue(ClueKind.NoClue, P: id));
        if (Room >= 3)
            foreach (var id in others.Where(id => !traitors.Contains(id))) options.Add(new Clue(ClueKind.NotTraitor, P: id));
        if (Room >= settings.Rooms - 2 && others.FirstOrDefault(traitors.Contains) is { } t && others.FirstOrDefault(id => !traitors.Contains(id)) is { } e)
            options.Add(random.Next(2) == 0 ? new Clue(ClueKind.OneOfTwo, P: t, Q: e) : new Clue(ClueKind.OneOfTwo, P: e, Q: t));
        return options.Count == 0 ? null : options[random.Next(options.Count)];
    }

    /// <summary>What the mirror shows about a player's clue this room.</summary>
    public MirrorSeen Seen(string playerId) =>
        !clues.ContainsKey(playerId) ? Engine.MirrorSeen.None : falseClues.Contains(playerId) ? Engine.MirrorSeen.False : Engine.MirrorSeen.Real;

    private void RequireTraitor(string playerId)
    {
        if (Stage != TunnelStage.Talk) throw new TunnelRuleException("Not now.");
        if (!traitors.Contains(playerId)) throw new TunnelRuleException("Only the traitors can do that.");
    }

    private Player Me(string playerId) =>
        players.FirstOrDefault(p => p.Id == playerId) ?? throw new TunnelRuleException("Not a player in this game.");

    public TunnelView ForPlayer(string playerId, DateTimeOffset now)
    {
        var traitor = traitors.Contains(playerId);
        var ended = Stage == TunnelStage.Ended;
        var leader = playerId == Leader;
        return new(
            Stage,
            Room,
            settings.Rooms,
            Kind,
            Lantern,
            Gold,
            Leader,
            traitor,
            traitor || ended ? [.. traitors] : [],
            Stage is TunnelStage.Talk or TunnelStage.Reveal ? clues.GetValueOrDefault(playerId) : null,
            (traitor && Stage == TunnelStage.Talk) || Stage == TunnelStage.Reveal ? [.. doors] : [],
            Stage == TunnelStage.Reveal ? Chosen : null,
            Stage is TunnelStage.Talk or TunnelStage.Reveal ? mirrorTarget : null,
            mirrorBroke,
            leader && mirrorTarget is not null && !mirrorBroke ? Seen(mirrorTarget) : null,
            traitor ? guess : null,
            traitor ? power : null,
            traitor ? cutsLeft : 0,
            traitor ? poisonsLeft : 0,
            traitor && CanRecruit,
            recruited == playerId,
            Stage == TunnelStage.Talk && Kind == RoomKind.Collapse ? Math.Max(0, (int)Math.Ceiling((deadline - now).TotalSeconds)) : null,
            [.. ready],
            [.. votes.Keys],
            votes.GetValueOrDefault(playerId),
            ended ? votes.ToImmutableDictionary() : ImmutableDictionary<string, string>.Empty,
            ended ? Accused : null,
            ended ? TraitorsWon : null,
            [.. Enumerable.Reverse(history)]);
    }
}
