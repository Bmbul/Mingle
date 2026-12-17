using Mingle.API.Rooms;
using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.API.Tests;

public class FiveBotTests
{
    private static FiveView Board(params (int X, int Y, char Mark)[] marks)
    {
        var board = new string(FiveGame.Empty, 225).ToCharArray();
        foreach (var (x, y, mark) in marks) board[y * 15 + x] = mark;
        return new FiveView(15, new string(board), null, [], "p0", "p1", "p0");
    }

    [Theory]
    [InlineData(BotLevel.Medium), InlineData(BotLevel.Hard)]
    public void It_takes_five_before_anything_and_stops_the_others_four(BotLevel level)
    {
        var random = new Random(1);
        var four = Enumerable.Range(3, 4).Select(x => (x, 7, 'O')).Append((2, 7, 'X')).ToArray();
        Assert.Equal(7 * 15 + 7, FiveBot.Pick(Board(four), "p0", random, level)); // the only open end
        var both = four.Concat(Enumerable.Range(3, 4).Select(y => (12, y, 'X'))).ToArray();
        Assert.Contains(FiveBot.Pick(Board(both), "p0", random, level), new[] { 2 * 15 + 12, 7 * 15 + 12 });
    }

    [Theory]
    [InlineData(BotLevel.Hard, BotLevel.Medium, 54), InlineData(BotLevel.Medium, BotLevel.Easy, 75)]
    public void A_better_bot_wins_more(BotLevel one, BotLevel other, int atLeast)
    {
        var random = new Random(3);
        var wins = 0;
        for (var n = 0; n < 100; n++)
        {
            var game = new FiveGame([new("p0", "p0", Lang.Hy), new("p1", "p1", Lang.Hy)], new FiveSettings(1), seed: n);
            game.Begin(default);
            while (game.Stage == StandingStage.Playing)
            {
                var v = game.ForPlayer("p0", Lang.Hy, default);
                game.Pick(v.TurnId!, game.Turn, FiveBot.Pick(v, v.TurnId!, random, v.TurnId == "p0" ? one : other), default);
            }
            game.Next(default);
            if (game.Winners is ["p0"]) wins++;
        }
        Assert.True(wins >= atLeast, $"{wins} of 100");
    }
}
