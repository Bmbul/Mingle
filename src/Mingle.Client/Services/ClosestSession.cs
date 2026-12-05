using Mingle.Engine;

namespace Mingle.Client.Services;

/// <summary>"Closest wins" on one phone: the game itself, and who plays it.</summary>
public sealed class ClosestSession(PlayedCards played)
{
    public ClosestGame? Game { get; private set; }
    public IReadOnlyList<Player> Players { get; private set; } = [];

    public void Start(IReadOnlyList<Player> players, IEnumerable<Deck> decks, ClosestSettings settings)
    {
        Players = players;
        var game = Game = new ClosestGame(players, decks.Where(d => d.Style == DeckStyle.Closest).SelectMany(d => d.Cards), settings,
            Random.Shared.Next(), played.Freshness);
        played.Track(() => game.PlayedCardIds);
    }

    public string NameOf(string? id) => Players.FirstOrDefault(p => p.Id == id)?.Name ?? "?";

    /// <summary>
    /// Everyone's numbers at once, as said out loud and entered on the phone; on a live card, then the real one.
    /// The reveal comes when the card is complete; an empty guess just leaves that player out.
    /// </summary>
    public void Submit(IReadOnlyDictionary<string, double> guesses, double? answer)
    {
        var game = Game ?? throw new InvalidOperationException("No game.");
        foreach (var (id, value) in guesses)
            if (game.Stage == ClosestStage.Guessing) game.Guess(id, value);
        if (game.Stage == ClosestStage.Guessing && answer is { } real && game.IsLive) game.Answer(game.SubjectId!, real);
        if (game.CanReveal) game.Reveal();
    }
}
