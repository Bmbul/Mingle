using System.Collections.Immutable;
using Mingle.Engine;

namespace Mingle.Client.Services;

/// <summary>The setup the player chose last, so "New game" starts from it.</summary>
/// <param name="PassThePhone">
/// True: each player answers privately and hands the phone on (slower).
/// False: everyone answers on one shared screen (faster, not private).
/// </param>
public sealed record SetupChoices(
    ImmutableArray<Player> Players,
    GameSettings Settings,
    ImmutableHashSet<string> DeckIds,
    bool PassThePhone = false);

/// <summary>Holds the current pass-and-play game on this device and applies actions to it.</summary>
public sealed class GameSession(PlayedCards played)
{
    public GameState? State { get; private set; }
    /// <summary>Deals the rest of the game the way it started: new cards first.</summary>
    private ICardSelector? selector;
    public SetupChoices? LastSetup { get; private set; }

    public bool InProgress => State is { Phase: not GamePhase.Ended };

    public bool PassThePhone => LastSetup?.PassThePhone ?? false;

    /// <summary>New for every game: what its XP is kept by.</summary>
    public object Played { get; private set; } = new();

    public event Action? Changed;

    public void Start(SetupChoices setup, IEnumerable<Deck> decks)
    {
        var chosen = decks.Where(d => setup.DeckIds.Contains(d.Id));
        var fresh = played.Freshness;
        selector = fresh is null ? null : new FreshCardSelector(fresh);
        State = Game.Start(setup.Players, setup.Settings, chosen, Random.Shared.Next(), selector);
        played.Track(() => State is { } s ? Game.PlayedCardIds(s) : []);
        LastSetup = setup;
        Played = new();
        Changed?.Invoke();
    }

    public void Dispatch(GameAction action)
    {
        if (State is null) throw new InvalidOperationException("No game is running.");
        State = Game.Apply(State, action, selector);
        Changed?.Invoke();
    }

    public void Clear()
    {
        _ = played.SaveAsync();
        State = null;
        Changed?.Invoke();
    }
}
