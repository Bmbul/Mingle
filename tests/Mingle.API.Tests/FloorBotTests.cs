using Mingle.API.Rooms;
using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.API.Tests;

public class FloorBotTests
{
    [Theory]
    [InlineData(2, BotLevel.Hard, BotLevel.Medium, 38), InlineData(2, BotLevel.Medium, BotLevel.Easy, 38), InlineData(5, BotLevel.Hard, BotLevel.Easy, 25)]
    public void A_better_bot_wins_more_than_its_share(int players, BotLevel one, BotLevel rest, int atLeast)
    {
        var random = new Random(3);
        var seats = Enumerable.Range(0, players).Select(i => new Player($"p{i}", $"p{i}", Lang.Hy)).ToList();
        var wins = 0;
        for (var n = 0; n < 60; n++)
        {
            var game = new FloorGame(seats, new FloorSettings(1));
            game.Begin(default);
            while (game.Stage == StandingStage.Playing)
            {
                var turn = game.Turn;
                var views = seats.Select(p => (p.Id, View: game.ForPlayer(p.Id, Lang.Hy, default))).Where(x => x.View.Pieces.Any(p => p.PlayerId == x.Id && !p.Out)).ToList();
                foreach (var (id, view) in views) game.Pick(id, turn, FloorBot.Pick(view, id, random, id == "p0" ? one : rest), default);
            }
            game.Next(default);
            if (game.Winners is ["p0"]) wins++;
        }
        Assert.True(wins >= atLeast, $"{wins} of 60");
    }
}
