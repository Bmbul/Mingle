using System.Collections.Immutable;
using Mingle.Engine;

namespace Mingle.Client.Services;

/// <summary>
/// A blitz game on one phone: the players in turn order, the chosen decks, and each player's score.
/// Cards never repeat within a game until every card has been seen.
/// </summary>
public sealed class BlitzSession
{
    private readonly Random random = new();
    private readonly HashSet<string> seen = [];
    private Dictionary<Lang, ImmutableArray<Card>> pools = [];

    public ImmutableArray<Player> Players { get; private set; } = [];
    public BlitzStyle Style { get; private set; }

    /// <summary>The bomb ways of playing: who holds the phone and who is out. Null for a sprint.</summary>
    public BombGame? Bomb { get; private set; }
    public ImmutableArray<Deck> Decks { get; private set; } = [];
    public Dictionary<string, (int Answered, int Missed)> Scores { get; } = [];
    public int TurnIndex { get; private set; }

    /// <summary>New for every game: what its XP is kept by.</summary>
    public object Played { get; private set; } = new();

    public bool Ready => !Players.IsEmpty;
    public bool Finished => Ready && (Bomb is { } bomb ? bomb.Over : TurnIndex >= Players.Length);
    public Player? Current => Ready && !Finished ? Players[TurnIndex] : null;

    public void Start(ImmutableArray<Player> players, ImmutableArray<Deck> decks, BlitzStyle style = BlitzStyle.Sprint)
    {
        Players = players;
        Style = style;
        Decks = decks;
        pools = players.Select(p => p.Lang).Distinct().ToDictionary(l => l, l => Blitz.Pool(decks, l));
        Restart();
    }

    /// <summary>Same players and decks, scores back to zero.</summary>
    public void Restart()
    {
        Scores.Clear();
        seen.Clear();
        TurnIndex = 0;
        Played = new();
        Bomb = Style == BlitzStyle.Sprint ? null : new BombGame(Players, Style);
    }

    /// <summary>The next card for the player in the hot seat, in their language.</summary>
    public Card? NextCard() =>
        Current is { } player ? Blitz.Next([.. pools[player.Lang].Where(c => c.KindId != CardKinds.WordChain.Id)], seen, random) : null;

    /// <summary>
    /// A bomb round's card, in the language of the player who starts it: a category everyone names things from
    /// until the bomb goes off (with a letter, or "name 3"), never a sentence to finish.
    /// </summary>
    public Card? RoundCard(Lang lang) =>
        Blitz.Next([.. pools[lang].Where(c => c.KindId != CardKinds.Association.Id)], seen, random);

    /// <summary>A hidden bomb's fuse for one round, in seconds.</summary>
    public int Fuse() => random.Next(BombGame.MinFuseSeconds, BombGame.MaxFuseSeconds + 1);

    /// <summary>A random letter for a "category with a letter" card, in the player's alphabet.</summary>
    public string LetterFor(Lang lang)
    {
        var letters = Blitz.Letters(lang);
        return letters[random.Next(letters.Length)];
    }

    public void EndTurn(int answered, int missed)
    {
        if (Current is { } player) Scores[player.Id] = (answered, missed);
        TurnIndex++;
    }

    public ImmutableArray<(Player Player, int Answered)> Ranking() =>
        Blitz.Ranking(Players.Select(p => (p, Scores.TryGetValue(p.Id, out var s) ? s.Answered : 0)));
}
