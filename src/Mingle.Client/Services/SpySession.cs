using System.Collections.Immutable;
using Mingle.Engine;

namespace Mingle.Client.Services;

/// <summary>
/// «Լրտես» on one phone: it goes round so everyone reads their card in secret, then lies on the table and says whose
/// turn it is to ask; the group agrees on whom to accuse.
/// </summary>
public sealed class SpySession(PlayedCards played)
{
    private SpySettings settings = new();
    private ImmutableArray<Card> cards = [];

    public ImmutableArray<Player> Players { get; private set; } = [];
    public SpyGame? Game { get; private set; }
    /// <summary>How many players have read their card.</summary>
    public int Read { get; set; }

    public void Start(ImmutableArray<Player> players, IEnumerable<Deck> chosen, SpySettings choice)
    {
        cards = [.. chosen.SelectMany(d => d.Cards)];
        settings = choice;
        Players = players;
        Restart();
    }

    public void Restart()
    {
        var game = Game = new SpyGame(Players, cards, settings, Random.Shared.Next(), played.Freshness);
        played.Track(() => game.PlayedCardIds);
        Read = 0;
    }

    public string NameOf(string id) => Players.FirstOrDefault(p => p.Id == id)?.Name ?? "?";
}
