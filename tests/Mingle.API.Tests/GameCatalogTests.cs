using Mingle.Client.Services;

namespace Mingle.API.Tests;

public class GameCatalogTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void The_games_screen_mixes_the_types_and_loses_no_game(bool online, bool couple)
    {
        var games = GameCatalog.For(online, couple).ToList();
        var mixed = games.Mixed();

        Assert.Equal(games.Select(g => g.Id).Order(), mixed.Select(g => g.Id).Order());
        // Two tiles of one colour may meet only at the very end.
        var alike = Enumerable.Range(0, mixed.Count - 1).Where(n =>
            n % 2 == 1 && mixed[n - 1].Type == mixed[n].Type || n > 1 && mixed[n - 2].Type == mixed[n].Type).ToList();
        Assert.True(alike.Count == 0, $"{string.Join(' ', mixed.Select(g => g.Type))}: {string.Join(',', alike)}");
    }
}
