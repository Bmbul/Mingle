using System.Collections.Immutable;

namespace Mingle.Engine;

public enum PieceStage { Teams, Talking, Result, Ended }

/// <summary>WhoDidIt: clues that rule out everyone but one. Torn: a message cut into parts.</summary>
public enum PieceKind { WhoDidIt, Torn }

/// <param name="Rounds">How many puzzles each team solves.</param>
/// <param name="Seconds">How long a round is.</param>
/// <param name="AnyoneSeconds">At the end of a round, when anyone on the team may answer.</param>
public sealed record PieceSettings(int Rounds = 6, int Seconds = PieceGame.RoundSeconds, int AnyoneSeconds = PieceGame.AnyoneSeconds);

/// <summary>A puzzle in one language.</summary>
/// <param name="Options">Four answers, the right one first.</param>
/// <param name="Pieces">The parts the answer needs, in reading order, then the ones that do not matter.</param>
public sealed record PieceText(string Question, ImmutableArray<string> Options, ImmutableArray<string> Pieces);

/// <param name="Needed">How many of the pieces the answer needs; the rest are there to distract.</param>
public sealed record PiecePuzzle(string Id, PieceKind Kind, int Needed, ImmutableDictionary<Lang, PieceText> Texts)
{
    public PieceText TextFor(Lang lang) => Texts.TryGetValue(lang, out var t) ? t : Texts[Lang.En];

    /// <summary>The same puzzle without the pieces that do not matter.</summary>
    public PiecePuzzle WithoutExtras() =>
        this with { Texts = Texts.ToImmutableDictionary(t => t.Key, t => t.Value with { Pieces = t.Value.Pieces[..Needed] }) };
}

/// <summary>One team's puzzle as one player may see it.</summary>
/// <param name="Pieces">While talking: the viewer's own pieces; after it: all of them, the needed ones first.</param>
/// <param name="Needed">After the reveal: how many of <paramref name="Pieces"/> the answer needed.</param>
/// <param name="Correct">After the reveal: the right option.</param>
public sealed record PieceBoard(int Team, PieceKind Kind, string CaptainId, string Question, ImmutableArray<string> Options,
    ImmutableArray<string> Pieces, int? Needed, int? Picked, int? Correct, int Gain);

/// <param name="Boards">While talking: only the viewer's team's; after the reveal: every team's.</param>
/// <param name="SecondsLeft">While talking: seconds left when this view was made.</param>
/// <param name="AnsweredTeams">Teams that have given their answer this round.</param>
/// <param name="Solved">How many puzzles each team has solved, by team index.</param>
public sealed record PieceView(
    PieceStage Stage,
    int Round,
    int Rounds,
    ImmutableArray<MapTeam> Teams,
    int? MyTeam,
    ImmutableArray<PieceBoard> Boards,
    int? SecondsLeft,
    ImmutableArray<int> AnsweredTeams,
    ImmutableArray<int> Solved,
    ImmutableArray<int> WinnerTeams);

public sealed class PieceRuleException(string message) : Exception(message);

/// <summary>
/// «Կտորներ» (Pieces): every team gets its own puzzle and each phone shows only some of its pieces, so the team has to
/// talk to put them together. A captain, another one each round, gives the team's one answer; in the last
/// seconds (<see cref="PieceSettings.AnyoneSeconds"/>) anyone on the team can, so a lost phone does not cost the round. From the middle
/// of the game there are also pieces that do not matter. Two or three players are one team against the clock.
/// Not thread-safe: a room calls it under its lock.
/// </summary>
public sealed class PieceGame : IPlaysCards
{
    public const int MinPlayers = 2;
    public const int RoundSeconds = 60;
    public const int AnyoneSeconds = 15;
    /// <summary>The parts a torn message is in.</summary>
    public const int MessageParts = 4;
    public const int Reward = 100;
    /// <summary>On top of the reward for an instant answer, less the longer it takes.</summary>
    public const int SpeedBonus = 50;

    private sealed class Board(int team, string captain, PiecePuzzle puzzle, int[] order, Dictionary<string, List<int>> hands)
    {
        public int Team { get; } = team;
        public string Captain { get; } = captain;
        public PiecePuzzle Puzzle { get; } = puzzle;
        /// <summary>Shown option i is the puzzle's option order[i]; its option 0 is the right one.</summary>
        public int[] Order { get; } = order;
        public Dictionary<string, List<int>> Hands { get; } = hands;
        public int? Picked { get; set; }
        public int Gain { get; set; }
        public int Correct => Array.IndexOf(Order, 0);
    }

    private readonly ImmutableArray<Player> players;
    private readonly PieceSettings settings;
    private readonly Random random;
    private readonly ImmutableArray<Card> messages;
    private readonly ImmutableArray<Card> clues;
    private readonly ImmutableArray<Card> cases;
    private readonly ImmutableArray<PieceKind> kinds;
    private readonly List<string> playedMessages = [];
    private List<List<string>> teams = [];
    private int[] points = [];
    private int[] solved = [];
    private List<Board> boards = [];
    private DateTimeOffset deadline;

    public PieceStage Stage { get; private set; } = PieceStage.Teams;
    public int Round { get; private set; }

    public PieceGame(IEnumerable<Player> players, IEnumerable<Card> cards, PieceSettings settings, int seed, CardFreshness? fresh = null)
    {
        this.players = [.. players];
        if (this.players.Length < MinPlayers) throw new PieceRuleException($"At least {MinPlayers} players are needed.");
        if (settings.Rounds is < 1 or > 20) throw new PieceRuleException("1 to 20 rounds.");
        this.settings = settings;
        random = new Random(seed);
        var langs = this.players.Select(p => p.Lang).Distinct().ToList();
        var readable = cards.DistinctBy(c => c.Id).Where(c => langs.All(c.Supports)).ToLookup(c => c.KindId);
        messages = [.. readable[CardKinds.TornMessage.Id].OrderBy(c => (fresh ?? CardFreshness.None).Rank(c.Id)).ThenBy(_ => random.Next())];
        clues = [.. readable[CardKinds.WhoClue.Id]];
        cases = [.. readable[CardKinds.WhoCase.Id]];
        kinds = [.. Kinds(messages.Length, clues.Length, cases.Length)];
        if (kinds.IsEmpty) throw new PieceRuleException("These decks have no puzzles in everyone's language.");
        Shuffle(Math.Min(2, MaxTeams(this.players.Length)));
    }

    /// <summary>Nobody can play alone: every team needs two people to share the pieces.</summary>
    public static int MaxTeams(int players) => Math.Clamp(players / 2, 1, Engine.Teams.Max);

    /// <summary>The puzzles these cards are enough for, in the order the rounds take them.</summary>
    public static IEnumerable<PieceKind> Kinds(int messages, int clues, int cases)
    {
        if (clues >= WhoDidIt.MinClues && cases > 0) yield return PieceKind.WhoDidIt;
        if (messages > 0) yield return PieceKind.Torn;
    }

    /// <summary>The torn messages shown; the who-did-it puzzles are made up on the spot.</summary>
    public IEnumerable<string> PlayedCardIds => playedMessages;

    /// <summary>Before the start: split everyone at random into <paramref name="count"/> even teams.</summary>
    public void Shuffle(int count)
    {
        if (Stage != PieceStage.Teams) throw new PieceRuleException("The teams are set.");
        if (count < 1 || count > MaxTeams(players.Length)) throw new PieceRuleException("Every team needs two players.");
        teams = Engine.Teams.Split(players.Select(p => p.Id), count, random);
        points = new int[count];
        solved = new int[count];
    }

    public void Begin(DateTimeOffset now)
    {
        if (Stage != PieceStage.Teams) throw new PieceRuleException("The game has started.");
        StartRound(now);
    }

    /// <summary>The team's answer (0–3), final: the captain's, or anyone's on the team in the last seconds.</summary>
    public void Answer(string playerId, int option, DateTimeOffset now)
    {
        if (Stage != PieceStage.Talking) throw new PieceRuleException("Not the time to answer.");
        if (option is < 0 or > 3) throw new PieceRuleException("Pick one of the four.");
        var board = boards.FirstOrDefault(b => b.Team == TeamOf(playerId)) ?? throw new PieceRuleException("Not a player in this game.");
        if (now >= deadline) throw new PieceRuleException("Time's up.");
        // A second of slack: the phone's clock opens the answers a moment before ours.
        if (playerId != board.Captain && now < deadline.AddSeconds(-settings.AnyoneSeconds - 1)) throw new PieceRuleException("The captain answers.");
        if (board.Picked is not null) throw new PieceRuleException("Your team has answered.");
        board.Picked = option;
        if (option == board.Correct)
            board.Gain = Reward + (int)(SpeedBonus * (deadline - now).TotalSeconds / settings.Seconds);
        if (boards.All(b => b.Picked is not null)) Reveal();
    }

    /// <summary>The round's time is up: the answers are out, also for a team that gave none. Too early does nothing.</summary>
    public void TimeUp(DateTimeOffset now)
    {
        if (Stage == PieceStage.Talking && now >= deadline) Reveal();
    }

    /// <summary>Host, after the result: the next round, or the end after the last.</summary>
    public void Next(DateTimeOffset now)
    {
        if (Stage != PieceStage.Result) throw new PieceRuleException("Not the time.");
        if (Round >= settings.Rounds) Stage = PieceStage.Ended;
        else StartRound(now);
    }

    public void End() => Stage = PieceStage.Ended;

    private void StartRound(DateTimeOffset now)
    {
        Round++;
        // Every team gets the same kind and as many pieces, so a round is equally hard for all of them.
        var kind = kinds[(Round - 1) % kinds.Length];
        var extras = Round * 2 > settings.Rounds;
        var big = teams.Max(t => t.Count) > 4;
        boards = [.. teams.Select((members, t) =>
        {
            var puzzle = kind == PieceKind.WhoDidIt ? WhoDidIt.Make(random, big ? 3 : 2, clues, cases) : NextMessage();
            if (!extras) puzzle = puzzle.WithoutExtras();
            return new Board(t, members[(Round - 1) % members.Count], puzzle, [.. new[] { 0, 1, 2, 3 }.OrderBy(_ => random.Next())],
                Deal(members, puzzle.TextFor(Lang.En).Pieces.Length));
        })];
        deadline = now.AddSeconds(settings.Seconds);
        Stage = PieceStage.Talking;
    }

    private PiecePuzzle NextMessage()
    {
        var message = messages[playedMessages.Count % messages.Length];
        playedMessages.Add(message.Id);
        return new(message.Id, PieceKind.Torn, MessageParts, message.Texts.ToImmutableDictionary(t => t.Key,
            t => new PieceText(t.Value.Text, t.Value.Options[..4], t.Value.Options[4..])));
    }

    /// <summary>Every piece to someone, and something to everyone: a team bigger than the puzzle shares some pieces.</summary>
    private Dictionary<string, List<int>> Deal(List<string> members, int pieces)
    {
        var to = members.OrderBy(_ => random.Next()).ToList();
        var order = Enumerable.Range(0, pieces).OrderBy(_ => random.Next()).ToList();
        var hands = members.ToDictionary(m => m, _ => new List<int>());
        for (var i = 0; i < Math.Max(pieces, to.Count); i++) hands[to[i % to.Count]].Add(order[i % pieces]);
        return hands;
    }

    private void Reveal()
    {
        foreach (var board in boards.Where(b => b.Gain > 0))
        {
            points[board.Team] += board.Gain;
            solved[board.Team]++;
        }
        Stage = PieceStage.Result;
    }

    private int? TeamOf(string playerId)
    {
        var t = teams.FindIndex(team => team.Contains(playerId));
        return t < 0 ? null : t;
    }

    public PieceView ForPlayer(string playerId, Lang lang, DateTimeOffset now)
    {
        var mine = TeamOf(playerId);
        var revealed = Stage is PieceStage.Result or PieceStage.Ended;
        var best = points.Max();
        return new(
            Stage,
            Round,
            settings.Rounds,
            [.. teams.Select((t, i) => new MapTeam(i, [.. t], points[i]))],
            mine,
            [.. boards.Where(b => revealed || b.Team == mine).Select(b =>
            {
                var text = b.Puzzle.TextFor(lang);
                return new PieceBoard(b.Team, b.Puzzle.Kind, b.Captain, text.Question, [.. b.Order.Select(i => text.Options[i])],
                    revealed ? text.Pieces : [.. b.Hands[playerId].Select(i => text.Pieces[i])],
                    revealed ? b.Puzzle.Needed : null, b.Picked, revealed ? b.Correct : null, revealed ? b.Gain : 0);
            })],
            Stage == PieceStage.Talking ? Math.Max(0, (int)Math.Ceiling((deadline - now).TotalSeconds)) : null,
            [.. boards.Where(b => b.Picked is not null).Select(b => b.Team)],
            [.. solved],
            Stage == PieceStage.Ended ? [.. Enumerable.Range(0, teams.Count).Where(t => points[t] == best)] : []);
    }
}
