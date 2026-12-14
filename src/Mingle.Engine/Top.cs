using System.Collections.Immutable;

namespace Mingle.Engine;

/// <summary>What an answer gives, by its place on the board: the most popular first.</summary>
public sealed record TopPoints(int First = 35, int Second = 25, int Third = 16, int Fourth = 12, int Fifth = 8, int Sixth = 4)
{
    public int Of(int place) => place switch { 0 => First, 1 => Second, 2 => Third, 3 => Fourth, 4 => Fifth, _ => Sixth };
}

/// <param name="ReadSeconds">To read the question before the button opens.</param>
/// <param name="RaceSeconds">For somebody to press it.</param>
/// <param name="LaterTimes">What the points of the second half's rounds are multiplied by; <paramref name="LastTimes"/> in the last round.</param>
/// <param name="StealTimes">What the points still hidden are multiplied by for whoever steals them.</param>
public sealed record TopSettings(int Rounds = 6, int ReadSeconds = 3, int RaceSeconds = 30, int AnswerSeconds = 30, int StealSeconds = 45,
    int Mistakes = 3, int LaterTimes = 2, int LastTimes = 3, TopPoints? Points = null, int StealTimes = 2);

/// <summary>Race: whoever presses first answers. Answering: their side names answers one by one. Steal: the other side
/// has one answer for everything still hidden.</summary>
public enum TopStage { Teams, Race, Answering, Steal, Result, Ended }

/// <param name="Text">Null while it is a secret to this player.</param>
public sealed record TopAnswer(string? Text, int Points, bool Found);

/// <summary>The checker's last word, for every phone: the place of the answer, or null for a mistake.</summary>
/// <param name="InTime">False when nobody said anything in time.</param>
public sealed record TopNews(string SpeakerId, int? Answer, bool InTime = true);

/// <summary>One player's screen. The answers not found yet are only in the checker's, until the round is over.</summary>
/// <param name="Times">What this round's points are multiplied by; the answers' points have it in them.</param>
/// <param name="Bank">What the answering side has found so far; while the others steal, what they can win.</param>
/// <param name="TurnTeam">Whose board it is: who pressed the button, also while the others steal.</param>
/// <param name="SpeakerId">Who says the next answer out loud.</param>
/// <param name="MayPress">False for somebody who has had two questions in a row, when only two play.</param>
/// <param name="CanUndo">For the checker, who may have tapped the wrong thing.</param>
/// <param name="Gains">What each side got in this round; empty until it is over.</param>
public sealed record TopView(
    TopStage Stage,
    int Round,
    int Rounds,
    int Times,
    string Question,
    ImmutableArray<TopAnswer> Answers,
    int Bank,
    int Mistakes,
    int MaxMistakes,
    ImmutableArray<MapTeam> Teams,
    int? MyTeam,
    int? TurnTeam,
    string? SpeakerId,
    string? CheckerId,
    TopNews? News,
    bool MayPress,
    bool CanUndo,
    ImmutableArray<int> Gains,
    int? SecondsLeft,
    int OpensIn,
    ImmutableArray<int> WinnerTeams);

public sealed class TopRuleException(string message) : Exception(message);

/// <summary>
/// «Ասա մի բան…» (Name something), after the TV show: a question with six popular answers nobody sees. The first to
/// press the button answers with their side, out loud, until everything is found or the mistakes run out. What they
/// found stays theirs; the others can win the points of everything still hidden with one right answer, times <see cref="TopSettings.StealTimes"/>. Somebody who is not answering sees the board and taps what was said.
/// Two or three play alone, more in two teams; with two the other one has seen the answers, so they get those points without a guess.
/// Not thread-safe.
/// </summary>
public sealed class TopGame : IPlaysCards
{
    public const int MinPlayers = 2;
    /// <summary>With two players, how many questions in a row one of them can take.</summary>
    public const int MostInARow = 2;

    /// <summary>What a checker's tap changes, kept to take the last one back.</summary>
    private sealed record Tap(TopStage Stage, ImmutableHashSet<int> Found, int Mistakes, string? Speaker, TopNews? News);

    private readonly ImmutableArray<Player> players;
    private readonly TopSettings settings;
    private readonly TopPoints prices;
    private readonly Random random;
    private readonly ImmutableArray<Card> questions;
    private readonly HashSet<string> gone = [];
    private readonly Dictionary<string, int> checks = [];
    private readonly Dictionary<string, int> steals = [];
    private List<List<string>> teams = [];
    private int[] points = [];
    private ImmutableHashSet<int> found = [];
    private int mistakes;
    private int? turn;
    private string? speaker;
    private string? checker;
    private TopNews? news;
    private Tap? before;
    private int[] gains = [];
    private string? lastPresser;
    private int inARow;
    private DateTimeOffset opens;
    private DateTimeOffset deadline;

    public TopStage Stage { get; private set; } = TopStage.Teams;
    public int Round { get; private set; }

    public TopGame(IEnumerable<Player> players, IEnumerable<Card> cards, TopSettings settings, int seed, DateTimeOffset now, CardFreshness? fresh = null)
    {
        this.players = [.. players];
        if (this.players.Length < MinPlayers) throw new TopRuleException($"At least {MinPlayers} players are needed.");
        random = new Random(seed);
        var langs = this.players.Select(p => p.Lang).Distinct().ToList();
        questions = [.. cards.Where(c => c.Kind == CardKinds.TopAnswers && langs.All(c.Supports)).DistinctBy(c => c.Id)
            .OrderBy((fresh ?? CardFreshness.None).Rank).ThenBy(_ => random.Next()).Take(settings.Rounds)];
        if (questions.IsEmpty) throw new TopRuleException("These decks have no questions in everyone's language.");
        this.settings = settings with { Rounds = questions.Length };
        prices = settings.Points ?? new();
        Split();
        // Two or three play alone, so there are no teams to look at.
        if (teams.All(t => t.Count == 1)) StartRound(now);
    }

    public IEnumerable<string> PlayedCardIds => questions.Take(Round).Select(q => q.Id);

    private Card Question => questions[Math.Max(Round, 1) - 1];
    private int Answers => CardKinds.TopAnswers.Extras;
    private int Times => Round == settings.Rounds ? settings.LastTimes : Round * 2 > settings.Rounds ? settings.LaterTimes : 1;
    private int PointsOf(int answer) => prices.Of(answer) * Times;
    private int Found => found.Sum(PointsOf);
    private int Stake => (Enumerable.Range(0, Answers).Sum(PointsOf) - Found) * settings.StealTimes;
    private bool Here(string id) => !gone.Contains(id);
    private IEnumerable<string> Others => teams.Where((_, t) => t != turn).SelectMany(t => t).Where(Here);

    /// <summary>Before the start: other random teams.</summary>
    public void Shuffle()
    {
        NeedStage(TopStage.Teams);
        Split();
    }

    public void Begin(DateTimeOffset now)
    {
        NeedStage(TopStage.Teams);
        StartRound(now);
    }

    /// <summary>The first to press takes the question and answers first. Somebody who had left is back by pressing.</summary>
    public void Press(string playerId, DateTimeOffset now)
    {
        NeedStage(TopStage.Race);
        if (TeamOf(playerId) is not { } team) throw new TopRuleException("Not a player in this game.");
        if (now < opens) throw new TopRuleException("Read the question first.");
        gone.Remove(playerId);
        if (!MayPress(playerId)) throw new TopRuleException("This question is for the other player.");
        inARow = lastPresser == playerId ? inARow + 1 : 1;
        lastPresser = playerId;
        turn = team;
        speaker = playerId;
        // The job goes round: whoever has done it least.
        checker = Least(Others, checks);
        checks[checker!] = checks.GetValueOrDefault(checker!) + 1;
        Stage = TopStage.Answering;
        deadline = now.AddSeconds(settings.AnswerSeconds);
    }

    /// <summary>The checker taps the answer that was said, or null when it is not on the board.</summary>
    public void Check(string playerId, int? answer, DateTimeOffset now)
    {
        if (Stage is not (TopStage.Answering or TopStage.Steal)) throw new TopRuleException("Not the time.");
        if (playerId != checker) throw new TopRuleException("Somebody else is checking.");
        if (answer is { } a && (a < 0 || a >= Answers || found.Contains(a))) throw new TopRuleException("Not an answer that is still hidden.");
        Said(answer, now);
    }

    /// <summary>The checker tapped the wrong thing: back to before it, also when it ended the round.</summary>
    public void Undo(string playerId, DateTimeOffset now)
    {
        if (before is not { } was) throw new TopRuleException("There is nothing to take back.");
        if (playerId != checker) throw new TopRuleException("Somebody else is checking.");
        for (var t = 0; t < gains.Length; t++) points[t] -= gains[t];
        (gains, before) = ([], null);
        (Stage, found, mistakes, speaker, news) = (was.Stage, was.Found, was.Mistakes, was.Speaker, was.News);
        deadline = now.AddSeconds(Stage == TopStage.Steal ? settings.StealSeconds : settings.AnswerSeconds);
    }

    /// <summary>The time for this step is up: nobody took the question, or nothing was said. Too early does nothing.</summary>
    public void TimeUp(DateTimeOffset now)
    {
        if (now < deadline) return;
        if (Stage == TopStage.Race)
        {
            inARow = 0; // the one whose question it was did not want it, so both can press again
            Finish();
        }
        else if (Stage is TopStage.Answering or TopStage.Steal) Said(null, now, inTime: false);
    }

    /// <summary>After a round's result: the next question, or the end.</summary>
    public void Next(DateTimeOffset now)
    {
        NeedStage(TopStage.Result);
        if (Round >= settings.Rounds) Stage = TopStage.Ended;
        else StartRound(now);
    }

    /// <summary>A player left for good; with one side left there is nobody to play against.</summary>
    public void Leave(string playerId, DateTimeOffset now)
    {
        if (Stage == TopStage.Ended || TeamOf(playerId) is null) return;
        gone.Add(playerId);
        if (teams.Count(t => t.Any(Here)) < 2)
        {
            Stage = TopStage.Ended;
            return;
        }
        before = null; // the one who spoke before may be the one who left
        if (Stage is not (TopStage.Answering or TopStage.Steal)) return;
        if (!teams[turn!.Value].Any(Here))
        {
            Finish();
            return;
        }
        if (checker == playerId) checker = Least(Others.Where(id => id != speaker), checks);
        if (speaker == playerId) speaker = Stage == TopStage.Steal ? Thief() : NextSpeaker();
        if (checker is null || speaker is null) Finish();
    }

    public void End() => Stage = TopStage.Ended;

    private void Split()
    {
        teams = Teams.Split(players.Select(p => p.Id), players.Length <= 3 ? players.Length : 2, random);
        points = new int[teams.Count];
    }

    private void StartRound(DateTimeOffset now)
    {
        Round++;
        (found, mistakes, turn, speaker, checker, news, before, gains) = ([], 0, null, null, null, null, null, []);
        Stage = TopStage.Race;
        opens = now.AddSeconds(settings.ReadSeconds);
        deadline = opens.AddSeconds(settings.RaceSeconds);
    }

    private void Said(int? answer, DateTimeOffset now, bool inTime = true)
    {
        before = new(Stage, found, mistakes, speaker, news);
        news = new(speaker!, answer, inTime);
        if (Stage == TopStage.Steal)
        {
            Finish(answer is null ? null : TeamOf(speaker!));
            if (answer is { } stolen) found = found.Add(stolen);
            return;
        }
        if (answer is { } a) found = found.Add(a);
        if (answer is null) mistakes++;
        if (found.Count == Answers) Finish();
        else if (mistakes < settings.Mistakes)
        {
            speaker = NextSpeaker();
            deadline = now.AddSeconds(settings.AnswerSeconds);
        }
        else if (Thief() is { } thief)
        {
            steals[thief] = steals.GetValueOrDefault(thief) + 1;
            speaker = thief;
            Stage = TopStage.Steal;
            deadline = now.AddSeconds(settings.StealSeconds);
        }
        else Finish(Others.Select(TeamOf).First()); // whoever is left has seen the answers, so they don't have to say one
    }

    /// <summary>The round is over: what was found goes to whoever found it, and the stake to <paramref name="thieves"/>.</summary>
    private void Finish(int? thieves = null)
    {
        gains = new int[teams.Count];
        if (turn is { } side) points[side] += gains[side] = Found;
        if (thieves is { } other) points[other] += gains[other] = Stake;
        speaker = null;
        Stage = TopStage.Result;
    }

    /// <summary>Who says the stolen answer: somebody who has not seen the board.</summary>
    private string? Thief() => Least(Others.Where(id => id != checker), steals);

    /// <summary>The next one on the answering side after whoever spoke, round and round.</summary>
    private string? NextSpeaker()
    {
        var side = teams[turn!.Value];
        var from = speaker is null ? 0 : side.IndexOf(speaker);
        return Enumerable.Range(1, side.Count).Select(i => side[(from + i) % side.Count]).FirstOrDefault(Here);
    }

    private static string? Least(IEnumerable<string> from, Dictionary<string, int> times) => from.MinBy(id => times.GetValueOrDefault(id));

    private bool MayPress(string playerId) =>
        players.Length > MinPlayers || lastPresser != playerId || inARow < MostInARow;

    private int? TeamOf(string playerId)
    {
        var t = teams.FindIndex(team => team.Contains(playerId));
        return t < 0 ? null : t;
    }

    private void NeedStage(TopStage stage)
    {
        if (Stage != stage) throw new TopRuleException("Not the time.");
    }

    public TopView ForPlayer(string playerId, Lang lang, DateTimeOffset now)
    {
        static int Seconds(TimeSpan left) => Math.Max(0, (int)Math.Ceiling(left.TotalSeconds));
        var open = Stage is TopStage.Result or TopStage.Ended;
        var sees = open || playerId == checker;
        var text = Question.TextFor(lang);
        var best = points.Max();
        return new(
            Stage,
            Round,
            settings.Rounds,
            Times,
            Stage == TopStage.Teams ? "" : text.Text,
            Stage == TopStage.Teams ? [] : [.. text.Options.Select((answer, i) =>
                new TopAnswer(sees || found.Contains(i) ? answer : null, PointsOf(i), found.Contains(i)))],
            Stage == TopStage.Steal ? Stake : Found,
            mistakes,
            settings.Mistakes,
            [.. teams.Select((t, i) => new MapTeam(i, [.. t], points[i]))],
            TeamOf(playerId),
            turn,
            speaker,
            checker,
            news,
            MayPress(playerId),
            before is not null && playerId == checker,
            [.. gains],
            Stage is TopStage.Race or TopStage.Answering or TopStage.Steal ? Seconds(deadline - now) : null,
            Stage == TopStage.Race ? Seconds(opens - now) : 0,
            Stage == TopStage.Ended ? [.. Enumerable.Range(0, teams.Count).Where(t => points[t] == best)] : []);
    }
}
