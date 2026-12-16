using Mingle.API.Rooms;
using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.API.Tests;

public class LightBotTests
{
    [Fact]
    public void A_better_bot_is_faster_and_two_hardly_ever_finish_together()
    {
        var now = new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
        var random = new Random(1);
        var (races, ties, seconds) = (300, 0, new double[4]);
        for (var seed = 0; seed < races; seed++)
        {
            var g = new LightGame(Enumerable.Range(0, 4).Select(i => new Player($"p{i}", "P", Lang.En, Bot: true)), new LightSettings(), seed: seed);
            g.Begin(now);
            var v = g.ForPlayer("p0", Lang.En, now);
            foreach (var (i, level) in new[] { BotLevel.Easy, BotLevel.Medium, BotLevel.Hard, BotLevel.Hard }.Index()) g.Run($"p{i}", g.Turn, LightBot.Presses(v, random, level), now);
            v = g.ForPlayer("p0", Lang.En, now);
            var spots = LightRace.At(v, v.EndsAt);
            for (var i = 0; i < 4; i++) seconds[i] += (spots[i].FinishedAt ?? v.EndsAt) / 1000.0 / races;
            if (spots[2].FinishedAt == spots[3].FinishedAt) ties++;
        }
        Assert.True(seconds[0] > seconds[1] + 2 && seconds[1] > seconds[2] + 1, string.Join(" ", seconds));
        Assert.InRange(seconds[2], 30, 45);
        Assert.InRange(ties, 0, 5);
    }
}
