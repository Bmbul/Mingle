using System.Collections.Immutable;

namespace Mingle.Engine;

/// <param name="Target">Points to win; the round is always finished, so every team has had as many turns.</param>
/// <param name="Seconds">One turn.</param>
/// <param name="SkipCost">Points a skipped word costs.</param>
/// <param name="Turns">On your forehead: turns each player has; the target and the skip cost do not count there.</param>
public sealed record AliasSettings(int Target = 30, int Seconds = 60, int SkipCost = 1, AliasWay Way = AliasWay.Teams, int Turns = 2);

/// <summary>
/// Teams, or «On your forehead», where one player guesses the word everyone else sees: they explain it, act it out,
/// or each word says which. Unheard is teams where the guessers wear headphones with loud music and read the word off the lips.
/// </summary>
public enum AliasWay { Teams, Explain, Act, Mix, Unheard }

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
/// the time is up. The first team to reach the target wins. «On your forehead» is the same turns with every player a
/// team of one, who guesses instead of explaining; most words after everyone's turns wins.
/// </summary>
public sealed class AliasGame
{
    public const int MinPlayers = 4;
    public const int MinTeam = 2;
    public const int MaxTeams = 4;

    private readonly AliasSettings settings;
    private readonly ImmutableArray<Card> pool;
    private readonly Dictionary<(Lang, string?), Queue<Card>> queues = [];
    private readonly Random random;
    private Deck? theme;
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
    public bool Forehead => !InTeams(settings.Way);
    public static bool InTeams(AliasWay way) => way is AliasWay.Teams or AliasWay.Unheard;
    /// <summary>On your forehead: this word is acted out, without talking.</summary>
    public bool Acted { get; private set; }

    public AliasGame(IEnumerable<IEnumerable<Player>> teams, IEnumerable<Card> cards, AliasSettings settings, int seed, CardFreshness? fresh = null)
    {
        Teams = [.. teams.Select(t => t.ToImmutableArray())];
        this.settings = InTeams(settings.Way) ? settings : settings with { SkipCost = 0 };
        if (Forehead ? Teams.Length < 2 || Teams.Any(t => t.Length != 1) : Teams.Length is < 2 or > MaxTeams || Teams.Any(t => t.Length < MinTeam))
            throw new AliasRuleException(Forehead ? "2 players or more, each on their own." : $"2 to {MaxTeams} teams of at least {MinTeam} are needed.");
        random = new Random(seed);
        pool = [.. cards.Where(c => c.Kind.Style == DeckStyle.Alias).DistinctBy(c => c.Id)
            .OrderBy((fresh ?? CardFreshness.None).Rank).ThenBy(_ => random.Next())];
        if (pool.IsEmpty) throw new AliasRuleException("There are no words.");
        scores = new int[Teams.Length];
    }

    /// <summary>Team members take turns explaining, round by round; on your forehead, the one who guesses.</summary>
    public Player Explainer => Teams[Team][(Round - 1) % Teams[Team].Length];
    public IReadOnlyList<int> Scores => scores;
    public IReadOnlyList<AliasWord> Words => words;
    public IEnumerable<string> PlayedCardIds => played;
    public int SecondsLeft(DateTimeOffset now) => Math.Max(0, (int)Math.Ceiling((deadline - now).TotalSeconds));

    /// <summary>More than one when they are level at the end of a game stopped early.</summary>
    public ImmutableArray<int> Winners =>
        Stage == AliasStage.Ended && scores.Max() > 0 ? [.. Enumerable.Range(0, scores.Length).Where(t => scores[t] == scores.Max())] : [];

    /// <param name="theme">The only deck this turn's words come from; null for all of them.</param>
    public void Begin(DateTimeOffset now, Deck? theme = null)
    {
        Need(AliasStage.Ready);
        this.theme = theme;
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
        if (Stage != AliasStage.Explaining || now < deadline) return;
        Stage = AliasStage.LastWord;
        if (Forehead) LastWord(null); // nobody else is guessing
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
        if (Forehead ? Round >= settings.Turns : best >= settings.Target && scores.Count(s => s == best) == 1)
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
        if (!queues.TryGetValue((lang, theme?.Id), out var queue) || queue.Count == 0)
        {
            var from = theme is null ? pool : [.. pool.Where(theme.Cards.Contains)];
            var own = from.Where(c => c.Supports(lang)).ToList();
            queues[(lang, theme?.Id)] = queue = new Queue<Card>(own.Count > 0 ? own : from.IsEmpty ? pool : from);
        }
        Acted = settings.Way == AliasWay.Act || settings.Way == AliasWay.Mix && random.Next(2) == 0;
        Word = queue.Dequeue();
        played.Add(Word.Id);
    }

    private void Need(AliasStage stage)
    {
        if (Stage != stage) throw new AliasRuleException("Not the time.");
    }
}
