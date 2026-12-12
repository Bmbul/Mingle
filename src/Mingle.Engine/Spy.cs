using System.Collections.Immutable;

namespace Mingle.Engine;

/// <summary>Roles: everyone reads their card. Asking: one player at a time asks somebody one question. Voting: who is
/// a spy? Result: what the round brought, when the game goes on. LastGuess: a caught spy may still name the word.</summary>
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
/// <param name="Places">How many words the list shows: few enough to read on a phone.</param>
/// <param name="WithTwists">The players want twists.</param>
/// <param name="TwistFrom">The first round that can have one.</param>
/// <param name="Twists">The ones they can get; null for all.</param>
public sealed record SpySettings(int Rounds = 3, int BigGroup = 8, int BigRounds = 5, int QuestionSeconds = 60, int VoteSeconds = 45,
    int LastGuessSeconds = 30, int Places = 20, bool WithTwists = true, int TwistFrom = 2, SpyTwists? Twists = null)
{
    public int SpiesFor(int players) => players >= BigGroup ? 2 : 1;
    public int RoundsFor(int players) => players >= BigGroup ? BigRounds : Rounds;
}

/// <summary>A word on the list; "place" from when every word was one.</summary>
public sealed record SpyPlaceOption(string Id, string Name);

public sealed record SpyVote(string VoterId, string ForId);

/// <summary>Everything one player's screen needs; a spy's screen never gets the word before the end.</summary>
/// <param name="Spies">All the spies: for the spies themselves, and for everyone at the end.</param>
/// <param name="SpyCount">How many spies the game started with.</param>
/// <param name="Place">The secret word: for everyone but the spies, and for all at the end.</param>
/// <param name="Places">The words it could be, the same list for everyone.</param>
/// <param name="Order">This round's order of asking.</param>
/// <param name="Twist">This round's extra rule, if any.</param>
/// <param name="TargetId">Whom everyone asks, in <see cref="SpyTwist.SameTarget"/>.</param>
/// <param name="Cleared">Voted for, and not the spy.</param>
/// <param name="Votes">The last vote, once it is closed.</param>
/// <param name="Accused">Whom the last vote picked; null for a tie.</param>
/// <param name="Found">Spies everyone knows about: they are out of the questions and the votes.</param>
/// <param name="JustFound">The spy found last, in this round.</param>
/// <param name="Outcome">At the end; null when the game was stopped early.</param>
/// <param name="GuesserId">The spy who named a word this round.</param>
/// <param name="Guessed">The word they named.</param>
public sealed record SpyView(
    SpyStage Stage,
    int Round,
    int Rounds,
    bool IsSpy,
    ImmutableArray<string> Spies,
    int SpyCount,
    SpyPlaceOption? Place,
    ImmutableArray<SpyPlaceOption> Places,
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
    SpyPlaceOption? Guessed,
    int? SecondsLeft);

public sealed class SpyRuleException(string message) : Exception(message);

/// <summary>
/// «Լրտես» (Spy): everyone knows the word but the spy (two who know each other, in a big group). Each round everyone,
/// in a new order, asks one question out loud; then the group votes. A picked spy gets one last guess at the word;
/// picking somebody else only clears them, they play on. A spy can also name the word at any moment. The right one
/// wins for the spies, a wrong one gives that spy away. The group wins when every spy is found, the spies when one of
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
    private readonly Card place;
    private readonly ImmutableArray<Card> places;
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
    private string? guessed;
    private SpyOutcome? outcome;
    private DateTimeOffset deadline;

    public SpyStage Stage { get; private set; } = SpyStage.Roles;
    public int Round { get; private set; }

    /// <summary>A shorter list would hand the spy the word.</summary>
    public const int MinWords = 6;

    /// <param name="decks">The word comes from one of them, and so does the whole list: a list of one theme.</param>
    public SpyGame(IEnumerable<Player> players, IEnumerable<Deck> decks, SpySettings settings, int seed, CardFreshness? fresh = null)
    {
        this.players = [.. players];
        if (this.players.Length < MinPlayers) throw new SpyRuleException($"At least {MinPlayers} players are needed.");
        this.settings = settings;
        rounds = settings.RoundsFor(this.players.Length);
        random = new Random(seed);
        var langs = this.players.Select(p => p.Lang).Distinct().ToList();
        var lists = decks.Select(d => Words(d, langs)).Where(l => l.Length >= MinWords).ToList();
        if (lists.Count == 0) throw new SpyRuleException("These decks have too few words in everyone's language.");
        place = lists.SelectMany(l => l).OrderBy(c => (fresh ?? CardFreshness.None).Rank(c.Id)).ThenBy(_ => random.Next()).First();
        places = [.. lists.First(l => l.Contains(place)).Where(c => c != place).OrderBy(_ => random.Next()).Take(settings.Places - 1), place];
        spies = [.. this.players.Select(p => p.Id).OrderBy(_ => random.Next()).Take(settings.SpiesFor(this.players.Length))];
        twists = settings.WithTwists ? [.. Enum.GetValues<SpyTwist>().Where((settings.Twists ?? new()).Has).OrderBy(_ => random.Next())] : [];
    }

    /// <summary>A deck's words that everyone at the table can read.</summary>
    public static ImmutableArray<Card> Words(Deck deck, IReadOnlyCollection<Lang> langs) =>
        [.. deck.Cards.Where(c => c.Kind == CardKinds.SpyWord && langs.All(c.Supports))];

    /// <summary>For the one phone everybody shares, which has no spy's own screen.</summary>
    public bool IsSpy(string playerId) => spies.Contains(playerId);

    /// <summary>By the round's number, so a round played again keeps its twist.</summary>
    private SpyTwist? Twist => twists.IsEmpty || Round < settings.TwistFrom ? null : twists[(Round - settings.TwistFrom) % twists.Length];

    private bool InPlay(string playerId) => !found.Contains(playerId);

    public IEnumerable<string> PlayedCardIds => [place.Id];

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

    /// <summary>A spy names the place, at any moment after the start or when caught. Right wins; wrong gives them away.</summary>
    public void Guess(string playerId, string placeId, DateTimeOffset now)
    {
        if (Stage is SpyStage.Roles or SpyStage.Ended) throw new SpyRuleException("Not the time to guess.");
        if (!IsSpy(playerId) || !InPlay(playerId)) throw new SpyRuleException("Only a spy guesses.");
        if (Stage == SpyStage.LastGuess && playerId != accused) throw new SpyRuleException("The caught spy guesses now.");
        if (places.All(p => p.Id != placeId)) throw new SpyRuleException("Pick a place from the list.");
        (guesser, guessed) = (playerId, placeId);
        var cutShort = Stage is SpyStage.Asking or SpyStage.Voting;
        if (cutShort) votes.Clear();
        if (placeId == place.Id)
        {
            Finish(SpyOutcome.Named);
            return;
        }
        // Their own wrong guess cuts the round short, so the group plays it again: it must not cost them a vote.
        if (cutShort) Round--;
        if (Stage != SpyStage.LastGuess) accused = null;
        GiveAway(playerId);
    }

    /// <summary>The time for this step is up: on to the next one. Too early does nothing.</summary>
    public void TimeUp(DateTimeOffset now)
    {
        if (now < deadline) return;
        if (Stage == SpyStage.Asking) NextTurn(now);
        else if (Stage == SpyStage.Voting) CloseVote(now);
        else if (Stage == SpyStage.LastGuess) GiveAway(accused!);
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
        accused = justFound = guesser = guessed = null;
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
            Stage = SpyStage.LastGuess;
            deadline = now.AddMilliseconds(votes.Count * RevealVoteMs + RevealPauseMs).AddSeconds(settings.LastGuessSeconds);
            return;
        }
        if (picked is not null) cleared.Add(picked);
        EndRound();
    }

    private void GiveAway(string spy)
    {
        found.Add(spy);
        justFound = spy;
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
        SpyPlaceOption Option(Card c) => new(c.Id, c.TextFor(lang).Text);
        return new(
            Stage,
            Round,
            rounds,
            isSpy,
            over || isSpy ? spies : [],
            spies.Length,
            over || (!isSpy && players.Any(p => p.Id == playerId)) ? Option(place) : null,
            [.. places.Select(Option).OrderBy(p => p.Name, StringComparer.Ordinal)],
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
            guessed is null ? null : Option(places.First(p => p.Id == guessed)),
            Stage is SpyStage.Asking or SpyStage.Voting or SpyStage.LastGuess ? Math.Max(0, (int)Math.Ceiling((deadline - now).TotalSeconds)) : null);
    }
}
