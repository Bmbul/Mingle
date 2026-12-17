using System.Collections.Immutable;
using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.API.Rooms;

/// <summary>
/// How a bot runs in «Կարմիր լույս, կանաչ լույս» (Red Light, Green Light): the whole race is decided at its start, from the
/// lights every phone has too. It runs on every green and lets go on red, each a moment late, as a person would; now and
/// then too late.
/// </summary>
public static class LightBot
{
    public static ImmutableArray<int> Presses(LightView v, Random random, BotLevel level = BotLevel.Medium)
    {
        // In milliseconds: to start on green, and to stop on red when there is half a second to let go; with less time they
        // hurry as much, or they would be caught on every other red.
        var (go, stop) = level switch
        {
            BotLevel.Easy => ((500, 1000), (250, 560)),
            BotLevel.Hard => ((230, 420), (220, 510)),
            _ => ((320, 650), (230, 530)),
        };
        // A light that means something else than usual takes longer to read.
        var confused = v.Has(LightTwist.Fake) || v.Has(LightTwist.Backwards) ? 30 : 0;
        var log = ImmutableArray.CreateBuilder<int>();
        for (var i = 1; i < v.Lights.Length; i++)
        {
            if (v.Lights[i].Kind == LightKind.Stop) log.Add(v.Lights[i].At + confused + random.Next(stop.Item1, stop.Item2) * v.GraceMs / 500);
            else if (v.Lights[i - 1].Kind == LightKind.Stop) log.Add(v.Lights[i].At + confused + random.Next(go.Item1, go.Item2));
        }
        return log.ToImmutable();
    }
}
