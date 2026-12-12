using System.Collections.Immutable;

namespace Mingle.Engine;

public enum MapStage { Teams, Choosing, Answering, Result, Ended }

/// <summary>How a turn went: took the district, the defender kept it, missed an empty one, both teams were right and
/// another pair follows, laid siege, broke a siege, or took a capital (its team turns rebel).</summary>
public enum MapOutcome { Took, Kept, Missed, Again, Besieged, Broke, CapitalFell }

/// <summary>What a team does with its turn: take an empty district, attack someone's, besiege it, break a siege on its
/// own district, or attack a capital.</summary>
public enum MapMove { Take, Attack, Siege, Break, Capital }

/// <summary>Something that happened: a siege won, a district cut off from its capital, a team that lost its capital
/// starting over as rebels from a new one, or a team out (no free district left to start over in).</summary>
public enum MapEventKind { SiegeWon, CutOff, Rebels, Out }

public sealed record MapEvent(MapEventKind Kind, int Team, string? District);

/// <param name="TurnsPerTeam">How many turns each team gets before the game ends.</param>
/// <param name="Board">Which map: see <see cref="MapBoards"/>.</param>
/// <param name="Seconds">Time to answer a question.</param>
/// <param name="Advanced">Capitals, sieges, capital duels and cut-off land; off, the classic game. Regions count in both.</param>
public sealed record MapSettings(int TurnsPerTeam = 6, string Board = "yerevan", bool Advanced = false, int Seconds = MapGame.AnswerSeconds);

/// <summary>A district: <paramref name="Owner"/> is a team index, null while nobody holds it.</summary>
public sealed record MapDistrict(string Id, int Value, int? Owner);

/// <param name="Capital">The team's capital (worth double; lose it and the team is out).</param>
/// <param name="Out">The team lost its capital.</param>
public sealed record MapTeam(int Index, ImmutableArray<string> PlayerIds, int Points, string? Capital = null, bool Out = false);

/// <summary>A siege: <paramref name="By"/> takes <paramref name="District"/> unless its owner breaks the siege within
/// <paramref name="TurnsLeft"/> of their turns.</summary>
public sealed record MapSiege(string District, int By, int TurnsLeft);

/// <summary>A teammate's pick, shown to their own team (to everyone once the answers are out).</summary>
public sealed record MapVote(string PlayerId, int Option);

/// <summary>One team's question this turn.</summary>
/// <param name="Votes">The team's picks so far: their own team sees them live, the others after the reveal.</param>
/// <param name="TeamAnswer">After the reveal: what most of the team picked, null for a tie or no answer.</param>
/// <param name="Correct">After the reveal: the right option.</param>
public sealed record MapQuestion(int Team, string Text, ImmutableArray<string> Options, ImmutableArray<MapVote> Votes,
    ImmutableArray<string> AnsweredIds, int? TeamAnswer, int? Correct);

/// <param name="Board">The map's id, for drawing it.</param>
/// <param name="MyTeam">The viewer's team, null before the teams are made.</param>
/// <param name="Choosable">Districts the team whose turn it is may pick.</param>
/// <param name="Pair">In a battle: which pair of questions this is (1 to <see cref="MapGame.MaxPairs"/>).</param>
/// <param name="SecondsLeft">While answering: seconds left when this view was made.</param>
public sealed record MapView(
    string Board,
    MapStage Stage,
    int Turn,
    int Turns,
    ImmutableArray<MapTeam> Teams,
    int? MyTeam,
    ImmutableArray<MapDistrict> Districts,
    int TurnTeam,
    ImmutableArray<string> Choosable,
    string? Target,
    int? Defender,
    int Pair,
    ImmutableArray<MapQuestion> Questions,
    int? MyPick,
    int? SecondsLeft,
    MapOutcome? Outcome,
    ImmutableArray<int> WinnerTeams,
    MapMove? Move = null,
    ImmutableArray<MapSiege> Sieges = default,
    int AttackerWrong = 0,
    int DefenderWrong = 0,
    ImmutableArray<MapEvent> Events = default,
    bool Advanced = false,
    bool CanSiege = false);

public sealed class MapRuleException(string message) : Exception(message);

/// <summary>
/// «Գրավիր քարտեզը» (Capture the map): 2–4 teams fight over a map's districts. Each team starts in
/// its capital (worth double); on its turn a team goes for a district next to its land. An empty one is taken with one
/// right answer. Someone else's is a battle: each side gets its own question (everyone is in one room); attacker right
/// and defender wrong takes it, a wrong attacker loses, both right brings another pair, and after
/// <see cref="MaxPairs"/> such pairs the defender keeps it. The classic game stops there; the advanced one adds more.
/// A team may lay siege instead (a right answer starts it; one at a time, then a turn's rest): unless the owner breaks
/// it (a battle) within <see cref="SiegeTurns"/> of their turns, the district changes hands. A capital is attacked in a
/// duel of up to <see cref="CapitalPairs"/> pairs: the first side with <see cref="CapitalWrong"/> wrong answers loses,
/// and a team whose capital falls starts over as rebels from one free district. Districts cut off from their team's
/// capital become no-one's, and holding a whole region (<see cref="MapRegion"/>) adds its bonus. Every player taps an
/// answer; the team's answer is what most of them picked, a tie counts as wrong. The most points after every team's
/// turns wins. Not thread-safe: a room calls it under its lock.
/// </summary>
public sealed class MapGame : IPlaysCards
{
    public const int MinPlayers = 2;
    public const int MaxTeams = Teams.Max;
    public const int MaxPairs = 3;
    public const int AnswerSeconds = 20;

    public const int SiegeTurns = 2;
    public const int CapitalPairs = 5;
    public const int CapitalWrong = 2;

    private sealed class Ask(int team, Card card, int[] order)
    {
        public int Team { get; } = team;
        public Card Card { get; } = card;
        /// <summary>Shown option i is the card's option order[i]; the card's option 0 is the right one.</summary>
        public int[] Order { get; } = order;
        public readonly Dictionary<string, int> Votes = [];
        public int Correct => Array.IndexOf(Order, 0);
    }

    private readonly ImmutableArray<Player> players;
    private readonly MapSettings settings;
    private readonly ImmutableArray<Card> cards;
    private readonly Random random;
    private readonly MapBoard board;
    private readonly Dictionary<string, int?> owners;
    private readonly Dictionary<string, MapSiege> sieges = [];
    private readonly HashSet<int> outTeams = [];
    /// <summary>Own turns a team must wait before its next siege.</summary>
    private int[] siegeRest = [];
    private string[] capitals = [];
    private List<MapEvent> events = [];
    private int attackerWrong, defenderWrong;
    private List<List<string>> teams = [];
    /// <summary>Cards already asked, in order; once all are used, they start over.</summary>
    private readonly List<int> asked = [];
    private List<Ask> asks = [];
    private DateTimeOffset deadline;

    public MapStage Stage { get; private set; } = MapStage.Teams;
    public int Turn { get; private set; }
    public string? Target { get; private set; }
    public int? Defender { get; private set; }
    public int Pair { get; private set; }
    public MapOutcome? Outcome { get; private set; }
    public MapMove? Move { get; private set; }
    public MapBoard Board => board;

    public MapGame(IEnumerable<Player> players, MapSettings settings, IEnumerable<Card> pool, int seed, CardFreshness? fresh = null)
    {
        this.players = [.. players];
        if (this.players.Length < MinPlayers) throw new MapRuleException($"At least {MinPlayers} players are needed.");
        if (settings.TurnsPerTeam is < 1 or > 20) throw new MapRuleException("1 to 20 turns per team.");
        this.settings = settings;
        board = MapBoards.Get(settings.Board);
        owners = board.Spots.ToDictionary(s => s.Id, _ => (int?)null);
        random = new Random(seed);
        cards = [.. pool.Where(c => c.KindId == CardKinds.Quiz.Id && c.Texts.Values.All(t => t.Options.Length == 4))
            .DistinctBy(c => c.Id).Freshest(fresh, random)];
        if (cards.IsEmpty) throw new MapRuleException("The chosen decks have no quiz questions.");
        Shuffle(Teams.DefaultCount(this.players.Length));
    }

    public int TeamCount => teams.Count;
    public int Turns => teams.Count * settings.TurnsPerTeam;
    public int TurnTeam => Turn == 0 ? 0 : (Turn - 1) % teams.Count;

    public IEnumerable<string> PlayedCardIds => asked.Distinct().Select(i => cards[i].Id);

    /// <summary>Before the start: split everyone at random into <paramref name="count"/> even teams.</summary>
    public void Shuffle(int count)
    {
        if (Stage != MapStage.Teams) throw new MapRuleException("The teams are set.");
        if (!Teams.Fits(count, players.Length)) throw new MapRuleException("2 to 4 teams, each with someone on it.");
        teams = Teams.Split(players.Select(p => p.Id), count, random);
    }

    public void Begin()
    {
        if (Stage != MapStage.Teams) throw new MapRuleException("The game has started.");
        capitals = [.. board.Starts[teams.Count].OrderBy(_ => random.Next())];
        siegeRest = new int[teams.Count];
        for (var t = 0; t < teams.Count; t++) owners[capitals[t]] = t;
        NextTurn(tick: false);
    }

    /// <summary>
    /// Anyone on the team whose turn it is picks the district to go for: an empty one is taken, someone else's attacked
    /// (or besieged, with <paramref name="siege"/>; a capital always means the duel), and the team's own besieged
    /// district means breaking the siege.
    /// </summary>
    public void Choose(string playerId, string district, DateTimeOffset now, bool siege = false)
    {
        if (Stage != MapStage.Choosing) throw new MapRuleException("Not the time to choose.");
        if (TeamOf(playerId) != TurnTeam) throw new MapRuleException("It's another team's turn.");
        if (!Choosable(TurnTeam).Contains(district)) throw new MapRuleException("You can't go there.");
        Target = district;
        Pair = 1;
        attackerWrong = defenderWrong = 0;
        events = [];
        var owner = owners[district];
        if (owner == TurnTeam && sieges.ContainsKey(district))
        {
            Move = MapMove.Break;
            Defender = sieges[district].By;
        }
        else if (owner is null)
        {
            Move = MapMove.Take;
            Defender = null;
        }
        else if (Advanced && capitals.Contains(district))
        {
            Move = MapMove.Capital;
            Defender = owner;
        }
        else if (siege)
        {
            if (!CanSiege(TurnTeam)) throw new MapRuleException("One siege at a time, then a turn's rest.");
            if (sieges.ContainsKey(district)) throw new MapRuleException("It is under siege already.");
            Move = MapMove.Siege;
            Defender = owner;
        }
        else
        {
            Move = MapMove.Attack;
            Defender = owner;
        }
        Deal(now);
    }

    /// <summary>A player's pick (0–3) for their team's question; it can change until the answers are out.</summary>
    public void Answer(string playerId, int option, DateTimeOffset now)
    {
        if (Stage != MapStage.Answering) throw new MapRuleException("Not the time to answer.");
        if (option is < 0 or > 3) throw new MapRuleException("Pick one of the four.");
        var ask = asks.FirstOrDefault(a => a.Team == TeamOf(playerId)) ?? throw new MapRuleException("Your team isn't answering now.");
        ask.Votes[playerId] = option;
        if (asks.All(a => teams[a.Team].All(a.Votes.ContainsKey)) || now >= deadline) Reveal();
    }

    /// <summary>Time is up: the answers are out with whatever was picked. Too early does nothing.</summary>
    public void TimeUp(DateTimeOffset now)
    {
        if (Stage == MapStage.Answering && now >= deadline) Reveal();
    }

    /// <summary>After a result: another pair of questions, or the next team's turn.</summary>
    public void Next(DateTimeOffset now)
    {
        if (Stage != MapStage.Result) throw new MapRuleException("Not the time.");
        if (Outcome == MapOutcome.Again) { Pair++; Deal(now); return; }
        NextTurn(tick: true);
    }

    public void End() => Stage = MapStage.Ended;

    private void Deal(DateTimeOffset now)
    {
        // Worth more, asked harder: a district's value (1–3) is the questions' difficulty, the same for both sides.
        var level = board.Value(Target!);
        asks = [Draw(TurnTeam, level)];
        // A siege starts with one right answer, like taking an empty district: the owner answers nothing yet.
        if (Defender is { } d && Move != MapMove.Siege) asks.Add(Draw(d, level));
        Outcome = null;
        Stage = MapStage.Answering;
        deadline = now.AddSeconds(settings.Seconds);
    }

    /// <summary>The freshest card not yet asked at <paramref name="level"/>, or at the nearest level that has one.</summary>
    private Ask Draw(int team, int level)
    {
        if (asked.Distinct().Count() >= cards.Length) asked.Clear();
        var left = Enumerable.Range(0, cards.Length).Where(i => !asked.Contains(i)).ToList();
        var pick = left.OrderBy(i => Math.Abs(Math.Clamp(cards[i].Depth, 1, 3) - level)).ThenBy(i => i).First();
        asked.Add(pick);
        return new Ask(team, cards[pick], [.. new[] { 0, 1, 2, 3 }.OrderBy(_ => random.Next())]);
    }

    private void Reveal()
    {
        var right = asks.ToDictionary(a => a.Team, a => TeamAnswer(a) == a.Correct);
        var attacker = right[TurnTeam];
        if (Move == MapMove.Siege)
        {
            Outcome = attacker ? MapOutcome.Besieged : MapOutcome.Missed;
            if (attacker) sieges[Target!] = new MapSiege(Target!, TurnTeam, SiegeTurns);
        }
        else if (Defender is not { } defender)
        {
            Outcome = attacker ? MapOutcome.Took : MapOutcome.Missed;
            if (attacker) owners[Target!] = TurnTeam;
        }
        else if (Move == MapMove.Capital)
        {
            // The duel: the first side to miss twice loses; when both do at once, or after five pairs, it holds.
            if (!attacker) attackerWrong++;
            if (!right[defender]) defenderWrong++;
            if (defenderWrong >= CapitalWrong && attackerWrong < CapitalWrong)
            {
                Outcome = MapOutcome.CapitalFell;
                owners[Target!] = TurnTeam;
                EndSiege(Target!);
                StartOver(defender);
            }
            else Outcome = attackerWrong >= CapitalWrong || Pair >= CapitalPairs ? MapOutcome.Kept : MapOutcome.Again;
        }
        else
        {
            var won = attacker && !right[defender];
            Outcome = won ? (Move == MapMove.Break ? MapOutcome.Broke : MapOutcome.Took)
                : attacker && Pair < MaxPairs ? MapOutcome.Again : MapOutcome.Kept;
            if (Outcome == MapOutcome.Took) { owners[Target!] = TurnTeam; EndSiege(Target!); }
            if (Outcome == MapOutcome.Broke) EndSiege(Target!);
        }
        CutOff();
        Stage = MapStage.Result;
    }

    /// <summary>
    /// A team whose capital fell loses all its land and its sieges, and starts over as rebels: a new capital in one of
    /// its old districts, now free (anywhere free, if none is). With no free district at all, it is out.
    /// </summary>
    private void StartOver(int team)
    {
        var old = owners.Where(o => o.Value == team).Select(o => o.Key).ToList();
        foreach (var d in old) { owners[d] = null; EndSiege(d); }
        foreach (var s in sieges.Values.Where(s => s.By == team).ToList()) EndSiege(s.District);
        var free = old.Count > 0 ? old : [.. owners.Where(o => o.Value is null).Select(o => o.Key)];
        if (free.Count == 0)
        {
            outTeams.Add(team);
            events.Add(new MapEvent(MapEventKind.Out, team, null));
            return;
        }
        capitals[team] = free[random.Next(free.Count)];
        owners[capitals[team]] = team;
        events.Add(new MapEvent(MapEventKind.Rebels, team, capitals[team]));
    }

    /// <summary>A siege that ends, however it ends, gives its team a turn's rest before the next one.</summary>
    private void EndSiege(string district)
    {
        if (!sieges.Remove(district, out var s)) return;
        // Ending on the besieger's own turn: that turn's end would already count, so it rests through the next one.
        siegeRest[s.By] = s.By == TurnTeam ? 2 : 1;
    }

    /// <summary>The advanced game, one siege at a time, and not in the turn's rest after one.</summary>
    public bool CanSiege(int team) => Advanced && siegeRest[team] == 0 && sieges.Values.All(s => s.By != team);

    public bool Advanced => settings.Advanced;

    /// <summary>Districts no longer joined to their team's capital through the team's own land become no-one's.</summary>
    private void CutOff()
    {
        if (!Advanced) return;
        for (var t = 0; t < teams.Count; t++)
        {
            if (outTeams.Contains(t)) continue;
            var joined = new HashSet<string> { capitals[t] };
            var queue = new Queue<string>(joined);
            while (queue.TryDequeue(out var d))
                foreach (var n in board.Neighbours(d).Where(n => owners[n] == t && joined.Add(n))) queue.Enqueue(n);
            foreach (var d in owners.Where(o => o.Value == t && !joined.Contains(o.Key)).Select(o => o.Key).ToList())
            {
                owners[d] = null;
                EndSiege(d);
                events.Add(new MapEvent(MapEventKind.CutOff, t, d));
            }
        }
    }

    /// <param name="tick">The turn that just ended counts down the sieges on that team's districts.</param>
    private void NextTurn(bool tick)
    {
        if (tick)
        {
            TickSieges(TurnTeam);
            if (siegeRest[TurnTeam] > 0) siegeRest[TurnTeam]--;
        }
        Target = null;
        Defender = null;
        Pair = 0;
        Outcome = null;
        Move = null;
        asks = [];
        // Teams that are out are skipped; the last team standing has won.
        do Turn++; while (Turn <= Turns && outTeams.Contains(TurnTeam));
        Stage = Turn > Turns || teams.Count - outTeams.Count <= 1 ? MapStage.Ended : MapStage.Choosing;
        if (Stage == MapStage.Ended) Turn = Math.Min(Turn, Turns);
    }

    /// <summary>Each siege on <paramref name="team"/>'s districts loses a turn; one that runs out changes hands.</summary>
    private void TickSieges(int team)
    {
        foreach (var s in sieges.Values.Where(s => owners[s.District] == team).ToList())
        {
            if (s.TurnsLeft > 1) { sieges[s.District] = s with { TurnsLeft = s.TurnsLeft - 1 }; continue; }
            EndSiege(s.District);
            if (outTeams.Contains(s.By)) continue;
            owners[s.District] = s.By;
            events.Add(new MapEvent(MapEventKind.SiegeWon, s.By, s.District));
        }
        CutOff();
    }

    private static int? TeamAnswer(Ask ask) => Teams.Majority(ask.Votes.Values);

    /// <summary>Districts next to the team's land that it doesn't hold, and its own districts under siege.</summary>
    public ImmutableArray<string> Choosable(int team)
    {
        var mine = owners.Where(o => o.Value == team).Select(o => o.Key).ToHashSet();
        if (mine.Count == 0) return [.. owners.Keys.Order()];
        return [.. mine.SelectMany(board.Neighbours).Where(n => !mine.Contains(n))
            .Concat(mine.Where(sieges.ContainsKey)).Distinct().Order()];
    }

    /// <summary>The team's land and the bonus of every whole region it holds; in the advanced game its capital counts double.</summary>
    public int Points(int team)
    {
        var land = owners.Where(o => o.Value == team).Sum(o => board.Value(o.Key) * (Advanced && capitals.Length > team && capitals[team] == o.Key ? 2 : 1));
        return land + board.Regions.Where(r => r.Districts.All(d => owners[d] == team)).Sum(r => r.Bonus);
    }

    public bool IsOut(int team) => outTeams.Contains(team);

    public int? OwnerOf(string district) => owners[district];

    public string Capital(int team) => capitals[team];

    private int? TeamOf(string playerId)
    {
        var t = teams.FindIndex(team => team.Contains(playerId));
        return t < 0 ? null : t;
    }

    public MapView ForPlayer(string playerId, Lang lang, DateTimeOffset now)
    {
        var mine = TeamOf(playerId);
        var revealed = Stage is MapStage.Result or MapStage.Ended;
        var questions = asks.Select(a =>
        {
            var text = a.Card.TextFor(lang);
            var open = revealed || a.Team == mine;
            return new MapQuestion(a.Team, text.Text, [.. a.Order.Select(i => text.Options[i])],
                open ? [.. a.Votes.Select(v => new MapVote(v.Key, v.Value))] : [],
                [.. a.Votes.Keys],
                revealed ? TeamAnswer(a) : null,
                revealed ? a.Correct : null);
        }).ToImmutableArray();
        var myAsk = asks.FirstOrDefault(a => a.Team == mine);
        int? myPick = myAsk is not null && myAsk.Votes.TryGetValue(playerId, out var p) ? p : null;
        int? left = Stage == MapStage.Answering
            ? Math.Max(0, (int)Math.Ceiling((deadline - now).TotalSeconds)) : null;
        var best = teams.Count == 0 ? 0 : Enumerable.Range(0, teams.Count).Max(Points);
        return new(
            board.Id,
            Stage,
            Turn,
            Turns,
            [.. teams.Select((t, i) => new MapTeam(i, [.. t], Points(i), Advanced && capitals.Length > i ? capitals[i] : null, outTeams.Contains(i)))],
            Stage == MapStage.Teams && teams.Count == 0 ? null : mine,
            [.. board.Spots.Select(s => new MapDistrict(s.Id, s.Value, owners[s.Id]))],
            TurnTeam,
            Stage == MapStage.Choosing ? Choosable(TurnTeam) : [],
            Target,
            Defender,
            Pair,
            questions,
            myPick,
            left,
            Outcome,
            Stage == MapStage.Ended ? [.. Enumerable.Range(0, teams.Count).Where(t => Points(t) == best && !outTeams.Contains(t))] : [],
            Move,
            [.. sieges.Values],
            attackerWrong,
            defenderWrong,
            [.. events],
            Advanced,
            Stage == MapStage.Choosing && CanSiege(TurnTeam));
    }
}
