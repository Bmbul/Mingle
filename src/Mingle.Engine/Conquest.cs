using System.Collections.Immutable;

namespace Mingle.Engine;

public enum ConquestStage { Orders, Reveal, Ended }

/// <summary>One castle on the map: where it is drawn (in the map's own units), its stars and the roads out of it.</summary>
public sealed record ConquestLandInfo(int Id, int Region, double X, double Y, int Stars, ImmutableArray<int> Roads);

/// <summary>A map: its castles, and the armies a whole region adds each round.</summary>
public sealed record ConquestMap(string Id, ImmutableArray<int> RegionBonus, ImmutableArray<ConquestLandInfo> Lands)
{
    public bool Joined(int a, int b) => Lands[a].Roads.Contains(b);
}

/// <summary>
/// The maps of «Նվաճում». The first, "world", is an invented land of 21 castles in 6 regions; the others are drawn from
/// history (ConquestMaps.cs, made by a script). Holding a whole region gives its bonus every round.
/// </summary>
public static partial class ConquestBoard
{
    public const string WorldId = "world";

    /// <summary>Armies a whole region adds each round on the world map: north, forest, mountains, plains, desert, islands.</summary>
    public static readonly ImmutableArray<int> RegionBonus = [2, 3, 3, 3, 3, 2];

    // Neighbours share a border; rivers and mountain ridges (drawn in ConquestShapes) close some borders.
    private static readonly (int Region, int X, int Y, int Stars, int[] Roads)[] Raw =
    [
        (0, 20, 12, 1, [1, 3, 4]),        // 0 north
        (0, 50, 8, 2, [0, 2, 4, 7]),         // 1
        (0, 80, 14, 1, [1, 7, 10]),          // 2
        (1, 12, 38, 0, [0, 4, 5, 6]),        // 3 forest
        (1, 32, 34, 1, [0, 1, 3, 6]),     // 4
        (1, 14, 62, 0, [3, 6]),       // 5
        (1, 34, 58, 1, [3, 4, 5, 7, 9, 15]),    // 6
        (2, 56, 40, 3, [1, 2, 6, 8]),    // 7 mountains
        (2, 66, 62, 2, [7, 9, 10, 11]),   // 8
        (2, 50, 78, 2, [6, 8, 12, 13, 15]),   // 9
        (3, 84, 36, 1, [2, 8, 11]),       // 10 plains
        (3, 90, 60, 0, [8, 10]),      // 11
        (3, 82, 84, 1, [9, 13, 19]),  // 12
        (3, 64, 100, 0, [9, 12, 15, 17, 18, 19]),     // 13
        (4, 16, 88, 0, [15, 16]),      // 14 desert
        (4, 36, 92, 1, [6, 9, 13, 14, 16, 17]),   // 15
        (4, 14, 114, 2, [14, 15, 17]),        // 16
        (4, 36, 118, 0, [13, 15, 16, 18]),    // 17
        (5, 62, 124, 1, [13, 17, 19, 20]),// 18 islands
        (5, 86, 118, 0, [12, 13, 18, 20]),    // 19
        (5, 76, 142, 3, [18, 19]),        // 20
    ];

    public static readonly ImmutableArray<ConquestLandInfo> Lands =
        [.. Raw.Select((l, i) => new ConquestLandInfo(i, l.Region, l.X, l.Y, l.Stars, [.. l.Roads]))];

    public static bool Joined(int a, int b) => Lands[a].Roads.Contains(b);

    public static readonly ConquestMap World = new(WorldId, RegionBonus, Lands);

    /// <summary>Every map by id, the world first.</summary>
    public static readonly ImmutableArray<ConquestMap> Maps = [World, .. Drawn];

    /// <summary>A map by id; an unknown id is the world.</summary>
    public static ConquestMap Get(string? id) => Maps.FirstOrDefault(m => m.Id == id) ?? World;
}

/// <param name="Rounds">Rounds in a game.</param>
/// <param name="Seconds">Time to give orders each round.</param>
/// <param name="StartArmies">Armies on every castle at the start.</param>
/// <param name="MinArmies">New armies a round, at the least (otherwise castles ÷ 3).</param>
/// <param name="Star1">The defender's bonus, in percent, in a castle of 1 star; then 2 and 3 stars.</param>
/// <param name="General">The bonus, in percent, of the side its general fights with.</param>
/// <param name="GeneralCost">Armies a new general costs.</param>
/// <param name="Map">Which map (<see cref="ConquestBoard.Maps"/>).</param>
public sealed record ConquestSettings(int Rounds = 8, int Seconds = 90, int StartArmies = 3, int MinArmies = 3,
    int Star1 = 25, int Star2 = 40, int Star3 = 50, int General = 25, int GeneralCost = 5, string Map = ConquestBoard.WorldId)
{
    public int StarBonus(int stars) => stars switch { 1 => Star1, 2 => Star2, 3 => Star3, _ => 0 };
}

/// <summary>Send <paramref name="Armies"/> from one of your castles down a road: to your own castle they move, to another they attack.</summary>
public sealed record ConquestMove(int From, int To, int Armies, bool General = false);

/// <summary>Someone's move, as everyone sees it in the reveal.</summary>
public sealed record ConquestSent(string Player, ConquestMove Move);

/// <summary>A player's round: new armies put on castles (castle id → armies), a new general and where, and the moves.</summary>
public sealed record ConquestOrders(ImmutableDictionary<int, int> Place, int? NewGeneral, ImmutableArray<ConquestMove> Moves);

/// <summary>A castle now: its owner (null: nobody's), armies and whether its owner's general is there.</summary>
public sealed record ConquestLand(string? Owner, int Armies, bool General);

/// <summary>
/// One battle of the round that was just shown. <paramref name="Attack"/> and <paramref name="Defend"/> are strengths
/// (armies × (100 + bonuses)), so a reader sees why it ended so. <paramref name="Left"/> is what the winner kept.
/// </summary>
public sealed record ConquestBattle(int Land, string Attacker, string? Defender, int AttackArmies, int DefendArmies,
    int Attack, int Defend, bool AttackerGeneral, bool DefenderGeneral, bool Won, int Left);

/// <param name="Seats">The players in seat order; a player's colour is their seat.</param>
/// <param name="Out">Players who lost their last castle.</param>
/// <param name="Armies">My new armies this round.</param>
/// <param name="HasGeneral">Whether I have a general.</param>
/// <param name="Mine">My orders this round, once sent.</param>
/// <param name="Moves">In the reveal: everyone's moves of the round, to draw.</param>
/// <param name="SecondsLeft">To give orders, when this view was made.</param>
/// <param name="Winners">At the end: the most castles (then armies).</param>
/// <param name="Map">The map's id.</param>
public sealed record ConquestView(
    ConquestStage Stage,
    int Round,
    int Rounds,
    ImmutableArray<ConquestLand> Lands,
    ImmutableArray<string> Seats,
    ImmutableArray<string> Out,
    int Armies,
    bool HasGeneral,
    ConquestOrders? Mine,
    ImmutableArray<string> ReadyIds,
    ImmutableArray<ConquestSent> Moves,
    ImmutableArray<ConquestBattle> Battles,
    int SecondsLeft,
    ImmutableArray<string> Winners,
    string Map = ConquestBoard.WorldId);

public sealed class ConquestRuleException(string message) : Exception(message);

/// <summary>
/// «Նվաճում» (Conquest): Risk without dice. Every round all players at once put their new armies on their castles and
/// send armies down roads; then every order shows and the battles are settled. The stronger side wins: armies ×
/// (1 + bonuses), where a defender gets its castle's star bonus and either side its general's. A tie goes to the
/// defender; the loser loses everything there, the winner keeps armies × (1 − loser ÷ winner), rounded up. A general
/// on a castle that falls is gone; a player without one may make one. After the last round the most castles wins.
/// Not thread-safe: a room calls it under its lock.
/// </summary>
public sealed class ConquestGame : IPlaysCards
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 6;

    private readonly ImmutableArray<Player> players;
    private readonly ConquestSettings settings;
    private readonly ConquestMap board;
    private readonly Random random;
    private readonly ConquestLand[] lands;
    private readonly HashSet<string> generals = []; // players who have one (its castle is in lands)
    private readonly Dictionary<string, ConquestOrders> orders = [];
    private readonly Dictionary<string, int> armies = [];
    private ImmutableArray<ConquestSent> lastMoves = [];
    private ImmutableArray<ConquestBattle> lastBattles = [];
    private DateTimeOffset deadline;

    public ConquestStage Stage { get; private set; } = ConquestStage.Orders;
    public int Round { get; private set; }
    public IReadOnlyList<ConquestLand> Lands => lands;
    public IEnumerable<string> PlayedCardIds => [];

    /// <param name="start">A board to start from instead of the random split (for tests).</param>
    public ConquestGame(IEnumerable<Player> players, ConquestSettings settings, int seed, DateTimeOffset now, IReadOnlyList<ConquestLand>? start = null)
    {
        this.players = [.. players];
        if (this.players.Length is < MinPlayers or > MaxPlayers) throw new ConquestRuleException($"{MinPlayers} to {MaxPlayers} players.");
        if (settings.Rounds is < 2 or > 30) throw new ConquestRuleException("2 to 30 rounds.");
        this.settings = settings;
        board = ConquestBoard.Get(settings.Map);
        random = new Random(seed);
        if (start is not null)
        {
            if (start.Count != board.Lands.Length) throw new ConquestRuleException("A board has every castle.");
            lands = [.. start];
            foreach (var l in lands.Where(l => l.General && l.Owner is not null)) generals.Add(l.Owner!);
            StartRound(now);
            return;
        }
        // Castles split evenly at random; the rest stay nobody's with the same armies.
        var order = board.Lands.Select(l => l.Id).OrderBy(_ => random.Next()).ToList();
        var each = order.Count / this.players.Length;
        lands = new ConquestLand[order.Count];
        for (var i = 0; i < order.Count; i++)
            lands[order[i]] = new(i < each * this.players.Length ? this.players[i % this.players.Length].Id : null, settings.StartArmies, false);
        foreach (var p in this.players)
        {
            var home = Owned(p.Id).OrderBy(_ => random.Next()).First();
            lands[home] = lands[home] with { General = true };
            generals.Add(p.Id);
        }
        StartRound(now);
    }

    public bool IsOut(string playerId) => !lands.Any(l => l.Owner == playerId);

    /// <summary>New armies a round: castles ÷ 3, at least <see cref="ConquestSettings.MinArmies"/>, plus every whole region.</summary>
    public int ArmiesFor(string playerId)
    {
        var own = Owned(playerId).ToList();
        var regions = board.RegionBonus.Select((bonus, r) => board.Lands.Where(l => l.Region == r).All(l => lands[l.Id].Owner == playerId) ? bonus : 0).Sum();
        return Math.Max(settings.MinArmies, own.Count / 3) + regions;
    }

    /// <summary>A player's orders for this round; once everyone still in has sent theirs, the round is settled.</summary>
    public void Send(string playerId, ConquestOrders mine, DateTimeOffset now)
    {
        if (Stage != ConquestStage.Orders) throw new ConquestRuleException("Not the time for orders.");
        Me(playerId);
        if (IsOut(playerId)) throw new ConquestRuleException("You have no castles left.");
        mine = new(mine.Place ?? throw new ConquestRuleException("No new armies."), mine.NewGeneral, mine.Moves.IsDefault ? [] : mine.Moves);
        if (mine.Moves.Any(m => m is null)) throw new ConquestRuleException("An empty move.");
        Check(playerId, mine);
        orders[playerId] = mine;
        if (Alive().All(orders.ContainsKey)) Settle(now);
    }

    /// <summary>Time is up: whoever hasn't sent orders keeps their castles and puts the new armies where their general is.</summary>
    public void TimeUp(DateTimeOffset now)
    {
        if (Stage != ConquestStage.Orders || now < deadline.AddSeconds(-1)) return;
        Settle(now);
    }

    /// <summary>Everyone has seen what happened: the next round, or the end after the last.</summary>
    public void Next(DateTimeOffset now)
    {
        if (Stage != ConquestStage.Reveal) throw new ConquestRuleException("Not the time for that.");
        var owners = lands.Select(l => l.Owner).Distinct().ToList();
        if (Round >= settings.Rounds || owners.Count == 1 && owners[0] is not null || Alive().Count() <= 1) { Stage = ConquestStage.Ended; return; }
        StartRound(now);
    }

    public void End() => Stage = ConquestStage.Ended;

    /// <summary>The most castles, then the most armies; a tie shares the win.</summary>
    public ImmutableArray<string> Winners
    {
        get
        {
            var score = players.Select(p => (p.Id, Castles: Owned(p.Id).Count(), Armies: Owned(p.Id).Sum(i => lands[i].Armies))).ToList();
            var best = score.Max(s => (s.Castles, s.Armies));
            return [.. score.Where(s => (s.Castles, s.Armies) == best && s.Castles > 0).Select(s => s.Id)];
        }
    }

    private void StartRound(DateTimeOffset now)
    {
        Round++;
        orders.Clear();
        armies.Clear();
        foreach (var p in Alive()) armies[p] = ArmiesFor(p);
        deadline = now.AddSeconds(settings.Seconds);
        Stage = ConquestStage.Orders;
    }

    private void Check(string playerId, ConquestOrders o)
    {
        var have = armies[playerId];
        if (o.NewGeneral is { } g)
        {
            if (generals.Contains(playerId)) throw new ConquestRuleException("You already have a general.");
            if (Land(g).Owner != playerId) throw new ConquestRuleException("A general goes on your own castle.");
            have -= settings.GeneralCost;
            if (have < 0) throw new ConquestRuleException("Not enough armies for a general.");
        }
        if (o.Place.Any(p => p.Value < 0 || Land(p.Key).Owner != playerId)) throw new ConquestRuleException("New armies go on your own castles.");
        if (o.Place.Values.Sum() != have) throw new ConquestRuleException($"Put all {have} new armies on your castles.");
        var generalAt = o.NewGeneral ?? (generals.Contains(playerId) ? Array.FindIndex(lands, l => l.Owner == playerId && l.General) : -1);
        if (o.Moves.Count(m => m.General) > 1) throw new ConquestRuleException("One general, one move.");
        foreach (var from in o.Moves.GroupBy(m => m.From))
        {
            var land = Land(from.Key);
            if (land.Owner != playerId) throw new ConquestRuleException("Armies leave from your own castles.");
            if (from.Any(m => m.Armies < 1 || !board.Joined(m.From, m.To))) throw new ConquestRuleException("Along a road, one army at least.");
            if (from.Sum(m => m.Armies) > land.Armies + o.Place.GetValueOrDefault(from.Key) - 1) throw new ConquestRuleException("One army stays in every castle.");
            if (from.Any(m => m.General) && from.Key != generalAt) throw new ConquestRuleException("The general isn't there.");
        }
    }

    private void Settle(DateTimeOffset now)
    {
        // Who didn't answer: everything on the general's castle (or any), no moves.
        foreach (var p in Alive().Where(p => !orders.ContainsKey(p)))
        {
            var at = Array.FindIndex(lands, l => l.Owner == p && l.General) is var g and >= 0 ? g : Owned(p).First();
            orders[p] = new(ImmutableDictionary<int, int>.Empty.Add(at, armies[p]), null, []);
        }
        foreach (var (p, o) in orders)
        {
            foreach (var (land, n) in o.Place) lands[land] = lands[land] with { Armies = lands[land].Armies + n };
            if (o.NewGeneral is { } g) { lands[g] = lands[g] with { General = true }; generals.Add(p); }
        }
        // Everyone leaves at once: armies out on a road don't defend.
        var moves = orders.SelectMany(o => o.Value.Moves.Select(m => (Player: o.Key, Move: m))).ToList();
        foreach (var (_, m) in moves)
            lands[m.From] = lands[m.From] with { Armies = lands[m.From].Armies - m.Armies, General = lands[m.From].General && !m.General };
        lastMoves = [.. moves.Select(m => new ConquestSent(m.Player, m.Move))];
        // Moves between one's own castles arrive first and help defend.
        foreach (var (p, m) in moves.Where(x => lands[x.Move.To].Owner == x.Player))
            lands[m.To] = lands[m.To] with { Armies = lands[m.To].Armies + m.Armies, General = lands[m.To].General || m.General };
        var attacks = moves.Where(x => lands[x.Move.To].Owner != x.Player).ToList();
        var back = new List<(string Player, ConquestMove Move)>();
        var battles = new List<ConquestBattle>();
        foreach (var target in attacks.GroupBy(a => a.Move.To).OrderBy(g => g.Key))
        {
            var sides = target.GroupBy(a => a.Player)
                .Select(s => (Player: s.Key, Armies: s.Sum(a => a.Move.Armies), General: s.Any(a => a.Move.General), Moves: s.ToList()))
                .Select(s => (s.Player, s.Armies, s.General, s.Moves, Strength: s.Armies * (100 + (s.General ? settings.General : 0))))
                .OrderByDescending(s => s.Strength).ToList();
            // Two attackers on one castle: the stronger one fights, the others turn back; equals all turn back.
            if (sides.Count > 1)
            {
                back.AddRange(sides.Skip(1).SelectMany(s => s.Moves));
                if (sides[1].Strength == sides[0].Strength) { back.AddRange(sides[0].Moves); continue; }
            }
            var a = sides[0];
            var def = lands[target.Key];
            var star = settings.StarBonus(board.Lands[target.Key].Stars);
            var defend = def.Armies * (100 + star + (def.General ? settings.General : 0));
            var won = a.Strength > defend;
            var left = won ? Keep(a.Armies, a.Strength, defend) : Keep(def.Armies, defend, a.Strength);
            battles.Add(new(target.Key, a.Player, def.Owner, a.Armies, def.Armies, a.Strength, defend, a.General, def.General, won, left));
            if (won)
            {
                if (def.General && def.Owner is { } lost) generals.Remove(lost);
                lands[target.Key] = new(a.Player, left, a.General);
            }
            else
            {
                if (a.General) generals.Remove(a.Player);
                lands[target.Key] = def with { Armies = left };
            }
        }
        // Turned back: home, if home is still theirs.
        foreach (var (p, m) in back)
        {
            if (lands[m.From].Owner == p) lands[m.From] = lands[m.From] with { Armies = lands[m.From].Armies + m.Armies, General = lands[m.From].General || m.General };
            else if (m.General) generals.Remove(p);
        }
        foreach (var p in players.Where(p => IsOut(p.Id))) generals.Remove(p.Id);
        lastBattles = [.. battles];
        Stage = ConquestStage.Reveal;
    }

    /// <summary>The winner keeps armies × (1 − loser ÷ winner), rounded up, so always one at least.</summary>
    private static int Keep(int armies, int strength, int against) =>
        strength <= 0 ? Math.Max(armies, 1) : Math.Max(1, (int)Math.Ceiling(armies * (strength - against) / (double)strength));

    private IEnumerable<int> Owned(string playerId) => Enumerable.Range(0, lands.Length).Where(i => lands[i].Owner == playerId);
    private IEnumerable<string> Alive() => players.Select(p => p.Id).Where(p => !IsOut(p));

    private ConquestLand Land(int id) =>
        id >= 0 && id < lands.Length ? lands[id] : throw new ConquestRuleException("No such castle.");

    private Player Me(string playerId) =>
        players.FirstOrDefault(p => p.Id == playerId) ?? throw new ConquestRuleException("Not a player in this game.");

    public ConquestView ForPlayer(string playerId, DateTimeOffset now) => new(
        Stage,
        Round,
        settings.Rounds,
        [.. lands],
        [.. players.Select(p => p.Id)],
        [.. players.Select(p => p.Id).Where(IsOut)],
        armies.GetValueOrDefault(playerId),
        generals.Contains(playerId),
        orders.GetValueOrDefault(playerId),
        Stage == ConquestStage.Orders ? [.. orders.Keys] : [],
        Stage == ConquestStage.Orders ? [] : lastMoves,
        Stage == ConquestStage.Orders ? [] : lastBattles,
        Stage == ConquestStage.Orders ? Math.Max(0, (int)Math.Ceiling((deadline - now).TotalSeconds)) : 0,
        Stage == ConquestStage.Ended ? Winners : [],
        board.Id);
}
