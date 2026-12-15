using System.Collections.Immutable;
using Mingle.Engine;

namespace Mingle.Client.Services;

/// <summary>
/// «Ալիաս» on one phone: the group splits into teams, then the phone goes to whoever explains; on your forehead everyone
/// plays alone, in the order they were named.
/// </summary>
public sealed class AliasSession(PlayedCards played)
{
    private AliasSettings settings = new();
    private ImmutableArray<Player> players = [];

    public bool Ready => !players.IsEmpty;
    public AliasWay Way => settings.Way;
    /// <summary>The chosen decks: on your forehead a turn's theme is one of them.</summary>
    public ImmutableArray<Deck> Decks { get; private set; } = [];
    public List<List<Player>> Teams { get; private set; } = [];
    /// <summary>None while the teams are being picked.</summary>
    public AliasGame? Game { get; private set; }

    public int MostTeams => Math.Min(AliasGame.MaxTeams, players.Length / AliasGame.MinTeam);
    public bool TeamsFit => Teams.All(t => t.Count >= AliasGame.MinTeam);

    public void Start(ImmutableArray<Player> everyone, IEnumerable<Deck> decks, AliasSettings choice)
    {
        (players, settings, Game) = (everyone, choice, null);
        Decks = [.. decks];
        if (AliasGame.InTeams(Way)) Shuffle(2);
        else Begin();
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
        var game = Game = new AliasGame(AliasGame.InTeams(Way) ? Teams : players.Select(p => new[] { p }), Decks.SelectMany(d => d.Cards), settings, Random.Shared.Next(), played.Freshness);
        played.Track(() => game.PlayedCardIds);
    }

    /// <summary>Another game: the same teams, which can still be changed.</summary>
    public void Again()
    {
        Game = null;
        if (!AliasGame.InTeams(Way)) Begin();
    }
}
