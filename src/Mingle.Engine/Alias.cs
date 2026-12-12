using System.Collections.Immutable;

namespace Mingle.Engine;

/// <param name="Target">Points to win; the round is always finished, so every team has had as many turns.</param>
/// <param name="Seconds">One turn.</param>
/// <param name="SkipCost">Points a skipped word costs.</param>
public sealed record AliasSettings(int Target = 30, int Seconds = 60, int SkipCost = 1);

public enum AliasStage
{
    /// <summary>The phone goes to the next one to explain.</summary>
    Ready,
    Explaining,
    /// <summary>Time is up: any team may still guess the word on the screen.</summary>
    LastWord,
    /// <summary>The turn's words, to put right what was swiped the wrong way.</summary>
    Review,
    Ended,
}

/// <summary>A word of this turn and the team that guessed it, null when nobody did.</summary>
public sealed record AliasWord(Card Card, int? Team);

public sealed class AliasRuleException(string message) : InvalidOperationException(message);

/// <summary>
/// «Ալիաս», teams on one phone: one explains words without saying them, their team guesses as many as it can before
/// the time is up. The first team to reach the target wins.
/// </summary>
public sealed class AliasGame
{
    public const int MinPlayers = 4;
    public const int MinTeam = 2;
    public const int MaxTeams = 4;

    private readonly AliasSettings settings;
    private readonly ImmutableArray<Card> pool;
    private readonly Dictionary<Lang, Queue<Card>> queues = [];
    private readonly HashSet<string> played = [];
    private readonly List<AliasWord> words = [];
    private readonly int[] scores;
    private DateTimeOffset deadline;

    public ImmutableArray<ImmutableArray<Player>> Teams { get; }
    public AliasStage Stage { get; private set; } = AliasStage.Ready;
    /// <summary>From 1; in a round every team has one turn.</summary>
    public int Round { get; private set; } = 1;
    public int Team { get; private set; }
    /// <summary>The word on the screen.</summary>
    public Card? Word { get; private set; }

    public AliasGame(IEnumerable<IEnumerable<Player>> teams, IEnumerable<Card> cards, AliasSettings settings, int seed, CardFreshness? fresh = null)
    {
        Teams = [.. teams.Select(t => t.ToImmutableArray())];
        if (Teams.Length is < 2 or > MaxTeams || Teams.Any(t => t.Length < MinTeam)) throw new AliasRuleException($"2 to {MaxTeams} teams of at least {MinTeam} are needed.");
        this.settings = settings;
        var random = new Random(seed);
        pool = [.. cards.Where(c => c.Kind.Style == DeckStyle.Alias).DistinctBy(c => c.Id)
            .OrderBy((fresh ?? CardFreshness.None).Rank).ThenBy(_ => random.Next())];
        if (pool.IsEmpty) throw new AliasRuleException("There are no words.");
        scores = new int[Teams.Length];
    }

    /// <summary>Team members take turns explaining, round by round.</summary>
    public Player Explainer => Teams[Team][(Round - 1) % Teams[Team].Length];
    public IReadOnlyList<int> Scores => scores;
    public IReadOnlyList<AliasWord> Words => words;
    public IEnumerable<string> PlayedCardIds => played;
    public int SecondsLeft(DateTimeOffset now) => Math.Max(0, (int)Math.Ceiling((deadline - now).TotalSeconds));

    /// <summary>More than one when they are level at the end of a game stopped early.</summary>
    public ImmutableArray<int> Winners =>
        Stage == AliasStage.Ended && scores.Max() > 0 ? [.. Enumerable.Range(0, scores.Length).Where(t => scores[t] == scores.Max())] : [];

    public void Begin(DateTimeOffset now)
    {
        Need(AliasStage.Ready);
        words.Clear();
        Deal();
        deadline = now.AddSeconds(settings.Seconds);
        Stage = AliasStage.Explaining;
    }

    public void Guessed() => Answer(Team);

    public void Skip() => Answer(null);

    private void Answer(int? team)
    {
        Need(AliasStage.Explaining);
        words.Add(new AliasWord(Word!, team));
        Deal();
    }

    /// <summary>Too early does nothing.</summary>
    public void TimeUp(DateTimeOffset now)
    {
        if (Stage == AliasStage.Explaining && now >= deadline) Stage = AliasStage.LastWord;
    }

    /// <summary>Who guessed the word left on the screen; nobody costs nothing, as the time ran out.</summary>
    public void LastWord(int? team)
    {
        Need(AliasStage.LastWord);
        if (team is { } t && (t < 0 || t >= Teams.Length)) throw new AliasRuleException("No such team.");
        if (team is not null) words.Add(new AliasWord(Word!, team));
        Word = null;
        Stage = AliasStage.Review;
    }

    /// <summary>Swiped the wrong way: guessed becomes skipped, skipped becomes guessed by the team whose turn it is.</summary>
    public void Flip(int index)
    {
        Need(AliasStage.Review);
        words[index] = words[index] with { Team = words[index].Team is null ? Team : null };
    }

    /// <summary>What this turn gives a team.</summary>
    public int TurnPoints(int team) =>
        words.Count(w => w.Team == team) - (team == Team ? words.Count(w => w.Team is null) * settings.SkipCost : 0);

    /// <summary>The turn counts; the next team's turn, or the end once a round is over and one team is ahead at the target.</summary>
    public void Accept()
    {
        Need(AliasStage.Review);
        // Never below zero: a bad turn should not leave a team with nothing to play for.
        for (var t = 0; t < scores.Length; t++) scores[t] = Math.Max(0, scores[t] + TurnPoints(t));
        words.Clear();
        Stage = AliasStage.Ready;
        if (Team < Teams.Length - 1)
        {
            Team++;
            return;
        }
        var best = scores.Max();
        if (best >= settings.Target && scores.Count(s => s == best) == 1)
        {
            Stage = AliasStage.Ended;
            return;
        }
        Team = 0;
        Round++;
    }

    public void End() => Stage = AliasStage.Ended;

    // Words come in the explainer's language when the decks have any in it. They start over once all have been played.
    private void Deal()
    {
        var lang = Explainer.Lang;
        if (!queues.TryGetValue(lang, out var queue) || queue.Count == 0)
        {
            var own = pool.Where(c => c.Supports(lang)).ToList();
            queues[lang] = queue = new Queue<Card>(own.Count > 0 ? own : pool);
        }
        Word = queue.Dequeue();
        played.Add(Word.Id);
    }

    private void Need(AliasStage stage)
    {
        if (Stage != stage) throw new AliasRuleException("Not the time.");
    }
}
