using System.Collections.Immutable;

namespace Mingle.Engine;

/// <summary>Roles: everyone reads their card. Asking: one player at a time asks somebody one question. Voting: who is
/// a spy? Result: what the round brought, when the game goes on. LastGuess: a spy, caught or sure of
/// it, says the word out loud and the others judge it.</summary>
public enum SpyStage { Roles, Asking, Voting, Result, LastGuess, Ended }

/// <summary>Survived and Named: the spies won. Found: the group got them all.</summary>
public enum SpyOutcome { Survived, Named, Found }

/// <summary>A round's extra rule. SameTarget: everyone asks the same player. AnswerFirst: the asker answers their own question first.</summary>
public enum SpyTwist { OneWord, YesNo, QuestionBack, Quick, SameTarget, AnswerFirst }

/// <summary>Which twists are in the mix.</summary>
public sealed record SpyTwists(bool OneWord = true, bool YesNo = true, bool QuestionBack = true, bool Quick = true, bool SameTarget = true, bool AnswerFirst = true)
{
    public bool Has(SpyTwist twist) => twist switch
    {
        SpyTwist.OneWord => OneWord,
        SpyTwist.YesNo => YesNo,
        SpyTwist.QuestionBack => QuestionBack,
        SpyTwist.Quick => Quick,
        SpyTwist.SameTarget => SameTarget,
        _ => AnswerFirst,
    };

    public bool Any() => Enum.GetValues<SpyTwist>().Any(Has);
}

/// <summary>The number of players sets the spies and the rounds; setup asks only about the twists.</summary>
/// <param name="BigGroup">From this many players there are two spies and <paramref name="BigRounds"/> rounds to find them.</param>
/// <param name="WithTwists">The players want twists.</param>
/// <param name="TwistFrom">The first round that can have one.</param>
/// <param name="Twists">The ones they can get; null for all.</param>
public sealed record SpySettings(int Rounds = 3, int BigGroup = 8, int BigRounds = 5, int QuestionSeconds = 60, int VoteSeconds = 45,
    int LastGuessSeconds = 30, bool WithTwists = true, int TwistFrom = 2, SpyTwists? Twists = null)
{
    public int SpiesFor(int players) => players >= BigGroup ? 2 : 1;
    public int RoundsFor(int players) => players >= BigGroup ? BigRounds : Rounds;
}

public sealed record SpyVote(string VoterId, string ForId);

/// <summary>Everything one player's screen needs; a spy's screen never gets the word before the end.</summary>
/// <param name="Spies">All the spies: for the spies themselves, and for everyone at the end.</param>
/// <param name="SpyCount">How many spies the game started with.</param>
/// <param name="Word">The secret word: for everyone but the spies, and for all at the end.</param>
/// <param name="Order">This round's order of asking.</param>
/// <param name="Twist">This round's extra rule, if any.</param>
/// <param name="TargetId">Whom everyone asks, in <see cref="SpyTwist.SameTarget"/>.</param>
/// <param name="Cleared">Voted for, and not the spy.</param>
/// <param name="Votes">The last vote, once it is closed.</param>
/// <param name="Accused">Whom the last vote picked; null for a tie.</param>
/// <param name="Found">Spies everyone knows about: they are out of the questions and the votes.</param>
/// <param name="JustFound">The spy found last, in this round.</param>
/// <param name="Outcome">At the end; null when the game was stopped early.</param>
/// <param name="GuesserId">The spy saying the word, or who said it this round.</param>
/// <param name="SaidWrong">They said a wrong one, rather than nothing in time.</param>
public sealed record SpyView(
    SpyStage Stage,
    int Round,
    int Rounds,
    bool IsSpy,
    ImmutableArray<string> Spies,
    int SpyCount,
    string? Word,
    ImmutableArray<string> ReadyIds,
    ImmutableArray<string> Order,
    string? AskerId,
    SpyTwist? Twist,
    string? TargetId,
    ImmutableArray<string> Cleared,
    ImmutableArray<string> VotedIds,
    string? MyVote,
    ImmutableArray<SpyVote> Votes,
    string? Accused,
    ImmutableArray<string> Found,
    string? JustFound,
    SpyOutcome? Outcome,
    string? GuesserId,
    bool SaidWrong,
    int? SecondsLeft);

public sealed class SpyRuleException(string message) : Exception(message);

/// <summary>
/// «Լրտես» (Spy): everyone knows the word but the spy (two who know each other, in a big group). Each round everyone,
/// in a new order, asks one question out loud; then the group votes. A picked spy gets one last guess at the word;
/// picking somebody else only clears them, they play on. A spy can also say the word at any moment. The others
/// know it, so they judge what was said: the right word wins for the spies, a wrong one gives that spy away. The group wins when every spy is found, the spies when one of
/// them outlives the last vote. Online everyone votes on their own phone; on one phone the group agrees and calls
/// <see cref="Accuse"/>. Not thread-safe.
/// </summary>
public sealed class SpyGame : IPlaysCards
{
    public const int MinPlayers = 3;

    /// <summary>The screens show the votes one by one, then hold their breath; the caught spy's clock waits for that.</summary>
    public const int RevealVoteMs = 600;
    public const int RevealPauseMs = 2500;

    private readonly ImmutableArray<Player> players;
    private readonly SpySettings settings;
    private readonly int rounds;
    private readonly Random random;
    private readonly Card word;
    private readonly ImmutableArray<string> spies;
    private readonly HashSet<string> found = [];
    private readonly HashSet<string> ready = [];
    private readonly HashSet<string> cleared = [];
    private readonly Dictionary<string, string> votes = [];
    private ImmutableArray<string> order = [];
    private int turn;
    private readonly ImmutableArray<SpyTwist> twists;
    private string? target;
    private string? accused;
    private string? justFound;
    private string? guesser;
    private bool saidWrong;
    private SpyOutcome? outcome;
    private DateTimeOffset deadline;

    public SpyStage Stage { get; private set; } = SpyStage.Roles;
    public int Round { get; private set; }

    public SpyGame(IEnumerable<Player> players, IEnumerable<Card> cards, SpySettings settings, int seed, CardFreshness? fresh = null)
    {
        this.players = [.. players];
        if (this.players.Length < MinPlayers) throw new SpyRuleException($"At least {MinPlayers} players are needed.");
        this.settings = settings;
        rounds = settings.RoundsFor(this.players.Length);
        random = new Random(seed);
        var langs = this.players.Select(p => p.Lang).Distinct().ToList();
        word = cards.Where(c => c.Kind == CardKinds.SpyWord && langs.All(c.Supports))
            .OrderBy(c => (fresh ?? CardFreshness.None).Rank(c.Id)).ThenBy(_ => random.Next()).FirstOrDefault()
            ?? throw new SpyRuleException("These decks have no words in everyone's language.");
        spies = [.. this.players.Select(p => p.Id).OrderBy(_ => random.Next()).Take(settings.SpiesFor(this.players.Length))];
        twists = settings.WithTwists ? [.. Enum.GetValues<SpyTwist>().Where((settings.Twists ?? new()).Has).OrderBy(_ => random.Next())] : [];
    }

    /// <summary>For the one phone everybody shares, which has no spy's own screen.</summary>
    public bool IsSpy(string playerId) => spies.Contains(playerId);

    /// <summary>By the round's number, so a round played again keeps its twist.</summary>
    private SpyTwist? Twist => twists.IsEmpty || Round < settings.TwistFrom ? null : twists[(Round - settings.TwistFrom) % twists.Length];

    private bool InPlay(string playerId) => !found.Contains(playerId);

    public IEnumerable<string> PlayedCardIds => [word.Id];

    /// <summary>Read my card; the questions start when everyone has.</summary>
    public void Ready(string playerId, DateTimeOffset now)
    {
        if (Stage != SpyStage.Roles) throw new SpyRuleException("The game has started.");
        Known(playerId);
        ready.Add(playerId);
        if (ready.Count == players.Length) Begin(now);
    }

    /// <summary>Start without waiting for everyone to say they are ready.</summary>
    public void Begin(DateTimeOffset now)
    {
        if (Stage != SpyStage.Roles) throw new SpyRuleException("The game has started.");
        StartRound(now);
    }

    /// <summary>The asker is done, before their minute is over.</summary>
    public void Asked(string playerId, DateTimeOffset now)
    {
        if (Stage != SpyStage.Asking) throw new SpyRuleException("Not the time to ask.");
        if (order[turn] != playerId) throw new SpyRuleException("Not your turn.");
        NextTurn(now);
    }

    /// <summary>Who I think the spy is; can change until everyone has voted.</summary>
    public void Vote(string playerId, string targetId, DateTimeOffset now)
    {
        if (Stage != SpyStage.Voting) throw new SpyRuleException("Not the time to vote.");
        Known(playerId);
        if (!InPlay(playerId)) throw new SpyRuleException("A found spy does not vote.");
        CheckSuspect(targetId);
        if (playerId == targetId) throw new SpyRuleException("Vote for somebody else.");
        votes[playerId] = targetId;
        if (votes.Count == players.Length - found.Count) CloseVote(now);
    }

    /// <summary>On one phone: whom the group picked together, null when they could not agree.</summary>
    public void Accuse(string? targetId, DateTimeOffset now)
    {
        if (Stage != SpyStage.Voting) throw new SpyRuleException("Not the time to vote.");
        if (targetId is not null) CheckSuspect(targetId);
        Decide(targetId, now);
    }

    /// <summary>A spy is sure of the word and says it out loud now.</summary>
    public void Claim(string playerId, DateTimeOffset now)
    {
        if (Stage is not (SpyStage.Asking or SpyStage.Voting)) throw new SpyRuleException("Not the time to guess.");
        if (!IsSpy(playerId) || !InPlay(playerId)) throw new SpyRuleException("Only a spy guesses.");
        votes.Clear();
        accused = null;
        guesser = playerId;
        Stage = SpyStage.LastGuess;
        deadline = now.AddSeconds(settings.LastGuessSeconds);
    }

    /// <summary>Whether the spy said the right word. Online the first of the others to tap decides; one phone has no
    /// <paramref name="playerId"/>, the group agrees.</summary>
    public void Judge(string? playerId, bool right)
    {
        if (Stage != SpyStage.LastGuess) throw new SpyRuleException("Nobody is saying the word.");
        if (playerId is not null)
        {
            Known(playerId);
            if (IsSpy(playerId)) throw new SpyRuleException("The others judge the word.");
        }
        saidWrong = !right;
        if (right) Finish(SpyOutcome.Named);
        else GiveAway();
    }

    /// <summary>The time for this step is up: on to the next one. Too early does nothing.</summary>
    public void TimeUp(DateTimeOffset now)
    {
        if (now < deadline) return;
        if (Stage == SpyStage.Asking) NextTurn(now);
        else if (Stage == SpyStage.Voting) CloseVote(now);
        else if (Stage == SpyStage.LastGuess) GiveAway();
    }

    /// <summary>After the result: the next round.</summary>
    public void Next(DateTimeOffset now)
    {
        if (Stage != SpyStage.Result) throw new SpyRuleException("Not the time.");
        StartRound(now);
    }

    public void End() => Stage = SpyStage.Ended;

    private void StartRound(DateTimeOffset now)
    {
        Round++;
        order = [.. players.Select(p => p.Id).Where(InPlay).OrderBy(_ => random.Next())];
        turn = 0;
        target = Twist == SpyTwist.SameTarget ? order[random.Next(order.Length)] : null;
        votes.Clear();
        accused = justFound = guesser = null;
        saidWrong = false;
        Stage = SpyStage.Asking;
        deadline = now.AddSeconds(settings.QuestionSeconds);
    }

    private void NextTurn(DateTimeOffset now)
    {
        turn++;
        if (turn < order.Length)
        {
            deadline = now.AddSeconds(settings.QuestionSeconds);
            return;
        }
        Stage = SpyStage.Voting;
        deadline = now.AddSeconds(settings.VoteSeconds);
    }

    private void CloseVote(DateTimeOffset now)
    {
        var top = votes.Values.GroupBy(id => id).OrderByDescending(g => g.Count()).Take(2).ToList();
        Decide(top.Count == 0 || (top.Count == 2 && top[0].Count() == top[1].Count()) ? null : top[0].Key, now);
    }

    private void Decide(string? picked, DateTimeOffset now)
    {
        accused = picked;
        if (picked is not null && IsSpy(picked))
        {
            guesser = picked;
            Stage = SpyStage.LastGuess;
            deadline = now.AddMilliseconds(votes.Count * RevealVoteMs + RevealPauseMs).AddSeconds(settings.LastGuessSeconds);
            return;
        }
        if (picked is not null) cleared.Add(picked);
        EndRound();
    }

    private void GiveAway()
    {
        // Nobody was voted for: the spy spoke up and cut the round short, so the group plays it again and loses no vote.
        if (accused is null) Round--;
        justFound = guesser;
        found.Add(guesser!);
        EndRound();
    }

    private void EndRound()
    {
        if (found.Count == spies.Length) Finish(SpyOutcome.Found);
        else if (Round >= rounds) Finish(SpyOutcome.Survived);
        else Stage = SpyStage.Result;
    }

    private void Finish(SpyOutcome how)
    {
        outcome = how;
        Stage = SpyStage.Ended;
    }

    private void Known(string playerId)
    {
        if (players.All(p => p.Id != playerId)) throw new SpyRuleException("Not a player in this game.");
    }

    private void CheckSuspect(string id)
    {
        Known(id);
        if (cleared.Contains(id) || !InPlay(id)) throw new SpyRuleException("We know who they are.");
    }

    public SpyView ForPlayer(string playerId, Lang lang, DateTimeOffset now)
    {
        var over = Stage == SpyStage.Ended;
        var isSpy = IsSpy(playerId);
        return new(
            Stage,
            Round,
            rounds,
            isSpy,
            over || isSpy ? spies : [],
            spies.Length,
            over || (!isSpy && players.Any(p => p.Id == playerId)) ? word.TextFor(lang).Text : null,
            [.. ready],
            order,
            Stage == SpyStage.Asking ? order[turn] : null,
            Stage == SpyStage.Asking ? Twist : null,
            Stage == SpyStage.Asking ? target : null,
            [.. cleared],
            [.. votes.Keys],
            votes.GetValueOrDefault(playerId),
            Stage is SpyStage.Result or SpyStage.LastGuess or SpyStage.Ended ? [.. votes.Select(v => new SpyVote(v.Key, v.Value))] : [],
            accused,
            [.. found],
            justFound,
            outcome,
            guesser,
            saidWrong,
            Stage is SpyStage.Asking or SpyStage.Voting or SpyStage.LastGuess ? Math.Max(0, (int)Math.Ceiling((deadline - now).TotalSeconds)) : null);
    }
}
