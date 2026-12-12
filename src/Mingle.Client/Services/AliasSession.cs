using System.Collections.Immutable;
using Mingle.Engine;

namespace Mingle.Client.Services;

/// <summary>«Ալիաս» on one phone: the group splits into teams, then the phone goes to whoever explains.</summary>
public sealed class AliasSession(PlayedCards played)
{
    private AliasSettings settings = new();
    private ImmutableArray<Card> pool = [];
    private ImmutableArray<Player> players = [];

    public bool Ready => !players.IsEmpty;
    public List<List<Player>> Teams { get; private set; } = [];
    /// <summary>None while the teams are being picked.</summary>
    public AliasGame? Game { get; private set; }

    public int MostTeams => Math.Min(AliasGame.MaxTeams, players.Length / AliasGame.MinTeam);
    public bool TeamsFit => Teams.All(t => t.Count >= AliasGame.MinTeam);

    public void Start(ImmutableArray<Player> everyone, IEnumerable<Deck> decks, AliasSettings choice)
    {
        (players, settings, Game) = (everyone, choice, null);
        pool = [.. decks.SelectMany(d => d.Cards)];
        Shuffle(2);
    }

    public void Shuffle(int teams) =>
        Teams = [.. Mingle.Engine.Teams.Split(players.Select(p => p.Id), teams, Random.Shared).Select(t => t.Select(id => players.First(p => p.Id == id)).ToList())];

    /// <summary>A player goes to the next team.</summary>
    public void Move(Player player)
    {
        var from = Teams.FindIndex(t => t.Contains(player));
        Teams[from].Remove(player);
        Teams[(from + 1) % Teams.Count].Add(player);
    }

    public void Begin()
    {
        var game = Game = new AliasGame(Teams, pool, settings, Random.Shared.Next(), played.Freshness);
        played.Track(() => game.PlayedCardIds);
    }

    /// <summary>Another game: the same teams, which can still be changed.</summary>
    public void Again() => Game = null;
}
