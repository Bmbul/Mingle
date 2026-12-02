using System.Collections.Immutable;

namespace Mingle.Engine.Tests;

public class BombTests
{
    private static readonly ImmutableArray<Player> Three = [.. Enumerable.Range(1, 3).Select(i => new Player($"p{i}", $"P{i}", Lang.En))];

    [Fact]
    public void Passing_goes_round_the_players_still_in()
    {
        var game = new BombGame(Three, BlitzStyle.Bomb);
        Assert.Equal("p1", game.Holder.Id);
        game.Pass();
        game.Pass();
        Assert.Equal("p3", game.Holder.Id);
        game.Pass();
        Assert.Equal("p1", game.Holder.Id);
    }

    [Fact]
    public void The_holder_is_out_and_the_next_player_starts_the_next_round()
    {
        var game = new BombGame(Three, BlitzStyle.Bomb);
        game.Pass(); // p2 holds it
        Assert.Equal("p2", game.Explode().Id);
        Assert.Equal(2, game.Round);
        Assert.Equal("p3", game.Holder.Id);
        game.Pass();
        Assert.Equal("p1", game.Holder.Id); // p2 is skipped now
    }

    [Fact]
    public void Last_one_standing_wins_and_places_run_winner_first()
    {
        var game = new BombGame(Three, BlitzStyle.Bomb);
        game.Explode(); // p1 out
        game.Explode(); // p2 out
        Assert.True(game.Over);
        Assert.Equal("p3", game.Winner!.Id);
        Assert.Equal(["p3", "p2", "p1"], game.Places.Select(p => p.Id));
        Assert.Throws<InvalidOperationException>(game.Pass);
    }

    [Fact]
    public void Own_clock_only_runs_for_the_holder_and_runs_out()
    {
        var game = new BombGame(Three, BlitzStyle.Clock);
        Assert.Null(game.Spend(10));
        game.Pass();
        Assert.Null(game.Spend(25));
        Assert.Equal(20, game.SecondsLeft(Three[0]));
        Assert.Equal(5, game.SecondsLeft(Three[1]));
        Assert.Equal("p2", game.Spend(5)!.Id);
        Assert.Equal(BombGame.ClockSeconds, game.SecondsLeft(Three[0])); // a new round gives everyone full time
    }

    [Fact]
    public void Hidden_bomb_ignores_the_clock()
    {
        var game = new BombGame(Three, BlitzStyle.Bomb);
        Assert.Null(game.Spend(999));
        Assert.Equal(3, game.Alive.Length);
    }
}
