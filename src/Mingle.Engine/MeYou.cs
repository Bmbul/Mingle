using System.Collections.Immutable;

namespace Mingle.Engine;

public enum MeYouStage { Picking, Revealed, Ended }

/// <param name="Cards">How many cards a game has.</param>
public sealed record MeYouSettings(int Cards = 20);

/// <summary>Whom a player pointed at: themselves ("Me") or their partner ("You").</summary>
public sealed record MeYouPick(string PlayerId, string ChosenId);

/// <summary>A played card: did the two point at the same person, and at whom.</summary>
public sealed record MeYouPlayed(string Text, int Level, bool Same, ImmutableArray<MeYouPick> Picks);

/// <param name="Level">How tricky the cards are now, 1 to 3; it follows the score.</param>
/// <param name="Score">The couple's shared score: +1 when you agree, −1 when you don't, never below 0.</param>
/// <param name="MyPick">The player I pointed at on this card.</param>
/// <param name="Reveal">This card once both have picked.</param>
/// <param name="Played">Every card so far, newest first; shown at the end.</param>
public sealed record MeYouView(
    MeYouStage Stage,
    int Round,
    int Rounds,
    int Level,
    int Score,
    int Best,
    string? Text,
    string? MyPick,
    ImmutableArray<string> PickedIds,
    MeYouPlayed? Reveal,
    ImmutableArray<MeYouPlayed> Played);

public sealed class MeYouRuleException(string message) : Exception(message);

/// <summary>
/// «Ես, թե՞ դու» (Me or you?), a game for two: a card says "Who apologizes first?", each partner secretly points at
/// themselves or the other, and both answers flip at once. Pointing at the same person is +1 to the couple's shared
/// score, a split is −1. The higher the score, the trickier the cards (their depth): 0–2 light, 3–5 medium, 6+ tricky.
/// Not thread-safe: a room calls it under its lock.
/// </summary>
public sealed class MeYouGame : IPlaysCards
{
    public const int Players = 2;
    public const int MaxLevel = 3;
    /// <summary>Points per level: the cards get trickier every this many points.</summary>
    public const int PointsPerLevel = 3;

    private readonly ImmutableArray<Player> players;
    private readonly List<Card> pool;
    private readonly Random random;
    private readonly int rounds;
    private readonly Dictionary<string, string> picks = [];
    private readonly List<(Card Card, bool Same, ImmutableArray<MeYouPick> Picks)> played = [];
    private Card card;
    private readonly CardFreshness? fresh;

    public MeYouStage Stage { get; private set; } = MeYouStage.Picking;
    public int Round { get; private set; } = 1;
    public int Score { get; private set; }
    public int Best { get; private set; }

    public MeYouGame(IEnumerable<Player> players, IEnumerable<Card> pool, MeYouSettings settings, int seed, CardFreshness? fresh = null)
    {
        this.players = [.. players];
        if (this.players.Length != Players) throw new MeYouRuleException("This game is for two players.");
        random = new Random(seed);
        this.fresh = fresh;
        this.pool = [.. pool.Where(c => c.KindId == CardKinds.MeOrYou.Id).DistinctBy(c => c.Id)];
        if (this.pool.Count == 0) throw new MeYouRuleException("The chosen decks have no cards for this game.");
        rounds = Math.Min(Math.Clamp(settings.Cards, 1, 100), this.pool.Count);
        card = Draw();
    }

    /// <summary>The cards shown so far, the current one too.</summary>
    public IEnumerable<string> PlayedCardIds => played.Select(p => p.Card.Id).Append(card.Id).Distinct();

    public int Rounds => rounds;
    public int Level => Math.Min(MaxLevel, 1 + Score / PointsPerLevel);

    /// <summary>A card at the current level; the nearest level when that one has run out.</summary>
    private Card Draw()
    {
        var level = Level;
        var next = pool.Where(c => c.Depth == pool.Select(x => x.Depth).OrderBy(d => Math.Abs(d - level)).ThenBy(d => d).First())
            .Freshest(fresh, random).First();
        pool.Remove(next);
        return next;
    }

    /// <summary>Points at <paramref name="chosenId"/>: yourself or your partner. Both in: the card flips.</summary>
    public void Pick(string playerId, string chosenId)
    {
        if (Stage != MeYouStage.Picking) throw new MeYouRuleException("Not the time to pick.");
        RequirePlayer(playerId);
        RequirePlayer(chosenId);
        picks[playerId] = chosenId;
        if (picks.Count < Players) return;

        var same = picks.Values.Distinct().Count() == 1;
        Score = Math.Max(0, Score + (same ? 1 : -1));
        Best = Math.Max(Best, Score);
        played.Insert(0, (card, same, [.. players.Select(p => new MeYouPick(p.Id, picks[p.Id]))]));
        Stage = MeYouStage.Revealed;
    }

    public void Next()
    {
        if (Stage != MeYouStage.Revealed) throw new MeYouRuleException("Both pick first.");
        picks.Clear();
        if (Round >= rounds) { Stage = MeYouStage.Ended; return; }
        Round++;
        card = Draw();
        Stage = MeYouStage.Picking;
    }

    public void End() => Stage = MeYouStage.Ended;

    public MeYouView ForPlayer(string playerId, Lang lang)
    {
        MeYouPlayed InLang((Card Card, bool Same, ImmutableArray<MeYouPick> Picks) p) => new(p.Card.TextFor(lang).Text, p.Card.Depth, p.Same, p.Picks);
        var playing = Stage != MeYouStage.Ended;
        return new(
            Stage,
            Round,
            rounds,
            Level,
            Score,
            Best,
            playing ? card.TextFor(lang).Text : null,
            picks.GetValueOrDefault(playerId),
            [.. picks.Keys],
            Stage == MeYouStage.Revealed ? InLang(played[0]) : null,
            Stage == MeYouStage.Ended ? [.. played.Select(InLang)] : []);
    }

    private void RequirePlayer(string playerId)
    {
        if (players.All(p => p.Id != playerId)) throw new MeYouRuleException("Not a player in this game.");
    }
}
