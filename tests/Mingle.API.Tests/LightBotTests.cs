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
        Assert.InRange(seconds[2], 24, 36);
        Assert.InRange(ties, 0, 5);
    }

    [Fact]
    public void Bots_keep_up_with_fast_lights()
    {
        var now = new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
        Dictionary<BotLevel, int> finished = [], races = [];
        foreach (var level in Enum.GetValues<BotLevel>())
        for (var seed = 0; seed < 100; seed++)
        {
            var g = new LightGame([new("p0", "A", Lang.En), new("p1", "B", Lang.En, Bot: true)], new LightSettings(), seed: seed);
            g.Begin(now);
            var slow = g.ForPlayer("p0", Lang.En, now);
            var over = now.AddMilliseconds(slow.EndsAt + 5000);
            g.Run("p0", g.Turn, [slow.Lights[1].At, slow.Lights[1].At + 500], over);
            g.TimeUp(over);
            if (!g.ForPlayer("p0", Lang.En, over).Twists.Contains(LightTwist.Fast)) continue; // five of them are offered
            races[level] = races.GetValueOrDefault(level) + 1;
            g.Choose("p0", LightTwist.Fast, []);
            g.Next(over);
            var v = g.ForPlayer("p0", Lang.En, over);
            Assert.True(v.Lights.Length > slow.Lights.Length);
            Assert.True(g.Run("p1", g.Turn, LightBot.Presses(v, new Random(seed), level), over)); // in order, or it throws
            v = g.ForPlayer("p0", Lang.En, over);
            if (LightRace.At(v, v.EndsAt)[1].FinishedAt is not null) finished[level] = finished.GetValueOrDefault(level) + 1;
        }
        Assert.True(finished[BotLevel.Medium] > .75 * races[BotLevel.Medium] && finished[BotLevel.Hard] > .95 * races[BotLevel.Hard], string.Join(" ", finished));
    }
}
