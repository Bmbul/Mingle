using System.Collections.Immutable;

namespace Mingle.Engine;

public enum MafiaRole { Citizen, Sheriff, Mafia, Don }

/// <summary>Roles: everyone reads their card. Meeting: the first night, the mafia meet and nobody is shot. Speeches,
/// Voting: the day. TieSpeeches: the tied ones speak again before a new vote. Lift: the same tie twice, so do all of
/// them leave? LastWords: whoever just left speaks. Night: a shot and the two checks.</summary>
public enum MafiaStage { Roles, Meeting, Speeches, Voting, TieSpeeches, Lift, LastWords, Night, Ended }

/// <summary>What just happened. NoVote: not enough players were put up. Stayed: a tie nobody left after.</summary>
public enum MafiaNewsKind { Killed, Missed, VotedOut, NoVote, Stayed }

public sealed record MafiaNews(MafiaNewsKind Kind, ImmutableArray<string> Players);

/// <param name="SpeechSeconds">A player's speech, and their last words; picked in setup.</param>
/// <param name="TieSeconds">The extra speech of a tied player.</param>
/// <param name="MeetSeconds">The first night, when the don sets the order of the shots.</param>
/// <param name="TwoFrom">From this many players there are two mafia, the don among them.</param>
public sealed record MafiaSettings(int SpeechSeconds = 30, int TieSeconds = 30, int VoteSeconds = 20, int MeetSeconds = 30,
    int NightSeconds = 30, int TwoFrom = 7, int ThreeFrom = 10, int FourFrom = 13)
{
    public int MafiaFor(int players) => players >= FourFrom ? 4 : players >= ThreeFrom ? 3 : players >= TwoFrom ? 2 : 1;
}

public sealed record MafiaVote(string VoterId, string ForId);

/// <param name="Role">Null when the viewer may not know it.</param>
public sealed record MafiaSeat(string Id, bool Out, MafiaRole? Role);

/// <param name="Found">For the sheriff: they are mafia. For the don: they are the sheriff.</param>
public sealed record MafiaCheck(string PlayerId, bool Found);

/// <summary>Everything one player's screen needs; nobody's screen gets a role its player may not know.</summary>
/// <param name="Seats">Everyone, in the order they sit; a player's number is their place here, from 1.</param>
/// <param name="Speakers">Who speaks in this round, in order.</param>
/// <param name="Nominees">Put up for the vote, in order; in a vote, whom it is between.</param>
/// <param name="MyNominee">Whom the viewer put up today.</param>
/// <param name="Votes">The last vote, once it is closed.</param>
/// <param name="VotedIds">Who has voted, in the vote going on.</param>
/// <param name="MyLift">The viewer's vote on whether all the tied ones leave.</param>
/// <param name="KillOrder">For the mafia: whom the don wants shot, in order.</param>
/// <param name="MyShot">My first pick of the night: the mafia's shot; nothing comes of anyone else's.</param>
/// <param name="MyCheck">My second pick: the don's or the sheriff's check; nothing comes of anyone else's.</param>
/// <param name="Checks">What the viewer's checks have shown so far.</param>
/// <param name="Suspects">The three the first one shot names in their last words.</param>
/// <param name="CanName">The viewer may name them now.</param>
/// <param name="TownWon">At the end; null when the game was stopped early.</param>
public sealed record MafiaView(
    MafiaStage Stage,
    int Day,
    MafiaRole? Role,
    ImmutableArray<MafiaSeat> Seats,
    int MafiaCount,
    ImmutableArray<string> ReadyIds,
    ImmutableArray<string> Speakers,
    string? SpeakerId,
    ImmutableArray<string> Nominees,
    string? MyNominee,
    ImmutableArray<string> VotedIds,
    string? MyVote,
    bool? MyLift,
    ImmutableArray<MafiaVote> Votes,
    ImmutableArray<string> KillOrder,
    string? MyShot,
    string? MyCheck,
    ImmutableArray<MafiaCheck> Checks,
    ImmutableArray<string> Suspects,
    bool CanName,
    MafiaNews? News,
    bool? TownWon,
    int? SecondsLeft);

public sealed class MafiaRuleException(string message) : Exception(message);

/// <summary>
/// «Մաֆիա» by the rules of the clubs: citizens, a sheriff, the mafia and their don, no doctor. By day everyone speaks
/// in turn and may put one player up, then they vote among those; by night the mafia shoot, and it counts only when
/// all of them pick the same player, the don looks for the sheriff and the sheriff for the mafia. The role of whoever
/// leaves stays hidden. The town wins when the mafia are gone, the mafia when they are as many as the rest.
/// Online everyone acts on their own phone and the clock moves the game on. On one phone a judge who does not play
/// runs it: <see cref="EndMeeting"/>, <see cref="CountVotes"/>, <see cref="CloseLift"/> and <see cref="EndNight"/>
/// say what happened at the table. Not thread-safe.
/// </summary>
public sealed class MafiaGame : IPlaysCards
{
    public const int MinPlayers = 6;
    /// <summary>How many the first one shot names.</summary>
    public const int SuspectCount = 3;
    /// <summary>From the last pick of a night to the morning.</summary>
    public const int DawnSeconds = 4;

    private readonly MafiaSettings settings;
    private readonly ImmutableArray<string> seats;
    private readonly Dictionary<string, MafiaRole> roles;
    private readonly HashSet<string> outs = [];
    private readonly HashSet<string> ready = [];
    private readonly List<string> killOrder = [];
    private readonly Dictionary<string, List<MafiaCheck>> checks = [];

    private readonly List<string> speakers = [];
    private int turn;
    private int firstSeat = -1;
    private readonly Dictionary<string, string> nominations = [];
    private readonly List<string> nominees = [];
    /// <summary>The last vote today ended in a tie of exactly the ones who are up now.</summary>
    private bool tied;
    private readonly Dictionary<string, string> votes = [];
    private readonly Dictionary<string, bool> lift = [];
    private readonly Dictionary<string, string> shots = [];
    private readonly Dictionary<string, string> looks = [];
    private int nights;
    private bool shotAtNight;
    private string? namer;
    private readonly List<string> suspects = [];
    private MafiaNews? news;
    private bool? townWon;
    private DateTimeOffset deadline;
    /// <summary>The screens play a closed vote out first; the next clock waits for that.</summary>
    private TimeSpan reveal;

    public MafiaStage Stage { get; private set; } = MafiaStage.Roles;
    public int Day { get; private set; }

    public MafiaGame(IEnumerable<Player> players, MafiaSettings settings, int seed)
    {
        seats = [.. players.Select(p => p.Id)];
        if (seats.Length < MinPlayers) throw new MafiaRuleException($"At least {MinPlayers} players are needed.");
        if (settings.SpeechSeconds is < 10 or > 300) throw new MafiaRuleException("A speech is 10 to 300 seconds.");
        this.settings = settings;
        var random = new Random(seed);
        var mafia = settings.MafiaFor(seats.Length);
        roles = seats.OrderBy(_ => random.Next()).Select((id, i) => (id, i)).ToDictionary(x => x.id, x =>
            x.i == 0 ? MafiaRole.Don : x.i < mafia ? MafiaRole.Mafia : x.i == mafia ? MafiaRole.Sheriff : MafiaRole.Citizen);
    }

    public IEnumerable<string> PlayedCardIds => [];

    public MafiaRole RoleOf(string playerId) => roles[playerId];
    public bool IsMafia(string playerId) => roles[playerId] is MafiaRole.Mafia or MafiaRole.Don;

    private IEnumerable<string> Alive => seats.Where(id => !outs.Contains(id));
    private int AliveCount => seats.Length - outs.Count;

    // ---- Roles and the first night ----

    public void Ready(string playerId, DateTimeOffset now)
    {
        Need(MafiaStage.Roles);
        Playing(playerId);
        ready.Add(playerId);
        if (Alive.All(ready.Contains)) Begin(now);
    }

    /// <summary>Start without waiting for everyone to say they are ready.</summary>
    public void Begin(DateTimeOffset now)
    {
        Need(MafiaStage.Roles);
        Go(MafiaStage.Meeting, settings.MeetSeconds, now);
    }

    /// <summary>The don puts a player in the order of the shots, or takes them out of it.</summary>
    public void Order(string playerId, string targetId)
    {
        Need(MafiaStage.Meeting);
        Playing(playerId);
        Playing(targetId);
        if (RoleOf(playerId) != MafiaRole.Don) throw new MafiaRuleException("Only the don sets the order.");
        if (!killOrder.Remove(targetId)) killOrder.Add(targetId);
    }

    public void EndMeeting(DateTimeOffset now)
    {
        Need(MafiaStage.Meeting);
        StartDay(now);
    }

    // ---- The day ----

    /// <summary>The speaker puts a player up for the vote: one a day, and they may change their mind while they speak.</summary>
    public void Nominate(string playerId, string targetId)
    {
        Need(MafiaStage.Speeches);
        Playing(targetId);
        if (speakers[turn] != playerId) throw new MafiaRuleException("Not your turn to speak.");
        var mine = nominations.GetValueOrDefault(playerId);
        if (mine != targetId && nominees.Contains(targetId)) throw new MafiaRuleException("They are up already.");
        if (mine is not null)
        {
            nominees.Remove(mine);
            nominations.Remove(playerId);
        }
        if (mine == targetId) return;
        nominations[playerId] = targetId;
        nominees.Add(targetId);
    }

    /// <summary>The one speaking is done, before their time is up.</summary>
    public void Spoken(DateTimeOffset now)
    {
        if (Stage is not (MafiaStage.Speeches or MafiaStage.TieSpeeches or MafiaStage.LastWords)) throw new MafiaRuleException("Nobody is speaking.");
        turn++;
        NextSpeech(now);
    }

    public string? SpeakerId => Stage is MafiaStage.Speeches or MafiaStage.TieSpeeches or MafiaStage.LastWords ? speakers[turn] : null;

    /// <summary>Whom I vote out; can change until everyone has voted.</summary>
    public void Vote(string playerId, string targetId, DateTimeOffset now)
    {
        Need(MafiaStage.Voting);
        Playing(playerId);
        if (!nominees.Contains(targetId)) throw new MafiaRuleException("They are not up for the vote.");
        votes[playerId] = targetId;
        if (votes.Count == AliveCount) CloseVote(now);
    }

    /// <summary>The judge's count of hands for each nominee, in their order; whoever did not vote counts for the last one.</summary>
    public void CountVotes(IReadOnlyList<int> counts, DateTimeOffset now)
    {
        Need(MafiaStage.Voting);
        if (counts.Count != nominees.Count || counts.Any(c => c < 0) || counts.Sum() != AliveCount) throw new MafiaRuleException("Every player has one vote.");
        Decide([.. nominees.Where((_, i) => counts[i] == counts.Max())], now);
    }

    public void VoteLift(string playerId, bool leave, DateTimeOffset now)
    {
        Need(MafiaStage.Lift);
        Playing(playerId);
        lift[playerId] = leave;
        if (lift.Count == AliveCount) CloseLift(lift.Values.Count(v => v) * 2 > AliveCount, now);
    }

    /// <summary>Whether more than half wanted all the tied ones out.</summary>
    public void CloseLift(bool leave, DateTimeOffset now)
    {
        Need(MafiaStage.Lift);
        if (leave) PutOut([.. nominees], MafiaNewsKind.VotedOut, now);
        else NobodyLeaves(MafiaNewsKind.Stayed, now);
    }

    /// <summary>The first one shot names a suspect in their last words, or takes the name back.</summary>
    public void Suspect(string playerId, string targetId)
    {
        Need(MafiaStage.LastWords);
        if (namer is null || playerId != namer) throw new MafiaRuleException("Only the first one shot names suspects.");
        if (!seats.Contains(targetId) || targetId == playerId) throw new MafiaRuleException("Pick somebody else.");
        if (suspects.Remove(targetId)) return;
        if (suspects.Count == SuspectCount) throw new MafiaRuleException($"Only {SuspectCount}.");
        suspects.Add(targetId);
    }

    // ---- The night ----

    /// <summary>My first pick of the night. Everyone picks, so tapping gives nobody away; only the mafia's picks shoot.</summary>
    public void Shoot(string playerId, string targetId, DateTimeOffset now)
    {
        Need(MafiaStage.Night);
        Playing(playerId);
        Playing(targetId);
        shots[playerId] = targetId;
        NightOver(now);
    }

    /// <summary>My second pick: the don's and the sheriff's check, one a night. Everyone else's does nothing.</summary>
    public void Look(string playerId, string targetId, DateTimeOffset now)
    {
        Need(MafiaStage.Night);
        Playing(playerId);
        Playing(targetId);
        if (!looks.TryAdd(playerId, targetId)) throw new MafiaRuleException("One check a night.");
        if (roles[playerId] is MafiaRole.Don or MafiaRole.Sheriff)
        {
            if (!checks.TryGetValue(playerId, out var mine)) checks[playerId] = mine = [];
            mine.Add(new(targetId, roles[playerId] == MafiaRole.Don ? roles[targetId] == MafiaRole.Sheriff : IsMafia(targetId)));
        }
        NightOver(now);
    }

    /// <summary>The night is over: who was shot, or null for a miss.</summary>
    public void EndNight(string? victim, DateTimeOffset now)
    {
        Need(MafiaStage.Night);
        if (victim is null)
        {
            news = new(MafiaNewsKind.Missed, []);
            StartDay(now);
            return;
        }
        Playing(victim);
        // As in the clubs: only after the first shots, and not when the first day already took two.
        namer = nights == 1 && outs.Count < 2 ? victim : null;
        PutOut([victim], MafiaNewsKind.Killed, now);
    }

    // ---- The clock, leaving, the end ----

    /// <summary>The time for this step is up: on to the next one. Too early does nothing.</summary>
    public void TimeUp(DateTimeOffset now)
    {
        if (now < deadline) return;
        switch (Stage)
        {
            case MafiaStage.Meeting: EndMeeting(now); break;
            case MafiaStage.Speeches or MafiaStage.TieSpeeches or MafiaStage.LastWords: Spoken(now); break;
            case MafiaStage.Voting: CloseVote(now); break;
            case MafiaStage.Lift: CloseLift(lift.Values.Count(v => v) * 2 > AliveCount, now); break;
            case MafiaStage.Night: CloseNight(now); break;
        }
    }

    /// <summary>A player left for good: they are out, so a mafia player who is gone does not make every shot miss.</summary>
    public void Leave(string playerId, DateTimeOffset now)
    {
        if (Stage == MafiaStage.Ended || !seats.Contains(playerId)) return;
        var wasIn = outs.Add(playerId);
        if (wasIn && Won()) return;
        var wasUp = nominees.Remove(playerId);
        votes.Remove(playerId);
        lift.Remove(playerId);
        shots.Remove(playerId);
        killOrder.Remove(playerId);
        switch (Stage)
        {
            case MafiaStage.Roles:
                if (Alive.All(ready.Contains)) Begin(now);
                break;
            // Somebody who was up is gone: that is enough for one day.
            case MafiaStage.TieSpeeches or MafiaStage.Voting or MafiaStage.Lift when wasUp:
                votes.Clear();
                NobodyLeaves(MafiaNewsKind.Stayed, now);
                break;
            case MafiaStage.Speeches or MafiaStage.LastWords:
                var at = speakers.IndexOf(playerId);
                if (at < turn) break;
                speakers.RemoveAt(at);
                if (at == turn) NextSpeech(now);
                break;
            case MafiaStage.Voting when votes.Count == AliveCount: CloseVote(now); break;
            case MafiaStage.Lift when lift.Count == AliveCount: CloseLift(lift.Values.Count(v => v) * 2 > AliveCount, now); break;
            case MafiaStage.Night: NightOver(now); break;
        }
    }

    public void End() => Stage = MafiaStage.Ended;

    private void StartDay(DateTimeOffset now)
    {
        Day++;
        nominations.Clear();
        nominees.Clear();
        votes.Clear();
        tied = false;
        // Each day starts with the next player after the one who started the day before.
        var start = firstSeat + 1;
        var order = Enumerable.Range(start, seats.Length).Select(i => seats[i % seats.Length]).Where(id => !outs.Contains(id)).ToList();
        firstSeat = seats.IndexOf(order[0]);
        Speak(MafiaStage.Speeches, order, now);
    }

    private void Speak(MafiaStage stage, IEnumerable<string> who, DateTimeOffset now)
    {
        speakers.Clear();
        speakers.AddRange(who);
        turn = 0;
        Go(stage, stage == MafiaStage.TieSpeeches ? settings.TieSeconds : settings.SpeechSeconds, now);
    }

    private void NextSpeech(DateTimeOffset now)
    {
        if (turn < speakers.Count)
        {
            Go(Stage, Stage == MafiaStage.TieSpeeches ? settings.TieSeconds : settings.SpeechSeconds, now);
            return;
        }
        if (Stage == MafiaStage.LastWords)
        {
            if (shotAtNight) StartDay(now);
            else StartNight(now);
        }
        else if (Stage == MafiaStage.TieSpeeches) StartVote(now);
        else if (nominees.Count == 0 || (nominees.Count == 1 && Day == 1)) NobodyLeaves(MafiaNewsKind.NoVote, now);
        // With one name every vote goes to it, cast or not.
        else if (nominees.Count == 1) PutOut([.. nominees], MafiaNewsKind.VotedOut, now);
        else StartVote(now);
    }

    private void StartVote(DateTimeOffset now)
    {
        votes.Clear();
        Go(MafiaStage.Voting, settings.VoteSeconds, now);
    }

    private void CloseVote(DateTimeOffset now)
    {
        foreach (var id in Alive) votes.TryAdd(id, nominees[^1]);
        reveal = TimeSpan.FromMilliseconds(votes.Count * SpyGame.RevealVoteMs + SpyGame.RevealPauseMs);
        var most = nominees.Max(n => votes.Values.Count(v => v == n));
        Decide([.. nominees.Where(n => votes.Values.Count(v => v == n) == most)], now);
    }

    /// <param name="top">The ones with the most votes, in the order they were put up.</param>
    private void Decide(List<string> top, DateTimeOffset now)
    {
        if (top.Count == 1)
        {
            PutOut(top, MafiaNewsKind.VotedOut, now);
            return;
        }
        var again = tied && top.Count == nominees.Count;
        tied = true;
        nominees.Clear();
        nominees.AddRange(top);
        if (!again) Speak(MafiaStage.TieSpeeches, top, now);
        // The clubs' limits: never the whole table, nor three out of nine.
        else if (top.Count == AliveCount || (top.Count == 3 && AliveCount == 9)) NobodyLeaves(MafiaNewsKind.Stayed, now);
        else
        {
            lift.Clear();
            Go(MafiaStage.Lift, settings.VoteSeconds, now);
        }
    }

    private void NobodyLeaves(MafiaNewsKind why, DateTimeOffset now)
    {
        news = new(why, []);
        StartNight(now);
    }

    private void PutOut(List<string> who, MafiaNewsKind how, DateTimeOffset now)
    {
        news = new(how, [.. who]);
        shotAtNight = how == MafiaNewsKind.Killed;
        if (!shotAtNight) namer = null;
        foreach (var id in who)
        {
            outs.Add(id);
            killOrder.Remove(id);
        }
        if (!Won()) Speak(MafiaStage.LastWords, who, now);
    }

    private void StartNight(DateTimeOffset now)
    {
        nights++;
        shots.Clear();
        looks.Clear();
        Go(MafiaStage.Night, settings.NightSeconds, now);
    }

    /// <summary>The night ends early only when everyone has picked twice, so its length says nothing about anyone;
    /// a moment later, so the last one to pick sees what their check showed.</summary>
    private void NightOver(DateTimeOffset now)
    {
        var soon = now.AddSeconds(DawnSeconds);
        if (soon < deadline && Alive.All(id => shots.ContainsKey(id) && looks.ContainsKey(id))) deadline = soon;
    }

    private void CloseNight(DateTimeOffset now)
    {
        var picks = Alive.Where(IsMafia).Select(shots.GetValueOrDefault).Distinct().ToList();
        EndNight(picks.Count == 1 ? picks[0] : null, now);
    }

    private bool Won()
    {
        var mafia = Alive.Count(IsMafia);
        if (mafia > 0 && mafia * 2 < AliveCount) return false;
        townWon = mafia == 0;
        Stage = MafiaStage.Ended;
        return true;
    }

    private void Go(MafiaStage stage, int seconds, DateTimeOffset now)
    {
        Stage = stage;
        deadline = now.Add(reveal).AddSeconds(seconds);
        reveal = TimeSpan.Zero;
    }

    private void Need(MafiaStage stage)
    {
        if (Stage != stage) throw new MafiaRuleException("Not the time for that.");
    }

    private void Playing(string playerId)
    {
        if (!seats.Contains(playerId) || outs.Contains(playerId)) throw new MafiaRuleException("They are not in the game.");
    }

    public MafiaView ForPlayer(string playerId, DateTimeOffset now)
    {
        var known = seats.Contains(playerId);
        // Whoever is out sees every role, but only once they have said their last words.
        var all = Stage == MafiaStage.Ended || (outs.Contains(playerId) && !(Stage == MafiaStage.LastWords && speakers.Contains(playerId)));
        return View(playerId, known ? roles[playerId] : null, known && IsMafia(playerId), all, now);
    }

    /// <summary>The judge's phone, which knows everything.</summary>
    public MafiaView ForJudge(DateTimeOffset now) => View("", null, true, true, now);

    private MafiaView View(string me, MafiaRole? role, bool mafia, bool all, DateTimeOffset now) => new(
        Stage,
        Day,
        role,
        [.. seats.Select(id => new MafiaSeat(id, outs.Contains(id), all || id == me || (mafia && IsMafia(id)) ? roles[id] : null))],
        roles.Keys.Count(IsMafia),
        [.. ready],
        SpeakerId is null ? [] : [.. speakers],
        SpeakerId,
        Stage is MafiaStage.Speeches or MafiaStage.Voting or MafiaStage.TieSpeeches or MafiaStage.Lift ? [.. nominees] : [],
        nominations.GetValueOrDefault(me),
        Stage == MafiaStage.Voting ? [.. votes.Keys] : Stage == MafiaStage.Lift ? [.. lift.Keys] : [],
        votes.GetValueOrDefault(me),
        lift.TryGetValue(me, out var leave) ? leave : null,
        Stage == MafiaStage.Voting ? [] : [.. votes.Select(v => new MafiaVote(v.Key, v.Value))],
        mafia ? [.. killOrder] : [],
        shots.GetValueOrDefault(me),
        looks.GetValueOrDefault(me),
        [.. checks.GetValueOrDefault(me) ?? []],
        [.. suspects],
        Stage == MafiaStage.LastWords && namer is not null && (me == namer || me == ""),
        news,
        townWon,
        Stage is MafiaStage.Roles or MafiaStage.Ended ? null : Math.Max(0, (int)Math.Ceiling((deadline - now).TotalSeconds)));
}
