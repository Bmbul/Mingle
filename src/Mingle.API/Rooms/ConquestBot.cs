using System.Collections.Immutable;
using Mingle.Engine;

namespace Mingle.API.Rooms;

/// <summary>How well a bot plays; only the bots of Conquest, Falling Floor and Glass Bridge differ.</summary>
public enum BotLevel { Easy, Medium, Hard }

/// <summary>
/// How a bot plays «Նվաճում» (Conquest). It drafts many sensible plans, guesses a few rounds of orders for the others
/// in the same way, plays every plan against every guess with the game's own rules, and sends the plan whose boards
/// look best. It knows only what its view shows, the same as any player.
/// </summary>
public static class ConquestBot
{
    /// <summary>How many plans and guesses: the fewer, the more careless the bot.</summary>
    private static (int Plans, int Guesses) Effort(BotLevel level) => level switch { BotLevel.Easy => (2, 1), BotLevel.Hard => (120, 12), _ => (10, 3) };

    public static ConquestOrders Orders(ConquestView v, ConquestSettings settings, string me, Random random, BotLevel level = BotLevel.Medium)
    {
        var (plans, guesses) = Effort(level);
        var map = ConquestBoard.Get(v.Map);
        settings = settings with { Map = map.Id };
        var alive = v.Seats.Where(p => !v.Out.Contains(p)).ToList();
        var mine = Enumerable.Range(0, plans).Select(_ => Draft(map, settings, v.Lands, me, v.Armies, random)).ToList();
        if (alive.Count < ConquestGame.MinPlayers) return mine[0];

        ConquestGame Start() => new(alive.Select(p => new Player(p, p, Lang.Hy)), settings, 0, default, v.Lands);
        var now = Start();
        var others = alive.Where(p => p != me).ToList();
        var rounds = Enumerable.Range(0, guesses)
            .Select(_ => others.Select(p => (p, Orders: Draft(map, settings, v.Lands, p, now.ArmiesFor(p), random))).ToList()).ToList();

        return mine.MaxBy(plan => rounds.Sum(guess =>
        {
            var game = Start();
            foreach (var (p, orders) in guess) game.Send(p, orders, default);
            game.Send(me, plan, default);
            return Standing(map, settings, game.Lands, me, others, v.Rounds - v.Round);
        }))!;
    }

    /// <summary>One sensible round: up to three attacks strong enough to win, the rest guards or follows, and armies far from any border walk to one.</summary>
    private static ConquestOrders Draft(ConquestMap map, ConquestSettings settings, IReadOnlyList<ConquestLand> lands, string me, int armies, Random random)
    {
        var mine = Enumerable.Range(0, lands.Count).Where(i => lands[i].Owner == me).ToList();
        bool IsMine(int i) => lands[i].Owner == me;
        var front = mine.Where(i => map.Lands[i].Roads.Any(r => !IsMine(r))).ToList();
        if (front.Count == 0) front = mine;
        var free = mine.ToDictionary(i => i, i => lands[i].Armies - 1);
        var place = new Dictionary<int, int>();
        var moves = new Dictionary<(int From, int To), int>();
        void Put(int at, int n) { if (n > 0) { place[at] = place.GetValueOrDefault(at) + n; armies -= n; } }
        void Go(int from, int to, int n) { if (n > 0) moves[(from, to)] = moves.GetValueOrDefault((from, to)) + n; }

        int? general = mine.Where(i => lands[i].General).Cast<int?>().FirstOrDefault(), made = null;
        if (general is null && armies >= settings.GeneralCost && random.Next(2) == 0)
        {
            general = made = front[random.Next(front.Count)];
            armies -= settings.GeneralCost;
        }
        (int From, int To)? ride = null; // the general's move

        var attacks = new List<(int From, int To)>();
        var targets = front.SelectMany(i => map.Lands[i].Roads).Where(r => !IsMine(r)).Distinct()
            .OrderByDescending(t => Worth(map, lands, me, t) * (.3 + random.NextDouble())).ToList();
        var most = random.Next(4);
        foreach (var t in targets)
        {
            if (attacks.Count >= most) break;
            var star = settings.StarBonus(map.Lands[t].Stars);
            // Its owner may add armies too; nobody's castle never does.
            var guard = lands[t].Armies + (lands[t].Owner is null ? 0 : random.Next(5));
            var defend = guard * (100 + star + (lands[t].General ? settings.General : 0));
            var from = map.Lands[t].Roads.Where(IsMine).OrderByDescending(i => free[i]).ToList();
            var leads = ride is null && general is { } g && from.Contains(g) && free[g] + armies > 0 && random.Next(3) > 0;
            if (leads) from = [general!.Value, .. from.Where(i => i != general)];
            var need = defend / (100 + (leads ? settings.General : 0)) + 1;
            if (from.Sum(i => free[i]) + armies < need) continue;
            if (leads && free[from[0]] == 0) { Put(from[0], 1); free[from[0]]++; }
            foreach (var i in from)
            {
                var n = Math.Min(free[i], need);
                Go(i, t, n);
                free[i] -= n; need -= n;
            }
            Put(from[0], need);
            Go(from[0], t, need);
            if (leads) ride = (from[0], t);
            attacks.Add((from[0], t));
        }

        // What is left of the new armies: behind an attack, or on a border castle, the most threatened first.
        while (armies > 0)
        {
            var n = random.Next(1, armies + 1);
            if (attacks.Count > 0 && random.Next(2) == 0)
            {
                var (i, t) = attacks[random.Next(attacks.Count)];
                Put(i, n);
                Go(i, t, n);
            }
            else Put(random.Next(3) > 0 ? front.MaxBy(i => Threat(map, lands, me, i) - lands[i].Armies - place.GetValueOrDefault(i))! : front[random.Next(front.Count)], n);
        }
        // An attack may take everyone along; from far behind, armies walk towards the border.
        foreach (var (i, t) in attacks)
            if (random.Next(2) == 0) { Go(i, t, free[i]); free[i] = 0; }
        var steps = Steps(map, front, IsMine);
        foreach (var i in mine.Where(i => steps[i] > 0))
        {
            var to = map.Lands[i].Roads.Where(r => IsMine(r) && steps[r] < steps[i]).OrderBy(_ => random.Next()).Cast<int?>().FirstOrDefault();
            if (to is not { } next || free[i] <= 0) continue;
            Go(i, next, free[i]);
            if (general == i && ride is null) ride = (i, next);
        }
        // Sometimes a border castle helps the one next to it.
        if (random.Next(3) == 0 && front.Where(i => free[i] > 0 && map.Lands[i].Roads.Any(IsMine)).ToList() is { Count: > 0 } helpers)
        {
            var i = helpers[random.Next(helpers.Count)];
            var to = map.Lands[i].Roads.Where(IsMine).MaxBy(r => Threat(map, lands, me, r) - lands[r].Armies);
            Go(i, to, random.Next(1, free[i] + 1));
        }
        return new(place.ToImmutableDictionary(), made, [.. moves.Select(m => new ConquestMove(m.Key.From, m.Key.To, m.Value, m.Key == ride))]);
    }

    /// <summary>How much a player wants a castle: the closer it brings a whole region (mine, or breaking another's), the more.</summary>
    private static double Worth(ConquestMap map, IReadOnlyList<ConquestLand> lands, string me, int land)
    {
        var region = map.Lands.Where(l => l.Region == map.Lands[land].Region).ToList();
        var bonus = map.RegionBonus[map.Lands[land].Region];
        var share = (region.Count(l => lands[l.Id].Owner == me) + 1) / (double)region.Count;
        var breaks = lands[land].Owner is { } o && region.All(l => lands[l.Id].Owner == o);
        return 1 + bonus * share * share + (breaks ? bonus : 0) + (lands[land].General ? 1 : 0);
    }

    /// <summary>The most armies one other player can send at a castle.</summary>
    private static int Threat(ConquestMap map, IReadOnlyList<ConquestLand> lands, string me, int land) =>
        map.Lands[land].Roads.Where(r => lands[r].Owner is { } o && o != me)
            .GroupBy(r => lands[r].Owner).Select(g => g.Sum(r => lands[r].Armies - 1)).DefaultIfEmpty().Max();

    /// <summary>Roads from each of my castles to my nearest border castle.</summary>
    private static Dictionary<int, int> Steps(ConquestMap map, List<int> front, Func<int, bool> isMine)
    {
        var steps = front.ToDictionary(i => i, _ => 0);
        var todo = new Queue<int>(front);
        while (todo.TryDequeue(out var i))
            foreach (var r in map.Lands[i].Roads.Where(isMine))
                if (steps.TryAdd(r, steps[i] + 1)) todo.Enqueue(r);
        return steps;
    }

    /// <summary>How good a board is for me: my position against the best of the others.</summary>
    private static double Standing(ConquestMap map, ConquestSettings settings, IReadOnlyList<ConquestLand> lands, string me, List<string> others, int roundsLeft)
    {
        // At the end only castles count, then armies.
        double Of(string p) => roundsLeft == 0
            ? lands.Where(l => l.Owner == p).Sum(l => 1 + l.Armies * .005)
            : Position(map, settings, lands, p, roundsLeft);
        var all = others.Select(Of).ToList();
        return Of(me) - .6 * all.Max() - .2 * all.Average();
    }

    private static double Position(ConquestMap map, ConquestSettings settings, IReadOnlyList<ConquestLand> lands, string p, int roundsLeft)
    {
        var sum = 0.0;
        for (var i = 0; i < lands.Count; i++)
        {
            if (lands[i].Owner != p) continue;
            sum += 1 + lands[i].Armies * .35 + (lands[i].General ? .8 : 0);
            var guard = lands[i].Armies * (100 + settings.StarBonus(map.Lands[i].Stars) + (lands[i].General ? settings.General : 0));
            if ((Threat(map, lands, p, i) + 2) * 100 > guard) sum -= .65; // likely to fall next; higher wins a little more but hides, lower attacks and loses more
        }
        foreach (var region in map.Lands.GroupBy(l => l.Region))
        {
            var share = region.Count(l => lands[l.Id].Owner == p) / (double)region.Count();
            sum += map.RegionBonus[region.Key] * (share == 1 ? .3 * Math.Min(roundsLeft, 4) : .3 * share * share);
        }
        return sum;
    }
}
