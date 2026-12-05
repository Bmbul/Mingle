using System.Collections.Immutable;

namespace Mingle.Engine;

public enum CodeStage { Setting, Answering, Moving, Results, Ended }

/// <summary>What a right answer buys: hide one of your digits this round, see where a matching digit sits, or how
/// many are in their place.</summary>
public enum CodeReward { Shield, Spot, Count }

/// <summary>A clue about the other code, every second round: yes/no ones (<see cref="CodeClue.Value"/> 1 or 0) and
/// counts.</summary>
public enum CodeClueKind { RepeatFirstHalf, RepeatLastHalf, MiddleMatch, FirstBigger, Sum, EvenCount }

public sealed record CodeClue(CodeClueKind Kind, int Value);

/// <summary>«Կոդը» has no options yet: four digits, two players.</summary>
public sealed record CodeSettings;

/// <summary>
/// One player's move. Exactly one of <paramref name="Guess"/> (all four digits) or <paramref name="Check"/> (one digit).
/// </summary>
/// <param name="Rewards">What the right answer buys this round (at most as many as earned).</param>
/// <param name="Shield">With <see cref="CodeReward.Shield"/>: the place of my own code that tells nothing this round.</param>
/// <param name="Lock">Once a game: a place of the other code they can no longer change.</param>
/// <param name="NewCode">After a wrong answer of theirs on a stakes round: my code with at most two places changed.</param>
public sealed record CodeMove(string? Guess, int? Check, ImmutableArray<CodeReward> Rewards, int? Shield = null, int? Lock = null, string? NewCode = null);

/// <summary>What one move told a player.</summary>
/// <param name="Matches">For a guess: how many of its digits are in the code (anywhere).</param>
/// <param name="Has">For a check: whether the digit is in the code.</param>
/// <param name="Spot">The 📍 reward: one place the guess (or the checked digit) has right, -1 when there is none.</param>
/// <param name="Exact">The 🎯 reward: how many places are right (for a check: how many times the digit is there).</param>
/// <param name="Shielded">The other hid one of their digits from this move.</param>
/// <param name="Changed">The other changed their code before this move.</param>
public sealed record CodeTurn(int Round, string? Guess, int? Check, int? Matches, bool? Has, int? Spot, int? Exact,
    CodeClue? Clue, bool Shielded, bool Changed, bool Cracked);

/// <summary>The round's question: <paramref name="Text"/> names the other player, <paramref name="AboutMe"/> me.</summary>
public sealed record CodeQuestion(bool Rank, string Text, string AboutMe, ImmutableArray<string> Options);

/// <summary>How the question went, from my side: my guess at their answer, and theirs at mine.</summary>
public sealed record CodeAnswers(ImmutableArray<int> TheirAnswer, ImmutableArray<int> MyGuess, int Rewards,
    ImmutableArray<int> MyAnswer, ImmutableArray<int> TheirGuess, bool TheyRight);

/// <param name="Theirs">Their code as I know it: a digit where it was revealed, '•' elsewhere; all of it at the end.</param>
/// <param name="MineKnown">The places of my code they have seen (sudden death).</param>
/// <param name="MineLocked">The place of my code they locked, if any.</param>
/// <param name="MyLock">The place of their code I locked, if any.</param>
/// <param name="Stakes">This round's wrong answer lets the other change two of their digits.</param>
/// <param name="MayChange">I may change two of my digits this round (they answered wrong on a stakes round).</param>
/// <param name="TheirLast">Their move on my code last round, to see how close they are.</param>
public sealed record CodeView(
    CodeStage Stage,
    int Round,
    int Digits,
    string? MyCode,
    string Theirs,
    ImmutableArray<int> MineKnown,
    int? MineLocked,
    int? MyLock,
    bool Stakes,
    bool SuddenDeath,
    CodeQuestion? Question,
    CodeAnswers? Answers,
    bool MayChange,
    ImmutableArray<string> DoneIds,
    ImmutableArray<CodeTurn> History,
    CodeTurn? TheirLast,
    ImmutableArray<string> WinnerIds);

public sealed class CodeRuleException(string message) : Exception(message);

/// <summary>
/// «Կոդը», a game for two: each keeps a secret four-digit code and cracks the other's. Every round both answer a
/// question about each other (four answers to pick from, or four things to order; the one it is about answers first,
/// secretly), then make one move: guess the whole code ("2 match") or check one digit ("is there a 7?"). A right
/// answer buys a reward: hide one of your digits from their move, see where a matching digit sits, or how many are
/// in place; an exact order buys two. Every second round brings a clue about the other code; on every fourth a wrong
/// answer lets the other change two of their digits. Once a game each may lock a place of the other code so it can
/// no longer change. From round 9, one more digit of each code opens every round. Cracking the code wins.
/// Not thread-safe: a room calls it under its lock.
/// </summary>
public sealed class CodeGame : IPlaysCards
{
    public const int Players = 2;
    public const int Digits = 4;
    public const int ClueEvery = 2;
    public const int StakesEvery = 4;
    public const int SuddenDeathFrom = 9;
    public const int MaxChanged = 2;

    private sealed class Side(Player player)
    {
        public Player Player { get; } = player;
        public string? Code;
        public ImmutableArray<int>? AboutMe;     // my answer to the question about me
        public ImmutableArray<int>? GuessOther;  // my guess at the other's answer
        public int Rewards;
        public bool Right;
        public bool MayChange;
        public CodeMove? Move;
        public bool Ready;
        public int? MyLock;                      // a place of the other code I locked
        public readonly HashSet<int> Known = []; // places of my code the other sees
        public readonly List<CodeTurn> History = [];
    }

    private readonly ImmutableArray<Side> sides;
    private readonly ImmutableArray<Card> cards;
    private readonly Random random;
    private Card? card;

    public CodeStage Stage { get; private set; } = CodeStage.Setting;
    public int Round { get; private set; }

    public CodeGame(IEnumerable<Player> players, IEnumerable<Card> pool, int seed, CardFreshness? fresh = null)
    {
        var list = players.ToImmutableArray();
        if (list.Length != Players) throw new CodeRuleException("This game is for two players.");
        sides = [.. list.Select(p => new Side(p))];
        random = new Random(seed);
        cards = [.. pool.Where(c => c.Kind.Style == DeckStyle.Code && c.Texts.Values.All(t => t.Options.Length == 4))
            .DistinctBy(c => c.Id).Freshest(fresh, random)];
        if (cards.IsEmpty) throw new CodeRuleException("The chosen decks have no questions for this game.");
    }

    /// <summary>The questions asked so far.</summary>
    public IEnumerable<string> PlayedCardIds => cards.Take(Math.Min(Round, cards.Length)).Select(c => c.Id);

    public bool Stakes => Round > 0 && Round % StakesEvery == 0;
    public bool SuddenDeath => Round >= SuddenDeathFrom;

    public void SetCode(string playerId, string code)
    {
        if (Stage != CodeStage.Setting) throw new CodeRuleException("The codes are set already.");
        if (!IsCode(code)) throw new CodeRuleException($"A code is {Digits} digits.");
        Me(playerId).Code = code;
        if (sides.All(s => s.Code is not null)) StartRound();
    }

    /// <summary>My answer to the question about me, and my guess at theirs: one choice (0–3), or all four in order.</summary>
    public void Answer(string playerId, IReadOnlyList<int> aboutMe, IReadOnlyList<int> guessOther)
    {
        if (Stage != CodeStage.Answering) throw new CodeRuleException("Not the time to answer.");
        var me = Me(playerId);
        if (!Valid(aboutMe) || !Valid(guessOther)) throw new CodeRuleException(IsRank ? "Put all four in order." : "Pick one answer.");
        me.AboutMe = [.. aboutMe];
        me.GuessOther = [.. guessOther];
        if (!sides.All(s => s.AboutMe is not null)) return;

        foreach (var s in sides)
        {
            var other = Other(s);
            s.Rewards = Rewards(s.GuessOther!.Value, other.AboutMe!.Value);
            s.Right = s.Rewards > 0;
        }
        foreach (var s in sides) Other(s).MayChange = Stakes && !s.Right;
        Stage = CodeStage.Moving;
    }

    public void Move(string playerId, CodeMove move)
    {
        if (Stage != CodeStage.Moving) throw new CodeRuleException("Not the time to move.");
        var me = Me(playerId);
        var other = Other(me);
        if ((move.Guess is null) == (move.Check is null)) throw new CodeRuleException("Guess the code or check one digit.");
        if (move.Guess is { } g && !IsCode(g)) throw new CodeRuleException($"A guess is {Digits} digits.");
        if (move.Check is { } c && c is < 0 or > 9) throw new CodeRuleException("Check a digit from 0 to 9.");
        var rewards = move.Rewards.IsDefault ? [] : move.Rewards;
        if (rewards.Length > me.Rewards || rewards.Distinct().Count() != rewards.Length) throw new CodeRuleException("Not that many rewards.");
        if (rewards.Contains(CodeReward.Shield) != move.Shield.HasValue) throw new CodeRuleException("Pick the digit to hide.");
        if (move.Shield is { } shield && shield is < 0 or >= Digits) throw new CodeRuleException("No such place.");
        if (move.Lock is { } lockAt && (me.MyLock is not null || lockAt is < 0 or >= Digits)) throw new CodeRuleException("You can lock once.");
        if (move.NewCode is { } newCode)
        {
            if (!me.MayChange) throw new CodeRuleException("You can't change your code now.");
            if (!IsCode(newCode)) throw new CodeRuleException($"A code is {Digits} digits.");
            var changed = Enumerable.Range(0, Digits).Where(i => newCode[i] != me.Code![i]).ToList();
            if (changed.Count > MaxChanged) throw new CodeRuleException($"Change at most {MaxChanged} places.");
            if (changed.Any(i => other.MyLock == i || me.Known.Contains(i))) throw new CodeRuleException("That place is locked.");
        }
        me.Move = move with { Rewards = rewards };
        if (sides.All(s => s.Move is not null)) Resolve();
    }

    /// <summary>Both read their results; when both are ready, the next round starts.</summary>
    public void Next(string playerId)
    {
        if (Stage != CodeStage.Results) throw new CodeRuleException("Not the time.");
        Me(playerId).Ready = true;
        if (sides.All(s => s.Ready)) StartRound();
    }

    public void End() => Stage = CodeStage.Ended;

    private void Resolve()
    {
        var changed = new HashSet<Side>();
        foreach (var s in sides)
        {
            if (s.Move!.Lock is { } lockAt) s.MyLock = lockAt;
            if (s.Move.NewCode is { } code && code != s.Code) { s.Code = code; changed.Add(s); }
        }
        foreach (var s in sides)
        {
            var other = Other(s);
            var move = s.Move!;
            int? hidden = other.Move!.Shield;
            var code = other.Code!;
            var places = Enumerable.Range(0, Digits).Where(i => i != hidden).ToList();
            int? matches = null, spot = null, exact = null;
            bool? has = null;
            if (move.Guess is { } guess)
            {
                matches = places.Select(i => code[i]).GroupBy(d => d)
                    .Sum(d => Math.Min(d.Count(), guess.Count(x => x == d.Key)));
                var right = places.Where(i => guess[i] == code[i]).ToList();
                if (move.Rewards.Contains(CodeReward.Spot)) spot = right.Count == 0 ? -1 : right[random.Next(right.Count)];
                if (move.Rewards.Contains(CodeReward.Count)) exact = right.Count;
            }
            else
            {
                var digit = (char)('0' + move.Check!.Value);
                var at = places.Where(i => code[i] == digit).ToList();
                has = at.Count > 0;
                if (move.Rewards.Contains(CodeReward.Spot)) spot = at.Count == 0 ? -1 : at[random.Next(at.Count)];
                if (move.Rewards.Contains(CodeReward.Count)) exact = at.Count;
            }
            var clue = Round % ClueEvery == 0 ? ClueAbout(code, move.Guess ?? s.History.LastOrDefault(h => h.Guess is not null)?.Guess) : null;
            if (SuddenDeath)
            {
                var closed = Enumerable.Range(0, Digits).Where(i => !other.Known.Contains(i)).ToList();
                if (closed.Count > 0) other.Known.Add(closed[random.Next(closed.Count)]);
            }
            s.History.Add(new CodeTurn(Round, move.Guess, move.Check, matches, has, spot, exact, clue,
                hidden.HasValue, changed.Contains(other), move.Guess == code));
        }
        Stage = sides.Any(s => s.History[^1].Cracked) ? CodeStage.Ended : CodeStage.Results;
    }

    private CodeClue ClueAbout(string code, string? lastGuess)
    {
        var kinds = Enum.GetValues<CodeClueKind>().Where(k => k != CodeClueKind.MiddleMatch || lastGuess is not null).ToList();
        var kind = kinds[random.Next(kinds.Count)];
        var half = Digits / 2;
        return kind switch
        {
            CodeClueKind.RepeatFirstHalf => new(kind, code[..half].Distinct().Count() < half ? 1 : 0),
            CodeClueKind.RepeatLastHalf => new(kind, code[half..].Distinct().Count() < half ? 1 : 0),
            // How many of the two middle digits of my last guess are right.
            CodeClueKind.MiddleMatch => new(kind, new[] { half - 1, half }.Count(i => lastGuess![i] == code[i])),
            CodeClueKind.FirstBigger => new(kind, code[0] > code[^1] ? 1 : 0),
            CodeClueKind.Sum => new(kind, code.Sum(d => d - '0')),
            _ => new(kind, code.Count(d => (d - '0') % 2 == 0)),
        };
    }

    private void StartRound()
    {
        Round++;
        card = cards[(Round - 1) % cards.Length];
        foreach (var s in sides)
        {
            s.AboutMe = s.GuessOther = null;
            s.Rewards = 0;
            s.Right = s.MayChange = s.Ready = false;
            s.Move = null;
        }
        Stage = CodeStage.Answering;
    }

    /// <summary>A choice: right is one reward. An order: exactly right is two, one swap away is one.</summary>
    private int Rewards(ImmutableArray<int> guess, ImmutableArray<int> truth)
    {
        if (!IsRank) return guess[0] == truth[0] ? 1 : 0;
        var off = Enumerable.Range(0, guess.Length).Count(i => guess[i] != truth[i]);
        return off == 0 ? 2 : off == 2 ? 1 : 0;
    }

    private bool IsRank => card?.KindId == CardKinds.CodeRank.Id;

    private bool Valid(IReadOnlyList<int> answer) => IsRank
        ? answer.Count == 4 && answer.Order().SequenceEqual([0, 1, 2, 3])
        : answer.Count == 1 && answer[0] is >= 0 and < 4;

    private static bool IsCode(string? code) => code is { Length: Digits } && code.All(char.IsAsciiDigit);

    private Side Me(string playerId) =>
        sides.FirstOrDefault(s => s.Player.Id == playerId) ?? throw new CodeRuleException("Not a player in this game.");

    private Side Other(Side me) => sides.First(s => s != me);

    public CodeView ForPlayer(string playerId, Lang lang)
    {
        var me = Me(playerId);
        var other = Other(me);
        var ended = Stage == CodeStage.Ended;
        CodeQuestion? question = null;
        if (card is not null && Stage is CodeStage.Answering or CodeStage.Moving)
        {
            var about = card.TextFor(lang, other.Player.Name);
            question = new(IsRank, about.Text, card.TextFor(lang, me.Player.Name).Text, about.Options);
        }
        CodeAnswers? answers = Stage == CodeStage.Moving
            ? new(other.AboutMe!.Value, me.GuessOther!.Value, me.Rewards, me.AboutMe!.Value, other.GuessOther!.Value, other.Right)
            : null;
        var theirs = new string([.. Enumerable.Range(0, Digits).Select(i => ended || other.Known.Contains(i) ? other.Code?[i] ?? '•' : '•')]);
        return new(
            Stage,
            Round,
            Digits,
            me.Code,
            theirs,
            [.. me.Known.Order()],
            other.MyLock,
            me.MyLock,
            Stakes,
            SuddenDeath,
            question,
            answers,
            Stage == CodeStage.Moving && me.MayChange,
            [.. sides.Where(s => Stage switch
            {
                CodeStage.Setting => s.Code is not null,
                CodeStage.Answering => s.AboutMe is not null,
                CodeStage.Moving => s.Move is not null,
                CodeStage.Results => s.Ready,
                _ => false,
            }).Select(s => s.Player.Id)],
            [.. Enumerable.Reverse(me.History)],
            other.History.LastOrDefault(),
            ended ? [.. sides.Where(s => s.History.LastOrDefault()?.Cracked == true).Select(s => s.Player.Id)] : []);
    }
}
