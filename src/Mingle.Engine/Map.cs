using System.Collections.Immutable;

namespace Mingle.Engine;

public enum MapStage { Teams, Choosing, Answering, Result, Ended }

/// <summary>How a turn went: took the district, the defender kept it, missed an empty one, or both teams were right
/// and another pair of questions follows.</summary>
public enum MapOutcome { Took, Kept, Missed, Again }

/// <param name="TurnsPerTeam">How many turns each team gets before the game ends.</param>
public sealed record MapSettings(int TurnsPerTeam = 6);

/// <summary>One of Yerevan's districts: <paramref name="Owner"/> is a team index, null while nobody holds it.</summary>
public sealed record MapDistrict(string Id, int Value, int? Owner);

public sealed record MapTeam(int Index, ImmutableArray<string> PlayerIds, int Points);

/// <summary>A teammate's pick, shown to their own team (to everyone once the answers are out).</summary>
public sealed record MapVote(string PlayerId, int Option);

/// <summary>One team's question this turn.</summary>
/// <param name="Votes">The team's picks so far: their own team sees them live, the others after the reveal.</param>
/// <param name="TeamAnswer">After the reveal: what most of the team picked, null for a tie or no answer.</param>
/// <param name="Correct">After the reveal: the right option.</param>
public sealed record MapQuestion(int Team, string Text, ImmutableArray<string> Options, ImmutableArray<MapVote> Votes,
    ImmutableArray<string> AnsweredIds, int? TeamAnswer, int? Correct);

/// <param name="MyTeam">The viewer's team, null before the teams are made.</param>
/// <param name="Choosable">Districts the team whose turn it is may pick.</param>
/// <param name="Pair">In a battle: which pair of questions this is (1 to <see cref="MapGame.MaxPairs"/>).</param>
/// <param name="SecondsLeft">While answering: seconds left when this view was made.</param>
public sealed record MapView(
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
    ImmutableArray<int> WinnerTeams);

public sealed class MapRuleException(string message) : Exception(message);

/// <summary>
/// «Գրավիր Երևանը» (Capture Yerevan): 2–4 teams fight over Yerevan's 12 districts. Each team starts with an outer
/// district; on its turn a team picks a district next to its land (anywhere, once it has none). An empty one is
/// taken with one right answer. Someone else's district means a battle: attacker and defender each get their own
/// question (everyone is in one room, so they can't share one); attacker right and defender wrong takes it, a wrong
/// attacker loses, both right brings another pair, and after <see cref="MaxPairs"/> such pairs the defender keeps it.
/// Every player taps an answer; the team's answer is what most of them picked, a tie counts as wrong.
/// The most points after every team's turns wins. Not thread-safe: a room calls it under its lock.
/// </summary>
public sealed class MapGame : IPlaysCards
{
    public const int MinPlayers = 4;
    public const int MaxTeams = 4;
    public const int MaxPairs = 3;
    public const int AnswerSeconds = 20;

    /// <summary>The districts with their value, and which ones touch.</summary>
    public static readonly ImmutableDictionary<string, int> Values = new Dictionary<string, int>
    {
        ["kentron"] = 3,
        ["arabkir"] = 2, ["ajapnyak"] = 2, ["kanaker"] = 2, ["norkmarash"] = 2, ["nornork"] = 2, ["erebuni"] = 2, ["shengavit"] = 2,
        ["davtashen"] = 1, ["avan"] = 1, ["nubarashen"] = 1, ["malatia"] = 1,
    }.ToImmutableDictionary();

    public static readonly ImmutableArray<(string A, string B)> Borders =
    [
        ("kentron", "arabkir"), ("kentron", "ajapnyak"), ("kentron", "malatia"), ("kentron", "shengavit"),
        ("kentron", "erebuni"), ("kentron", "norkmarash"), ("kentron", "kanaker"),
        ("arabkir", "ajapnyak"), ("arabkir", "davtashen"), ("arabkir", "kanaker"),
        ("ajapnyak", "davtashen"), ("ajapnyak", "malatia"),
        ("kanaker", "norkmarash"), ("kanaker", "nornork"), ("kanaker", "avan"),
        ("avan", "nornork"), ("nornork", "norkmarash"), ("nornork", "erebuni"),
        ("norkmarash", "erebuni"), ("erebuni", "nubarashen"), ("erebuni", "shengavit"),
        ("shengavit", "nubarashen"), ("shengavit", "malatia"),
    ];

    /// <summary>Where teams start, spread apart: by team count.</summary>
    private static readonly ImmutableDictionary<int, string[]> Starts = new Dictionary<int, string[]>
    {
        [2] = ["davtashen", "nubarashen"],
        [3] = ["malatia", "avan", "nubarashen"],
        [4] = ["davtashen", "avan", "nubarashen", "malatia"],
    }.ToImmutableDictionary();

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
    private readonly Dictionary<string, int?> owners = Values.Keys.ToDictionary(k => k, _ => (int?)null);
    private List<List<string>> teams = [];
    private int dealt;
    private List<Ask> asks = [];
    private DateTimeOffset deadline;

    public MapStage Stage { get; private set; } = MapStage.Teams;
    public int Turn { get; private set; }
    public string? Target { get; private set; }
    public int? Defender { get; private set; }
    public int Pair { get; private set; }
    public MapOutcome? Outcome { get; private set; }

    public MapGame(IEnumerable<Player> players, MapSettings settings, IEnumerable<Card> pool, int seed, CardFreshness? fresh = null)
    {
        this.players = [.. players];
        if (this.players.Length < MinPlayers) throw new MapRuleException($"At least {MinPlayers} players are needed.");
        if (settings.TurnsPerTeam is < 1 or > 20) throw new MapRuleException("1 to 20 turns per team.");
        this.settings = settings;
        random = new Random(seed);
        cards = [.. pool.Where(c => c.KindId == CardKinds.Quiz.Id && c.Texts.Values.All(t => t.Options.Length == 4))
            .DistinctBy(c => c.Id).Freshest(fresh, random)];
        if (cards.IsEmpty) throw new MapRuleException("The chosen decks have no quiz questions.");
        Shuffle(DefaultTeams(this.players.Length));
    }

    /// <summary>Two players a team, two to four teams: 4–5 players make 2, 6–7 make 3, 8 or more make 4.</summary>
    public static int DefaultTeams(int players) => Math.Clamp(players / 2, 2, MaxTeams);

    public int TeamCount => teams.Count;
    public int Turns => teams.Count * settings.TurnsPerTeam;
    public int TurnTeam => Turn == 0 ? 0 : (Turn - 1) % teams.Count;

    public IEnumerable<string> PlayedCardIds => cards.Take(Math.Min(dealt, cards.Length)).Select(c => c.Id);

    /// <summary>Before the start: split everyone at random into <paramref name="count"/> even teams.</summary>
    public void Shuffle(int count)
    {
        if (Stage != MapStage.Teams) throw new MapRuleException("The teams are set.");
        if (count < 2 || count > MaxTeams || count * 2 > players.Length) throw new MapRuleException("Every team needs at least 2 players.");
        var order = players.Select(p => p.Id).OrderBy(_ => random.Next()).ToList();
        teams = [.. Enumerable.Range(0, count).Select(_ => new List<string>())];
        for (var i = 0; i < order.Count; i++) teams[i % count].Add(order[i]);
    }

    public void Begin()
    {
        if (Stage != MapStage.Teams) throw new MapRuleException("The game has started.");
        var starts = Starts[teams.Count].OrderBy(_ => random.Next()).ToArray();
        for (var t = 0; t < teams.Count; t++) owners[starts[t]] = t;
        NextTurn();
    }

    /// <summary>Anyone on the team whose turn it is picks the district to go for.</summary>
    public void Choose(string playerId, string district, DateTimeOffset now)
    {
        if (Stage != MapStage.Choosing) throw new MapRuleException("Not the time to choose.");
        if (TeamOf(playerId) != TurnTeam) throw new MapRuleException("It's another team's turn.");
        if (!Choosable(TurnTeam).Contains(district)) throw new MapRuleException("You can't go there.");
        Target = district;
        Defender = owners[district];
        Pair = 1;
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
        NextTurn();
    }

    public void End() => Stage = MapStage.Ended;

    private void Deal(DateTimeOffset now)
    {
        asks = [Draw(TurnTeam)];
        if (Defender is { } d) asks.Add(Draw(d));
        Outcome = null;
        Stage = MapStage.Answering;
        deadline = now.AddSeconds(AnswerSeconds);
    }

    private Ask Draw(int team)
    {
        var card = cards[dealt++ % cards.Length];
        return new Ask(team, card, [.. new[] { 0, 1, 2, 3 }.OrderBy(_ => random.Next())]);
    }

    private void Reveal()
    {
        var right = asks.ToDictionary(a => a.Team, a => TeamAnswer(a) == a.Correct);
        var attacker = right[TurnTeam];
        if (Defender is not { } defender)
            Outcome = attacker ? MapOutcome.Took : MapOutcome.Missed;
        else if (!attacker)
            Outcome = MapOutcome.Kept;
        else if (!right[defender])
            Outcome = MapOutcome.Took;
        else
            Outcome = Pair < MaxPairs ? MapOutcome.Again : MapOutcome.Kept;
        if (Outcome == MapOutcome.Took) owners[Target!] = TurnTeam;
        Stage = MapStage.Result;
    }

    private void NextTurn()
    {
        Target = null;
        Defender = null;
        Pair = 0;
        Outcome = null;
        asks = [];
        Turn++;
        Stage = Turn > Turns ? MapStage.Ended : MapStage.Choosing;
        if (Stage == MapStage.Ended) Turn = Turns;
    }

    /// <summary>What most of the team picked; null for a tie or no answer.</summary>
    private static int? TeamAnswer(Ask ask)
    {
        var counts = ask.Votes.Values.GroupBy(v => v).Select(g => (Option: g.Key, Count: g.Count())).OrderByDescending(g => g.Count).ToList();
        if (counts.Count == 0 || (counts.Count > 1 && counts[0].Count == counts[1].Count)) return null;
        return counts[0].Option;
    }

    /// <summary>Districts next to the team's land that it doesn't hold; anywhere else, once it holds nothing.</summary>
    public ImmutableArray<string> Choosable(int team)
    {
        var mine = owners.Where(o => o.Value == team).Select(o => o.Key).ToHashSet();
        if (mine.Count == 0) return [.. Values.Keys.Order()];
        return [.. Borders.SelectMany(b => new[] { (b.A, b.B), (b.B, b.A) })
            .Where(p => mine.Contains(p.Item1) && !mine.Contains(p.Item2)).Select(p => p.Item2).Distinct().Order()];
    }

    public int Points(int team) => owners.Where(o => o.Value == team).Sum(o => Values[o.Key]);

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
            Stage,
            Turn,
            Turns,
            [.. teams.Select((t, i) => new MapTeam(i, [.. t], Points(i)))],
            Stage == MapStage.Teams && teams.Count == 0 ? null : mine,
            [.. Values.Keys.Order().Select(k => new MapDistrict(k, Values[k], owners[k]))],
            TurnTeam,
            Stage == MapStage.Choosing ? Choosable(TurnTeam) : [],
            Target,
            Defender,
            Pair,
            questions,
            myPick,
            left,
            Outcome,
            Stage == MapStage.Ended ? [.. Enumerable.Range(0, teams.Count).Where(t => Points(t) == best)] : []);
    }
}
