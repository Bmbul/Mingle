using System.Collections.Immutable;
using Mingle.Engine;

namespace Mingle.Client.Services;

/// <summary>
/// «Մաֆիա» on one phone: it goes round so everyone reads their card, then a judge who does not play keeps it and runs
/// the game.
/// </summary>
public sealed class MafiaSession
{
    private MafiaSettings settings = new();

    public ImmutableArray<Player> Players { get; private set; } = [];
    public MafiaGame? Game { get; private set; }
    /// <summary>How many players have read their card.</summary>
    public int Read { get; set; }

    public void Start(ImmutableArray<Player> players, MafiaSettings choice)
    {
        settings = choice;
        Players = players;
        Restart();
    }

    public void Restart()
    {
        Game = new MafiaGame(Players, settings, Random.Shared.Next());
        Read = 0;
    }

    /// <summary>With the number they sit under: at night the judge calls numbers, not names.</summary>
    public string NameOf(string id) => Players.FirstOrDefault(p => p.Id == id) is { } p ? $"{Players.IndexOf(p) + 1}.\u00a0{p.Name}" : "?";
}
