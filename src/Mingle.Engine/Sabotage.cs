using System.Collections.Immutable;

namespace Mingle.Engine;

public enum SabotageStage { Teams, Answering, Result, Shop, Ended }

/// <summary>
/// What a team can buy for the next round: half the time, the screen upside down, answers that keep swapping,
/// only one answer clear at a time, stealing their coins if they get it right, or a shield against all of it.
/// </summary>
public enum Sabotage { HalfTime, Flip, Shuffle, Fog, Steal, Shield }

/// <param name="Rounds">How many questions each team answers.</param>
/// <param name="Seconds">Time to answer; half of it under <see cref="Sabotage.HalfTime"/>.</param>
/// <param name="FogMs">In the fog, how long each answer is clear, in milliseconds.</param>
/// <param name="FogHalfMs">The same with half the time, so every answer still comes round twice.</param>
/// <param name="Prices">What each sabotage costs; null for the usual prices.</param>
public sealed record SabotageSettings(int Rounds = 10, int Seconds = SabotageGame.AnswerSeconds, int FogMs = 2000, int FogHalfMs = 1250, SabotagePrices? Prices = null)
{
    public int PriceOf(Sabotage kind) => (Prices ?? new()).Of(kind);
}

/// <summary>Prices in coins; a right answer earns <see cref="SabotageGame.Reward"/>.</summary>
public sealed record SabotagePrices(int HalfTime = 40, int Flip = 40, int Shuffle = 60, int Fog = 60, int Steal = 80, int Shield = 50)
{
    public int Of(Sabotage kind) => kind switch
    {
        Sabotage.HalfTime => HalfTime,
        Sabotage.Flip => Flip,
        Sabotage.Shuffle => Shuffle,
        Sabotage.Fog => Fog,
        Sabotage.Steal => Steal,
        _ => Shield,
    };
}

/// <summary>One sabotage this round: <paramref name="Target"/> is null for a shield; <paramref name="Blocked"/> when
/// the target's shield stopped it.</summary>
public sealed record SabotageHit(int From, Sabotage Kind, int? Target, bool Blocked);

/// <summary>A team's choice in the shop: <paramref name="Kind"/> null to pass.</summary>
public sealed record SabotageBuy(int Team, Sabotage? Kind, int? Target);

/// <param name="Gains">After the reveal: what each team's coins changed by this round, by team index.</param>
/// <param name="Hits">This round's sabotages, for everyone to see.</param>
/// <param name="SecondsLeft">While answering: seconds my team has left when this view was made.</param>
/// <param name="MyBuy">In the shop: what my team has chosen so far.</param>
/// <param name="DecidedTeams">In the shop: teams that have chosen (or passed).</param>
public sealed record SabotageView(
    SabotageStage Stage,
    int Round,
    int Rounds,
    ImmutableArray<MapTeam> Teams,
    int? MyTeam,
    ImmutableArray<MapQuestion> Questions,
    int? MyPick,
    int? SecondsLeft,
    ImmutableArray<SabotageHit> Hits,
    ImmutableArray<int> Gains,
    SabotageBuy? MyBuy,
    ImmutableArray<int> DecidedTeams,
    ImmutableArray<int> WinnerTeams);

public sealed class SabotageRuleException(string message) : Exception(message);

/// <summary>
/// «Սաբոտաժ» (Sabotage quiz): 2–4 teams answer a quiz question each round, each team its own (everyone is in one
/// room), 20 seconds; the team's answer is what most of it tapped, a tie counts as wrong. A right answer is worth
/// <see cref="Reward"/> coins, and coins are the score. Between rounds every team may buy one sabotage against a
/// rival for the next round (or a shield for itself), so every sabotage costs points: worth it only when it hurts
/// someone more. Sabotages on the same team stack. The most coins after the last round wins.
/// Not thread-safe: a room calls it under its lock.
/// </summary>
public sealed class SabotageGame : IPlaysCards
{
    public const int MinPlayers = 2;
    public const int Reward = 100;
    public const int AnswerSeconds = 20;

    private sealed class Ask(int team, Card card, int[] order, DateTimeOffset deadline)
    {
        public int Team { get; } = team;
        public Card Card { get; } = card;
        /// <summary>Shown option i is the card's option order[i]; the card's option 0 is the right one.</summary>
        public int[] Order { get; } = order;
        public DateTimeOffset Deadline { get; } = deadline;
        public readonly Dictionary<string, int> Votes = [];
        public int Correct => Array.IndexOf(Order, 0);
        public bool Done(List<string> members) => members.All(Votes.ContainsKey);
    }

    private readonly ImmutableArray<Player> players;
    private readonly SabotageSettings settings;
    private readonly ImmutableArray<Card> cards;
    private readonly Random random;
    private List<List<string>> teams = [];
    private int[] coins = [];
    private int[] gains = [];
    private int dealt;
    private List<Ask> asks = [];
    private List<SabotageHit> hits = [];
    private readonly Dictionary<int, SabotageBuy> buys = [];

    public SabotageStage Stage { get; private set; } = SabotageStage.Teams;
    public int Round { get; private set; }

    public SabotageGame(IEnumerable<Player> players, SabotageSettings settings, IEnumerable<Card> pool, int seed, CardFreshness? fresh = null)
    {
        this.players = [.. players];
        if (this.players.Length < MinPlayers) throw new SabotageRuleException($"At least {MinPlayers} players are needed.");
        if (settings.Rounds is < 1 or > 30) throw new SabotageRuleException("1 to 30 rounds.");
        this.settings = settings;
        random = new Random(seed);
        cards = [.. pool.Where(c => c.KindId == CardKinds.Quiz.Id && c.Texts.Values.All(t => t.Options.Length == 4))
            .DistinctBy(c => c.Id).Freshest(fresh, random)];
        if (cards.IsEmpty) throw new SabotageRuleException("The chosen decks have no quiz questions.");
        Shuffle(Teams.DefaultCount(this.players.Length));
    }

    public int TeamCount => teams.Count;

    public IEnumerable<string> PlayedCardIds => cards.Take(Math.Min(dealt, cards.Length)).Select(c => c.Id);

    public int Coins(int team) => coins[team];

    /// <summary>Before the start: split everyone at random into <paramref name="count"/> even teams.</summary>
    public void Shuffle(int count)
    {
        if (Stage != SabotageStage.Teams) throw new SabotageRuleException("The teams are set.");
        if (!Teams.Fits(count, players.Length)) throw new SabotageRuleException("2 to 4 teams, each with someone on it.");
        teams = Teams.Split(players.Select(p => p.Id), count, random);
        coins = new int[count];
        gains = new int[count];
    }

    public void Begin(DateTimeOffset now)
    {
        if (Stage != SabotageStage.Teams) throw new SabotageRuleException("The game has started.");
        StartRound(now);
    }

    /// <summary>A player's pick (0–3) for their team's question; it can change until their time is up.</summary>
    public void Answer(string playerId, int option, DateTimeOffset now)
    {
        if (Stage != SabotageStage.Answering) throw new SabotageRuleException("Not the time to answer.");
        if (option is < 0 or > 3) throw new SabotageRuleException("Pick one of the four.");
        var ask = asks.FirstOrDefault(a => a.Team == TeamOf(playerId)) ?? throw new SabotageRuleException("Not a player in this game.");
        if (now >= ask.Deadline) throw new SabotageRuleException("Time's up.");
        ask.Votes[playerId] = option;
        if (asks.All(a => a.Done(teams[a.Team]))) Reveal();
    }

    /// <summary>Every team's time is up: the answers are out with whatever was picked. Too early does nothing.</summary>
    public void TimeUp(DateTimeOffset now)
    {
        if (Stage == SabotageStage.Answering && asks.All(a => now >= a.Deadline || a.Done(teams[a.Team]))) Reveal();
    }

    /// <summary>Host, after the result: the shop, or the end after the last round.</summary>
    public void Next()
    {
        if (Stage != SabotageStage.Result) throw new SabotageRuleException("Not the time.");
        if (Round >= settings.Rounds) { Stage = SabotageStage.Ended; return; }
        buys.Clear();
        Stage = SabotageStage.Shop;
    }

    /// <summary>
    /// Anyone on a team picks its sabotage for the next round (<paramref name="kind"/> null passes); it can change
    /// until every team has chosen, and then the round starts.
    /// </summary>
    public void Buy(string playerId, Sabotage? kind, int? target, DateTimeOffset now)
    {
        if (Stage != SabotageStage.Shop) throw new SabotageRuleException("The shop is closed.");
        var team = TeamOf(playerId) ?? throw new SabotageRuleException("Not a player in this game.");
        if (kind is { } k)
        {
            if (!Enum.IsDefined(k)) throw new SabotageRuleException("No such sabotage.");
            if (coins[team] < settings.PriceOf(k)) throw new SabotageRuleException("Not enough coins.");
            if (k == Sabotage.Shield) target = null;
            else if (target is not { } t || t < 0 || t >= teams.Count || t == team) throw new SabotageRuleException("Pick a rival team.");
        }
        else target = null;
        buys[team] = new SabotageBuy(team, kind, target);
        if (buys.Count == teams.Count) StartRound(now);
    }

    /// <summary>Host: start the round with whatever the teams have chosen; the rest pass.</summary>
    public void CloseShop(DateTimeOffset now)
    {
        if (Stage != SabotageStage.Shop) throw new SabotageRuleException("The shop is closed.");
        StartRound(now);
    }

    public void End() => Stage = SabotageStage.Ended;

    private void StartRound(DateTimeOffset now)
    {
        Round++;
        // Pay for what was bought; a shield stops everything aimed at its team.
        var shielded = buys.Values.Where(b => b.Kind == Sabotage.Shield).Select(b => b.Team).ToHashSet();
        hits = [.. buys.Values.Where(b => b.Kind is not null).OrderBy(b => b.Team)
            .Select(b => new SabotageHit(b.Team, b.Kind!.Value, b.Target, b.Target is { } t && shielded.Contains(t)))];
        foreach (var b in buys.Values.Where(b => b.Kind is not null)) coins[b.Team] -= settings.PriceOf(b.Kind!.Value);
        buys.Clear();
        gains = new int[teams.Count];
        asks = [.. Enumerable.Range(0, teams.Count).Select(t =>
        {
            var half = Active(t).Contains(Sabotage.HalfTime);
            var card = cards[dealt++ % cards.Length];
            return new Ask(t, card, [.. new[] { 0, 1, 2, 3 }.OrderBy(_ => random.Next())], now.AddSeconds(half ? settings.Seconds / 2 : settings.Seconds));
        })];
        Stage = SabotageStage.Answering;
    }

    /// <summary>The sabotages that land on <paramref name="team"/> this round (not blocked).</summary>
    private IEnumerable<Sabotage> Active(int team) => hits.Where(h => h.Target == team && !h.Blocked).Select(h => h.Kind);

    private void Reveal()
    {
        foreach (var ask in asks)
        {
            if (Teams.Majority(ask.Votes.Values) != ask.Correct) continue;
            // Thieves split the reward between them; otherwise the team keeps it.
            var thieves = hits.Where(h => h.Target == ask.Team && h.Kind == Sabotage.Steal && !h.Blocked).Select(h => h.From).ToList();
            if (thieves.Count == 0) gains[ask.Team] += Reward;
            else foreach (var thief in thieves) gains[thief] += Reward / thieves.Count;
        }
        for (var t = 0; t < teams.Count; t++) coins[t] += gains[t];
        Stage = SabotageStage.Result;
    }

    private int? TeamOf(string playerId)
    {
        var t = teams.FindIndex(team => team.Contains(playerId));
        return t < 0 ? null : t;
    }

    public SabotageView ForPlayer(string playerId, Lang lang, DateTimeOffset now)
    {
        var mine = TeamOf(playerId);
        var revealed = Stage is SabotageStage.Result or SabotageStage.Ended;
        // While answering each team sees only its own question; the result shows them all.
        var questions = asks.Where(a => revealed || (Stage == SabotageStage.Answering && a.Team == mine)).Select(a =>
        {
            var text = a.Card.TextFor(lang);
            return new MapQuestion(a.Team, text.Text, [.. a.Order.Select(i => text.Options[i])],
                [.. a.Votes.Select(v => new MapVote(v.Key, v.Value))], [.. a.Votes.Keys],
                revealed ? Teams.Majority(a.Votes.Values) : null, revealed ? a.Correct : null);
        }).ToImmutableArray();
        var myAsk = asks.FirstOrDefault(a => a.Team == mine);
        int? myPick = myAsk is not null && myAsk.Votes.TryGetValue(playerId, out var p) ? p : null;
        int? left = Stage == SabotageStage.Answering && myAsk is not null
            ? Math.Max(0, (int)Math.Ceiling((myAsk.Deadline - now).TotalSeconds)) : null;
        var best = coins.Length == 0 ? 0 : coins.Max();
        return new(
            Stage,
            Round,
            settings.Rounds,
            [.. teams.Select((t, i) => new MapTeam(i, [.. t], coins[i]))],
            mine,
            questions,
            myPick,
            left,
            Stage is SabotageStage.Answering or SabotageStage.Result ? [.. hits] : [],
            revealed ? [.. gains] : [],
            mine is { } m && buys.TryGetValue(m, out var buy) ? buy : null,
            [.. buys.Keys.Order()],
            Stage == SabotageStage.Ended ? [.. Enumerable.Range(0, teams.Count).Where(t => coins[t] == best)] : []);
    }
}
