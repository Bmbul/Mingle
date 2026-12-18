using System.Collections.Immutable;
using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.API.Rooms;

/// <summary>
/// One online room: its seats, its settings and, once started, its game. All changes go through
/// this class under a lock, so concurrent hub calls cannot corrupt the state.
/// </summary>
/// <param name="config">The admin's game settings when the room was opened; the room keeps them for its life.</param>
public sealed class Room(string code, TimeProvider clock, GameConfig? config = null)
{
    private readonly GameConfig config = config ?? new();
    public const int MaxNameLength = 24;
    private const int MaxDeckIdLength = 64;

    private readonly Lock gate = new();
    private readonly List<RoomMember> members = [];
    private string? hostId;
    /// <summary>Who has read the rules, while they are open.</summary>
    private readonly HashSet<string> read = [];
    /// <summary>Someone was told to start the game, so nobody else is.</summary>
    private bool starting;
    private RoomSettings settings = new(new GameSettings(), []);
    private GameState? game;
    /// <summary>A fact game, when the settings ask for one; then <see cref="game"/> stays null.</summary>
    private FactGame? facts;
    /// <summary>"Guess the answer", when the settings ask for it.</summary>
    private GuessGame? guess;
    /// <summary>"Who got a different question?", when the settings ask for it.</summary>
    private OddGame? odd;
    /// <summary>"Same wavelength", when the settings ask for it.</summary>
    private MatchGame? match;
    /// <summary>«Ես երբեք…», when the settings ask for it.</summary>
    private NeverGame? never;
    /// <summary>"How you see me", when the settings ask for it.</summary>
    private MirrorGame? mirror;
    private HigherGame? higher;
    private MeYouGame? meYou;
    private PickGame? pick;
    /// <summary>«Կոդը», when the settings ask for it.</summary>
    private CodeGame? codeGame;
    /// <summary>«Քարտեզի վիկտորինա», when the settings ask for it.</summary>
    private MapGame? map;
    /// <summary>«Սաբոտաժ», when the settings ask for it.</summary>
    private SabotageGame? sabotage;
    /// <summary>«Թունելներ», when the settings ask for it.</summary>
    private TunnelGame? tunnels;
    /// <summary>«Նվաճում», when the settings ask for it.</summary>
    private ConquestGame? conquest;
    /// <summary>«Փլվող հատակ», «Ապակե կամուրջ» or «Կարմիր լույս, կանաչ լույս».</summary>
    private LastStandingGame? standing;
    /// <summary>«Կտորներ», while that is the game.</summary>
    private PieceGame? pieces;
    private DefuseGame? defuse;
    private HaveGame? have;
    /// <summary>«Ասա մի բան…», while that is the game.</summary>
    private TopGame? top;
    /// <summary>«Լրտես», while that is the game.</summary>
    private SpyGame? spy;
    private MafiaGame? mafia;
    /// <summary>"Life auction", when the settings ask for it.</summary>
    private AuctionGame? auction;
    /// <summary>"Closest wins", when the settings ask for it.</summary>
    private ClosestGame? closest;
    /// <summary>The ended game went into the players' history already.</summary>
    private bool taken;
    /// <summary>Somebody pressed End before the game was over: no XP for it.</summary>
    private bool stopped;
    /// <summary>The cards of this room's ended games, and when: guests have no history of their own, so the room keeps one while it is open.</summary>
    private readonly Dictionary<string, DateTimeOffset> shown = [];
    /// <summary>Deals the questions game the way it started: cards the table has not played first.</summary>
    private ICardSelector? selector;
    private ImmutableArray<TopicInfo> topicPool = [];
    private Random topicRandom = new(0);
    private bool libraryCards;
    private ImmutableArray<TopicInfo> writtenTopics = [];

    public string Code { get; } = code;
    public RoomStage Stage { get; private set; } = RoomStage.Lobby;
    public DateTimeOffset LastActivity { get; private set; } = clock.GetUtcNow();

    public RoomSettings Settings
    {
        get { lock (gate) return settings; }
    }

    public DeckSource Source
    {
        get { lock (gate) return settings.Source; }
    }

    /// <summary>Bots don't count: they must not keep a room open.</summary>
    public bool AnyoneConnected
    {
        get { lock (gate) return members.Any(m => m.Connections.Count > 0); }
    }

    /// <param name="accountId">The signed-in account, if any: an account already in the room gets its own seat back
    /// (from another phone, even mid-game) instead of a second one.</param>
    public RoomMember Join(string name, Lang lang, string connectionId, Guid? accountId = null)
    {
        lock (gate)
        {
            if (TakeBackSeat(accountId, connectionId) is { } seat) return seat;
            if (Stage != RoomStage.Lobby) throw new RoomException("The game has already started.");
            if (members.Count >= this.config.MaxPlayers) throw new RoomException("The room is full.");

            var trimmed = (name ?? "").Trim();
            if (trimmed.Length == 0) throw new RoomException("Enter your name.");
            if (trimmed.Length > MaxNameLength) trimmed = trimmed[..MaxNameLength];

            var member = new RoomMember(Guid.NewGuid().ToString("N")[..12], trimmed, lang, RoomCodes.NewToken()) { AccountId = accountId };
            member.Connections.Add(connectionId);
            if (!topicPool.IsEmpty) member.TopicOffer = TopicDeal.Offer(topicPool, topicRandom.Next(), size: this.config.TopicOffer);
            members.Add(member);
            hostId ??= member.Id;
            Touch();
            return member;
        }
    }

    /// <summary>The host adds a bot, in the games where bots think.</summary>
    public void AddBot(string playerId, BotLevel level)
    {
        lock (gate)
        {
            RequireHost(playerId);
            var seats = BotRules.Seats(settings);
            if (!this.config.Features.Bots || seats == 0 || !Enum.IsDefined(level)) throw new RoomException("Bots cannot play this game.");
            if (members.Count >= seats) throw new RoomException("The room is full.");
            AddBots(1, level, byHost: true);
        }
    }

    /// <summary>Seats that play by themselves, for testing in any game; they speak the host's language.</summary>
    public void AddBots(int count, BotLevel level = BotLevel.Medium, bool byHost = false)
    {
        lock (gate)
        {
            if (Stage != RoomStage.Lobby) throw new RoomException("The game has already started.");
            var free = Math.Max(0, (settings.Couple ? 2 : this.config.MaxPlayers) - members.Count);
            if (count < 1) throw new RoomException("Add at least one bot.");
            if (count > free) throw new RoomException(free == 0 ? "The room is full." : settings.Couple ? "This room is for a couple: add only 1 bot." : $"The room has room for {free} more.");
            var lang = members.FirstOrDefault(m => m.Id == hostId)?.Lang ?? Lang.Hy;
            for (; count > 0; count--)
            {
                var bot = new RoomMember(Guid.NewGuid().ToString("N")[..12], BotNames.Next(lang, [.. members.Select(m => m.Name)]), lang, RoomCodes.NewToken())
                    { Bot = true, BotLevel = level, ByHost = byHost, Look = new Look("robot") };
                if (!topicPool.IsEmpty) bot.TopicOffer = TopicDeal.Offer(topicPool, topicRandom.Next(), size: this.config.TopicOffer);
                members.Add(bot);
            }
            Touch();
        }
    }

    /// <summary>One go round the bots: each may make a move, now and then, so they don't all answer at once. True when
    /// something changed. They wait while nobody is there to play with.</summary>
    public bool PlayBots(Random random)
    {
        lock (gate)
        {
            var bots = members.Where(m => m.Bot).ToList();
            if (bots.Count == 0 || !AnyoneConnected) return false;
            var ids = bots.Select(b => b.Id).ToHashSet();
            var moved = false;
            // In games of the last one standing they pick at once: every turn waits for everyone, and it shows nobody their pick.
            foreach (var bot in bots.Where(_ => standing is not null || random.Next(3) == 0))
            {
                try { moved |= BotMoves.Move(this, BuildView(bot), ids, random, bot.BotLevel); }
                catch (RoomException) { } // a random pick the rules refuse: another one next time
            }
            return moved;
        }
    }

    /// <summary>An account's seat in this room, back on this connection; null when the account has no seat here.</summary>
    public RoomMember? RejoinAccount(Guid accountId, string connectionId)
    {
        lock (gate) return TakeBackSeat(accountId, connectionId);
    }

    /// <summary>The signed-in accounts seated here (for "played with" and for checking who may invite to this room).</summary>
    public IReadOnlyList<Guid> AccountIds()
    {
        lock (gate) return [.. members.Where(m => !m.Left && m.AccountId is not null).Select(m => m.AccountId!.Value).Distinct()];
    }

    /// <summary>
    /// Once a game has ended, the cards it showed and the accounts that were seated (left ones too: they saw them),
    /// for the players' history; null before the end and after the first call. Finished: the accounts still here at the
    /// end of a game nobody stopped, and whether each won. Bots: the levels of the bots one person
    /// played with; none when two or more people finished, as that is a game like any other.
    /// </summary>
    public (IReadOnlyList<Guid> Accounts, IReadOnlyList<string> CardIds, IReadOnlyDictionary<Guid, bool> Finished, IReadOnlyList<BotLevel> Bots)? TakePlayedGame()
    {
        lock (gate)
        {
            if (Stage != RoomStage.Ended || taken) return null;
            taken = true;
            IPlaysCards? side = (IPlaysCards?)facts ?? (IPlaysCards?)guess ?? (IPlaysCards?)odd ?? (IPlaysCards?)match ?? (IPlaysCards?)never
                ?? (IPlaysCards?)mirror ?? (IPlaysCards?)higher ?? (IPlaysCards?)meYou ?? (IPlaysCards?)pick ?? (IPlaysCards?)codeGame ?? (IPlaysCards?)map ?? (IPlaysCards?)sabotage ?? (IPlaysCards?)tunnels ?? (IPlaysCards?)conquest ?? (IPlaysCards?)standing ?? (IPlaysCards?)pieces ?? (IPlaysCards?)defuse ?? (IPlaysCards?)have ?? (IPlaysCards?)top ?? (IPlaysCards?)spy ?? (IPlaysCards?)mafia ?? (IPlaysCards?)auction ?? closest;
            List<string> cards = [.. side?.PlayedCardIds ?? (game is null ? [] : Game.PlayedCardIds(game))];
            foreach (var id in cards) shown[id] = Now;
            var finished = stopped ? [] : members.Where(m => !m.Left && m.AccountId is not null)
                .DistinctBy(m => m.AccountId).ToDictionary(m => m.AccountId!.Value, m => Winners.Won(BuildView(m)));
            return ([.. members.Where(m => m.AccountId is not null).Select(m => m.AccountId!.Value).Distinct()], cards, finished,
                finished.Count > 1 ? [] : [.. members.Where(m => m.Bot).Select(m => m.BotLevel)]);
        }
    }

    /// <summary>The players' XP, for the level next to each name.</summary>
    public void SetXp(IReadOnlyDictionary<Guid, int> totals)
    {
        lock (gate)
            foreach (var m in members)
                if (m.AccountId is { } id && totals.TryGetValue(id, out var total)) m.Xp = total;
    }

    /// <summary>The players' looks from the shop, for their circles.</summary>
    public void SetLooks(IReadOnlyDictionary<Guid, Look> looks)
    {
        lock (gate)
            foreach (var m in members)
                if (m.AccountId is { } id && looks.TryGetValue(id, out var look)) m.Look = look;
    }

    /// <summary>What the game that has just ended gave each account.</summary>
    public void SetGains(IReadOnlyDictionary<Guid, XpGain> gains)
    {
        lock (gate)
            foreach (var m in members)
                if (m.AccountId is { } id && gains.TryGetValue(id, out var gain))
                    (m.Xp, m.Gain) = (gain.Total, Stage == RoomStage.Ended ? gain : null);
    }

    private RoomMember? TakeBackSeat(Guid? accountId, string connectionId)
    {
        if (accountId is null || members.FirstOrDefault(m => m.AccountId == accountId) is not { } member) return null;
        member.Connections.Add(connectionId);
        member.Left = false;
        Touch();
        return member;
    }

    /// <summary>Puts a returning player back in their seat. False if the seat or token does not match.</summary>
    public bool Rejoin(string playerId, string token, string connectionId)
    {
        lock (gate)
        {
            var member = members.FirstOrDefault(m => m.Id == playerId);
            if (member is null || !string.Equals(member.Token, token, StringComparison.Ordinal)) return false;
            member.Connections.Add(connectionId);
            member.Left = false;
            Touch();
            return true;
        }
    }

    public void Disconnect(string connectionId)
    {
        lock (gate)
        {
            foreach (var member in members) member.Connections.Remove(connectionId);
            Touch();
        }
    }

    /// <summary>Leaving in the lobby frees the seat; during a game the seat stays so the game can go on.</summary>
    public void Leave(string playerId)
    {
        lock (gate)
        {
            var member = Member(playerId);
            member.Connections.Clear();
            member.Left = true;
            if (Stage is RoomStage.Lobby or RoomStage.Rules) members.Remove(member);
            if (Stage == RoomStage.Playing && mafia is not null)
            {
                mafia.Leave(playerId, clock.GetUtcNow());
                if (mafia.Stage == MafiaStage.Ended) Stage = RoomStage.Ended;
            }
            if (Stage == RoomStage.Playing && defuse is not null)
            {
                defuse.Leave(playerId, clock.GetUtcNow());
                if (defuse.Stage == DefuseStage.Ended) Stage = RoomStage.Ended;
            }
            if (Stage == RoomStage.Playing && have is not null)
            {
                have.Leave(playerId, clock.GetUtcNow());
                if (have.Stage == HaveStage.Ended) Stage = RoomStage.Ended;
            }
            if (Stage == RoomStage.Playing && top is not null)
            {
                top.Leave(playerId, clock.GetUtcNow());
                if (top.Stage == TopStage.Ended) Stage = RoomStage.Ended;
            }
            if (Stage == RoomStage.Playing && standing is not null)
            {
                standing.Leave(playerId, clock.GetUtcNow());
                if (standing.Stage == StandingStage.Ended) Stage = RoomStage.Ended;
            }
            if (hostId == playerId)
                // With only bots left the seat keeps the room, so it still has a host when they come back.
                hostId = (members.FirstOrDefault(m => m.Connections.Count > 0 && m.Id != playerId) ?? members.FirstOrDefault(m => !m.Bot && m.Id != playerId)
                    ?? members.FirstOrDefault(m => m.Id == playerId))?.Id;
            Touch();
        }
    }

    /// <summary>The host takes a player out of the lobby; returns the connections that should hear about it.</summary>
    public IReadOnlyList<string> Remove(string hostPlayerId, string playerId)
    {
        lock (gate)
        {
            RequireHost(hostPlayerId);
            if (Stage != RoomStage.Lobby) throw new RoomException("Players can only be removed before the game starts.");
            if (playerId == hostPlayerId) throw new RoomException("Use Leave to leave the room.");
            var member = Member(playerId);
            var connections = member.Connections.ToList();
            members.Remove(member);
            Touch();
            return connections;
        }
    }

    public void UpdateSettings(string playerId, RoomSettings newSettings)
    {
        lock (gate)
        {
            RequireHost(playerId);
            if (Stage != RoomStage.Lobby) throw new RoomException("Settings can only change before the game starts.");
            settings = config.Apply(newSettings);
            // The host's bots stay only as far as the new game has seats for them.
            while (members.Count > BotRules.Seats(settings) && members.FindLastIndex(m => m.ByHost) is >= 0 and var i) members.RemoveAt(i);
            Touch();
        }
    }

    /// <summary>The topics players can be offered; every seat gets its own random offer.</summary>
    public void UseTopics(ImmutableArray<TopicInfo> pool, int seed)
    {
        lock (gate)
        {
            topicPool = pool;
            topicRandom = new Random(seed);
            foreach (var member in members) member.TopicOffer = TopicDeal.Offer(topicPool, topicRandom.Next(), size: this.config.TopicOffer);
        }
    }

    public void PickTopics(string playerId, IEnumerable<string> codes)
    {
        lock (gate)
        {
            if (Stage != RoomStage.Lobby) throw new RoomException("Topics can only change before the game starts.");
            var member = Member(playerId);
            var picks = (codes ?? []).Distinct(StringComparer.Ordinal).ToImmutableArray();
            if (picks.Length > this.config.TopicPicks) throw new RoomException($"Pick up to {this.config.TopicPicks} topics.");
            // A pick must be one of the topics this player was offered.
            if (picks.Any(c => !member.TopicOffer.Contains(c)))
                throw new RoomException("Pick from the topics you were offered.");
            member.TopicPicks = picks;
            Touch();
        }
    }

    /// <summary>
    /// Host starts an "Our topics" game: the room waits while cards are written. Returns what to write.
    /// Finish with <see cref="FinishWriting"/>, or <see cref="CancelWriting"/> if no cards could be found.
    /// </summary>
    public (ImmutableArray<TopicInfo> Topics, ImmutableArray<Lang> Languages, int PlayerCount, ImmutableArray<int> Depths) BeginWriting(string playerId)
    {
        lock (gate)
        {
            RequireHost(playerId);
            if (Stage is not (RoomStage.Lobby or RoomStage.Rules)) throw new RoomException("The game has already started.");
            if (settings.Source != DeckSource.Topics) throw new RoomException("This room does not play topics.");
            if (members.Count < Game.MinPlayers) throw new RoomException($"At least {Game.MinPlayers} players are needed.");

            var picked = members.SelectMany(m => m.TopicPicks).ToHashSet(StringComparer.Ordinal);
            if (picked.Count == 0) throw new RoomException("Nobody has picked a topic yet.");

            Stage = RoomStage.Writing;
            Touch();
            writtenTopics = [.. topicPool.Where(t => picked.Contains(t.Code))];
            return (writtenTopics,
                    [.. members.Select(m => m.Lang).Distinct().Order()],
                    members.Count,
                    ChosenDepths(settings.Depths));
        }
    }

    /// <summary>Valid depths only; all three (or none) means the usual light-to-deep mix.</summary>
    private static ImmutableArray<int> ChosenDepths(ImmutableArray<int> depths)
    {
        var valid = (depths.IsDefault ? [] : depths).Where(d => d is >= 1 and <= 3).Distinct().Order().ToImmutableArray();
        return valid.Length == 3 ? [] : valid;
    }

    public void FinishWriting(Deck cards, bool fromLibrary, int seed)
    {
        lock (gate)
        {
            if (Stage != RoomStage.Writing) throw new RoomException("No cards are being written.");
            try
            {
                game = Game.Start(members.Select(m => m.ToPlayer()), TopicDeal.SettingsFor(settings.Game, cards), [cards], seed);
            }
            catch (GameRuleException ex)
            {
                Stage = RoomStage.Lobby;
                throw new RoomException(ex.Message);
            }
            libraryCards = fromLibrary;
            Stage = game.Phase == GamePhase.Ended ? RoomStage.Ended : RoomStage.Playing;
            Touch();
        }
    }

    public void CancelWriting()
    {
        lock (gate)
        {
            if (Stage == RoomStage.Writing) Stage = RoomStage.Lobby;
            Touch();
        }
    }

    /// <summary>Every deck id the settings or the players refer to.</summary>
    public IReadOnlyList<string> WantedDeckIds()
    {
        lock (gate)
            return [.. (settings.DeckIds.IsDefault ? [] : settings.DeckIds).Concat(members.Select(m => m.DeckId).OfType<string>()).Distinct()];
    }

    public void BringDeck(string playerId, string? deckId)
    {
        lock (gate)
        {
            if (Stage != RoomStage.Lobby) throw new RoomException("Decks can only change before the game starts.");
            if (deckId is { Length: > MaxDeckIdLength }) throw new RoomException("Unknown deck.");
            Member(playerId).DeckId = string.IsNullOrWhiteSpace(deckId) ? null : deckId;
            Touch();
        }
    }

    /// <summary>Lobby: an emoji from <see cref="LobbyEmojis"/>, shown next to the player on every phone.</summary>
    public void SendEmoji(string playerId, string emoji)
    {
        lock (gate)
        {
            if (Stage != RoomStage.Lobby) throw new RoomException("Emojis are for the waiting room.");
            if (!LobbyEmojis.All.Contains(emoji)) throw new RoomException("Unknown emoji.");
            var member = Member(playerId);
            member.Emoji = emoji;
            member.EmojiCount++;
            Touch();
        }
    }

    /// <summary>Lobby: suggest the next game by its games-screen id ("closest"), or null to take it back.</summary>
    public void SuggestGame(string playerId, string? gameId)
    {
        lock (gate)
        {
            if (Stage != RoomStage.Lobby) throw new RoomException("Suggest a game in the waiting room.");
            if (gameId is not null && (gameId.Length is < 2 or > 16 || !gameId.All(char.IsAsciiLetterLower)))
                throw new RoomException("Unknown game.");
            Member(playerId).Suggestion = gameId;
            Touch();
        }
    }

    /// <summary>
    /// The host's start: first everyone reads the rules, then <see cref="Start"/> runs. False when the game shows its own
    /// rules (the games of the last one standing), and it starts at once.
    /// </summary>
    public bool OpenRules(string playerId)
    {
        lock (gate)
        {
            RequireHost(playerId);
            if (Stage != RoomStage.Lobby) throw new RoomException("The game has already started.");
            if (members.Count(m => !m.Left) < 2) throw new RoomException("At least 2 players are needed.");
            if (settings.Floor is not null || settings.Bridge is not null || settings.Light is not null || settings.Doors is not null || settings.Five is not null) return false;
            read.Clear();
            starting = false;
            Stage = RoomStage.Rules;
            Touch();
            return true;
        }
    }

    /// <summary>I have read them. True when everyone here has, and the game should start.</summary>
    public bool ReadRules(string playerId)
    {
        lock (gate)
        {
            if (Stage != RoomStage.Rules) throw new RoomException("The rules are not open.");
            read.Add(Member(playerId).Id);
            Touch();
            return TakeStart();
        }
    }

    /// <summary>
    /// True once, for whoever should start the game: every person still connected has read the rules. Bots need not, and
    /// one who dropped out does not hold the others up.
    /// </summary>
    public bool TakeStart()
    {
        lock (gate)
        {
            if (starting || Stage != RoomStage.Rules || read.Count == 0
                || !members.Where(m => !m.Bot && !m.Left && m.Connections.Count > 0).All(m => read.Contains(m.Id))) return false;
            return starting = true;
        }
    }

    /// <summary>The game could not start after all: back to the waiting room.</summary>
    public void CloseRules()
    {
        lock (gate)
        {
            if (Stage == RoomStage.Rules) Stage = RoomStage.Lobby;
            starting = false;
            Touch();
        }
    }

    public string HostId
    {
        get { lock (gate) return hostId ?? throw new RoomException("The room has nobody in it."); }
    }

    public void Start(string playerId, IEnumerable<Deck> decks, int seed, CardFreshness? fresh = null)
    {
        lock (gate)
        {
            RequireHost(playerId);
            if (Stage is not (RoomStage.Lobby or RoomStage.Rules)) throw new RoomException("The game has already started.");
            // Suggestions were for this choice; the next lobby starts fresh.
            foreach (var m in members) m.Suggestion = null;
            if (shown.Count > 0) fresh = (fresh ?? CardFreshness.None).With(shown, members.Count(m => !m.Left && !m.Bot && m.AccountId is null));
            if (settings.Facts is { } factSettings)
            {
                StartFacts(factSettings, decks, seed, fresh);
                return;
            }
            if (settings.Guess is { } guessSettings)
            {
                StartGuess(guessSettings, decks, seed, fresh);
                return;
            }
            if (settings.Never is { } neverSettings)
            {
                var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
                try
                {
                    never = new NeverGame(members.Select(m => m.ToPlayer()),
                        decks.Where(d => d.Style == DeckStyle.Never && (ids.IsEmpty || ids.Contains(d.Id))).SelectMany(d => d.Cards),
                        neverSettings, seed, fresh: fresh);
                }
                catch (NeverRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.MeYou is { } meYouSettings)
            {
                var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
                try
                {
                    meYou = new MeYouGame(members.Select(m => m.ToPlayer()),
                        decks.Where(d => d.Style == DeckStyle.MeYou && (ids.IsEmpty || ids.Contains(d.Id))).SelectMany(d => d.Cards),
                        meYouSettings, seed, fresh: fresh);
                }
                catch (MeYouRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Pick is { } pickSettings)
            {
                var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
                try
                {
                    pick = new PickGame(members.Select(m => m.ToPlayer()),
                        decks.Where(d => d.Style == DeckStyle.Pick && (ids.IsEmpty || ids.Contains(d.Id))).SelectMany(d => d.Cards),
                        pickSettings, seed, fresh: fresh);
                }
                catch (PickRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Floor is not null || settings.Bridge is not null || settings.Light is not null || settings.Doors is not null || settings.Five is not null)
            {
                var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
                // Only from decks somebody chose: none chosen, no questions.
                var questions = this.config.Features.FloorQuestions ? decks.Where(d => ids.Contains(d.Id)).SelectMany(d => d.Cards) : [];
                var players = members.Select(m => m.ToPlayer());
                try
                {
                    standing = settings.Floor is { } floor ? new FloorGame(players, floor, questions, seed, fresh)
                        : settings.Bridge is { } bridge ? new BridgeGame(players, bridge, questions, seed, fresh)
                        : settings.Doors is { } doors ? new DoorsGame(players, doors, questions, seed, fresh)
                        : settings.Five is { } five ? new FiveGame(players, five, questions, seed, fresh)
                        : new LightGame(players, settings.Light!, questions, seed, fresh);
                }
                catch (StandingRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Conquest is { } conquestSettings)
            {
                try
                {
                    conquest = new ConquestGame(members.Select(m => m.ToPlayer()), conquestSettings, seed, Now);
                }
                catch (ConquestRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Tunnels is { } tunnelSettings)
            {
                try
                {
                    tunnels = new TunnelGame(members.Select(m => m.ToPlayer()), tunnelSettings, seed);
                }
                catch (TunnelRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Defuse is { } defuseSettings)
            {
                try
                {
                    defuse = new DefuseGame(members.Select(m => m.ToPlayer()), defuseSettings, seed);
                }
                catch (DefuseRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Have is { } haveSettings)
            {
                var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
                try
                {
                    have = new HaveGame(members.Select(m => m.ToPlayer()), decks.Where(d => d.Style == DeckStyle.Spy && (ids.IsEmpty || ids.Contains(d.Id))).SelectMany(d => d.Cards),
                        haveSettings, seed, clock.GetUtcNow(), fresh);
                }
                catch (HaveRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Top is { } topSettings)
            {
                var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
                try
                {
                    top = new TopGame(members.Select(m => m.ToPlayer()),
                        decks.Where(d => d.Style == DeckStyle.Top && (ids.IsEmpty || ids.Contains(d.Id))).SelectMany(d => d.Cards),
                        topSettings, seed, clock.GetUtcNow(), fresh);
                }
                catch (TopRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Pieces is { } pieceSettings)
            {
                var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
                try
                {
                    pieces = new PieceGame(members.Select(m => m.ToPlayer()),
                        decks.Where(d => d.Style == DeckStyle.Pieces && (ids.IsEmpty || ids.Contains(d.Id))).SelectMany(d => d.Cards),
                        pieceSettings, seed, fresh);
                }
                catch (PieceRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Spy is { } spySettings)
            {
                var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
                try
                {
                    spy = new SpyGame(members.Select(m => m.ToPlayer()),
                        decks.Where(d => d.Style == DeckStyle.Spy && (ids.IsEmpty || ids.Contains(d.Id))).SelectMany(d => d.Cards),
                        spySettings, seed, fresh);
                }
                catch (SpyRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Mafia is { } mafiaSettings)
            {
                try
                {
                    mafia = new MafiaGame(members.Select(m => m.ToPlayer()), mafiaSettings, seed);
                }
                catch (MafiaRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Sabotage is { } sabotageSettings)
            {
                var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
                try
                {
                    sabotage = new SabotageGame(members.Select(m => m.ToPlayer()), sabotageSettings,
                        decks.Where(d => d.Style == DeckStyle.Quiz && (ids.IsEmpty || ids.Contains(d.Id))).SelectMany(d => d.Cards),
                        seed, fresh);
                }
                catch (SabotageRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Map is { } mapSettings)
            {
                var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
                try
                {
                    map = new MapGame(members.Select(m => m.ToPlayer()), mapSettings,
                        decks.Where(d => d.Style == DeckStyle.Quiz && (ids.IsEmpty || ids.Contains(d.Id))).SelectMany(d => d.Cards),
                        seed, fresh);
                }
                catch (MapRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.CodeGame is not null)
            {
                var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
                try
                {
                    codeGame = new CodeGame(members.Select(m => m.ToPlayer()),
                        decks.Where(d => d.Style == DeckStyle.Code && (ids.IsEmpty || ids.Contains(d.Id))).SelectMany(d => d.Cards),
                        seed, fresh);
                }
                catch (CodeRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Higher is { } higherSettings)
            {
                var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
                try
                {
                    higher = new HigherGame(members.Select(m => m.ToPlayer()),
                        decks.Where(d => d.Style == DeckStyle.Higher && (ids.IsEmpty || ids.Contains(d.Id))).SelectMany(d => d.Cards),
                        higherSettings, seed, fresh: fresh);
                }
                catch (HigherRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Mirror is { } mirrorSettings)
            {
                var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
                try
                {
                    mirror = new MirrorGame(members.Select(m => m.ToPlayer()),
                        decks.Where(d => d.Style == DeckStyle.Mirror && (ids.IsEmpty || ids.Contains(d.Id))).SelectMany(d => d.Cards),
                        mirrorSettings, seed, fresh: fresh);
                }
                catch (MirrorRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Closest is { } closestSettings)
            {
                var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
                try
                {
                    closest = new ClosestGame(members.Select(m => m.ToPlayer()),
                        decks.Where(d => d.Style == DeckStyle.Closest && (ids.IsEmpty || ids.Contains(d.Id))).SelectMany(d => d.Cards),
                        closestSettings, seed, fresh: fresh);
                }
                catch (ClosestRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Auction is { } auctionSettings)
            {
                var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
                try
                {
                    auction = new AuctionGame(members.Select(m => m.ToPlayer()),
                        decks.Where(d => d.Style == DeckStyle.Auction && (ids.IsEmpty || ids.Contains(d.Id))).SelectMany(d => d.Cards),
                        auctionSettings, seed, fresh: fresh);
                }
                catch (AuctionRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Match is { } matchSettings)
            {
                var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
                try
                {
                    match = new MatchGame(members.Select(m => m.ToPlayer()),
                        decks.Where(d => d.Style == DeckStyle.Match && (ids.IsEmpty || ids.Contains(d.Id))).SelectMany(d => d.Cards),
                        matchSettings, seed, fresh: fresh);
                }
                catch (MatchRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (settings.Odd is { } oddSettings)
            {
                var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
                try
                {
                    odd = new OddGame(members.Select(m => m.ToPlayer()),
                        decks.Where(d => d.Style == DeckStyle.Odd && (ids.IsEmpty || ids.Contains(d.Id))).SelectMany(d => d.Cards),
                        oddSettings, seed, fresh: fresh);
                }
                catch (OddRuleException ex)
                {
                    throw new RoomException(ex.Message);
                }
                Stage = RoomStage.Playing;
                Touch();
                return;
            }
            if (members.Count < Game.MinPlayers) throw new RoomException($"At least {Game.MinPlayers} players are needed.");
            if (settings.Source == DeckSource.Topics) throw new RoomException("Topics games start by writing cards.");

            var available = decks.ToList();
            var gameSettings = settings.Game;
            IEnumerable<Deck> chosen;
            if (settings.Source == DeckSource.Everyone)
            {
                // One entry per player who picked a deck that still exists, so a shared pick counts twice.
                var picks = members
                    .Select(m => available.FirstOrDefault(d => d.Id == m.DeckId))
                    .OfType<Deck>()
                    .ToList();
                if (picks.Count == 0) throw new RoomException("Nobody has picked a deck yet.");
                var mix = DeckMix.FromPicks(picks, [.. members.Select(m => m.Lang).Distinct()], seed, this.config.CardsFromEachDeck);
                if (mix.Cards.IsEmpty) throw new RoomException("The chosen decks have no cards everyone can read.");
                gameSettings = DeckMix.SettingsFor(settings.Game, mix);
                chosen = [mix];
            }
            else
            {
                chosen = settings.DeckIds.IsDefaultOrEmpty ? available : available.Where(d => settings.DeckIds.Contains(d.Id));
            }

            try
            {
                selector = fresh is null ? null : new FreshCardSelector(fresh);
                game = Game.Start(members.Select(m => m.ToPlayer()), gameSettings, chosen, seed, selector);
            }
            catch (GameRuleException ex)
            {
                throw new RoomException(ex.Message);
            }
            Stage = game.Phase == GamePhase.Ended ? RoomStage.Ended : RoomStage.Playing;
            Touch();
        }
    }

    /// <summary>Called under the lock: a fact game with prompts from the chosen fact decks.</summary>
    private void StartFacts(FactSettings factSettings, IEnumerable<Deck> decks, int seed, CardFreshness? fresh)
    {
        var min = FactGame.MinPlayers(factSettings.Kind);
        if (members.Count < min) throw new RoomException($"At least {min} players are needed.");
        var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
        var prompts = decks
            .Where(d => d.Style == DeckStyle.Facts && (ids.IsEmpty || ids.Contains(d.Id)))
            .SelectMany(d => d.Cards)
            .Where(c => c.Kind.Style == DeckStyle.Facts)
            .ToList();
        if (prompts.Count == 0) throw new RoomException("Pick a deck of prompts.");
        try
        {
            facts = new FactGame(members.Select(m => m.ToPlayer()), factSettings, prompts, seed, fresh: fresh);
        }
        catch (FactRuleException ex)
        {
            throw new RoomException(ex.Message);
        }
        Stage = RoomStage.Playing;
        Touch();
    }

    /// <summary>Called under the lock: "Guess the answer" with the guess cards of the chosen decks.</summary>
    private void StartGuess(GuessSettings guessSettings, IEnumerable<Deck> decks, int seed, CardFreshness? fresh)
    {
        var ids = settings.DeckIds.IsDefault ? [] : settings.DeckIds;
        try
        {
            guess = new GuessGame(members.Select(m => m.ToPlayer()),
                decks.Where(d => d.Style == DeckStyle.Guess && (ids.IsEmpty || ids.Contains(d.Id))).SelectMany(d => d.Cards),
                guessSettings, seed, fresh: fresh);
        }
        catch (GuessRuleException ex)
        {
            throw new RoomException(ex.Message);
        }
        Stage = RoomStage.Playing;
        Touch();
    }

    /// <summary>
    /// One move in "Guess the answer". <paramref name="turnOrHost"/>: only the player whose turn it is may make it, or
    /// the host (so a game goes on when that player drops).
    /// </summary>
    public void ActOnGuess(string playerId, Action<GuessGame> move, bool turnOrHost = false, bool hostOnly = false) =>
        ActOn<GuessGame, GuessRuleException>(playerId, () => guess, move, g => g.Stage == GuessStage.Ended, hostOnly, g =>
        {
            if (turnOrHost && g.TurnPlayer.Id != playerId && hostId != playerId)
                throw new RoomException("Only the player whose turn it is can do that.");
        });

    /// <summary>One move in "Who got a different question?"; <paramref name="hostOnly"/> for the host's moves.</summary>
    public void ActOnOdd(string playerId, Action<OddGame> move, bool hostOnly = false) =>
        ActOn<OddGame, OddRuleException>(playerId, () => odd, move, g => g.Stage == OddStage.Ended, hostOnly);

    /// <summary>One move in «Ես երբեք…»; <paramref name="hostOnly"/> for the host's moves.</summary>
    public void ActOnNever(string playerId, Action<NeverGame> move, bool hostOnly = false) =>
        ActOn<NeverGame, NeverRuleException>(playerId, () => never, move, g => g.Stage == NeverStage.Ended, hostOnly);

    /// <summary>One move in "How you see me"; <paramref name="hostOnly"/> for the host's moves.</summary>
    public void ActOnMirror(string playerId, Action<MirrorGame> move, bool hostOnly = false) =>
        ActOn<MirrorGame, MirrorRuleException>(playerId, () => mirror, move, g => g.Stage == MirrorStage.Ended, hostOnly);

    /// <summary>One move in "Higher or lower"; <paramref name="hostOnly"/> for the host's moves.</summary>
    public void ActOnHigher(string playerId, Action<HigherGame> move, bool hostOnly = false) =>
        ActOn<HigherGame, HigherRuleException>(playerId, () => higher, move, g => g.Stage == HigherStage.Ended, hostOnly);

    /// <summary>One move in «Ես, թե՞ դու».</summary>
    public void ActOnMeYou(string playerId, Action<MeYouGame> move) =>
        ActOn<MeYouGame, MeYouRuleException>(playerId, () => meYou, move, g => g.Stage == MeYouStage.Ended, false);

    /// <summary>One move in «Մեր ընտրությունը».</summary>
    public void ActOnPick(string playerId, Action<PickGame> move) =>
        ActOn<PickGame, PickRuleException>(playerId, () => pick, move, g => g.Stage == PickStage.Ended, false);

    /// <summary>One move in «Կոդը».</summary>
    public void ActOnCode(string playerId, Action<CodeGame> move) =>
        ActOn<CodeGame, CodeRuleException>(playerId, () => codeGame, move, g => g.Stage == CodeStage.Ended, false);

    /// <summary>One move in «Քարտեզի վիկտորինա»; <paramref name="hostOnly"/> for the host's moves.</summary>
    public void ActOnMap(string playerId, Action<MapGame> move, bool hostOnly = false) =>
        ActOn<MapGame, MapRuleException>(playerId, () => map, move, g => g.Stage == MapStage.Ended, hostOnly);

    /// <summary>One move in «Սաբոտաժ»; <paramref name="hostOnly"/> for the host's moves.</summary>
    public void ActOnSabotage(string playerId, Action<SabotageGame> move, bool hostOnly = false) =>
        ActOn<SabotageGame, SabotageRuleException>(playerId, () => sabotage, move, g => g.Stage == SabotageStage.Ended, hostOnly);

    /// <summary>One move in «Թունելներ»; <paramref name="hostOnly"/> for the host's moves.</summary>
    public void ActOnTunnels(string playerId, Action<TunnelGame> move, bool hostOnly = false) =>
        ActOn<TunnelGame, TunnelRuleException>(playerId, () => tunnels, move, g => g.Stage == TunnelStage.Ended, hostOnly);

    /// <summary>One move in «Փլվող հատակ», «Ապակե կամուրջ» or «Կարմիր լույս, կանաչ լույս»; <paramref name="hostOnly"/> for the host's moves.</summary>
    public void ActOnStanding(string playerId, Action<LastStandingGame> move, bool hostOnly = false) =>
        ActOn<LastStandingGame, StandingRuleException>(playerId, () => standing, move, g => g.Stage == StandingStage.Ended, hostOnly);

    /// <summary>One move in «Նվաճում»; <paramref name="hostOnly"/> for the host's moves.</summary>
    public void ActOnConquest(string playerId, Action<ConquestGame> move, bool hostOnly = false) =>
        ActOn<ConquestGame, ConquestRuleException>(playerId, () => conquest, move, g => g.Stage == ConquestStage.Ended, hostOnly);

    /// <summary>One move in «Կտորներ»; the last round's Next ends the room's game.</summary>
    public void ActOnPieces(string playerId, Action<PieceGame> move, bool hostOnly = false) =>
        ActOn<PieceGame, PieceRuleException>(playerId, () => pieces, move, g => g.Stage == PieceStage.Ended, hostOnly);

    /// <summary>One move in «Կտրիր լարը»; the end of the last bomb ends the room's game.</summary>
    public void ActOnDefuse(string playerId, Action<DefuseGame> move, bool hostOnly = false) =>
        ActOn<DefuseGame, DefuseRuleException>(playerId, () => defuse, move, g => g.Stage == DefuseStage.Ended, hostOnly);

    /// <summary>One move in «Ի՞նչ ունեմ»; the last board's Next ends the room's game.</summary>
    public void ActOnHave(string playerId, Action<HaveGame> move, bool hostOnly = false) =>
        ActOn<HaveGame, HaveRuleException>(playerId, () => have, move, g => g.Stage == HaveStage.Ended, hostOnly);

    /// <summary>One move in «Ասա մի բան…»; the last question's Next ends the room's game.</summary>
    public void ActOnTop(string playerId, Action<TopGame> move, bool hostOnly = false) =>
        ActOn<TopGame, TopRuleException>(playerId, () => top, move, g => g.Stage == TopStage.Ended, hostOnly);

    /// <summary>One move in «Լրտես»; <paramref name="hostOnly"/> for the host's moves.</summary>
    public void ActOnSpy(string playerId, Action<SpyGame> move, bool hostOnly = false) =>
        ActOn<SpyGame, SpyRuleException>(playerId, () => spy, move, g => g.Stage == SpyStage.Ended, hostOnly);

    /// <summary>One move in «Մաֆիա»; <paramref name="hostOnly"/> for the host's moves, <paramref name="speakerOrHost"/>
    /// for ending a speech.</summary>
    public void ActOnMafia(string playerId, Action<MafiaGame> move, bool hostOnly = false, bool speakerOrHost = false) =>
        ActOn<MafiaGame, MafiaRuleException>(playerId, () => mafia, move, g => g.Stage == MafiaStage.Ended, hostOnly, g =>
        {
            if (speakerOrHost && g.SpeakerId != playerId && hostId != playerId)
                throw new RoomException("Only the one speaking can do that.");
        });

    /// <summary>The room's clock, for the games that time their answers.</summary>
    public DateTimeOffset Now => clock.GetUtcNow();

    /// <summary>One move in "Closest wins"; <paramref name="hostOnly"/> for the host's moves.</summary>
    public void ActOnClosest(string playerId, Action<ClosestGame> move, bool hostOnly = false) =>
        ActOn<ClosestGame, ClosestRuleException>(playerId, () => closest, move, g => g.Stage == ClosestStage.Ended, hostOnly);

    /// <summary>One move in "Life auction"; <paramref name="hostOnly"/> for the host's moves.</summary>
    public void ActOnAuction(string playerId, Action<AuctionGame> move, bool hostOnly = false) =>
        ActOn<AuctionGame, AuctionRuleException>(playerId, () => auction, move, g => g.Stage == AuctionStage.Ended, hostOnly);

    /// <summary>One move in "Same wavelength"; <paramref name="hostOnly"/> for the host's moves.</summary>
    public void ActOnMatch(string playerId, Action<MatchGame> move, bool hostOnly = false) =>
        ActOn<MatchGame, MatchRuleException>(playerId, () => match, move, g => g.Stage == MatchStage.Ended, hostOnly);

    /// <summary>One move in the fact game; <paramref name="hostOnly"/> for moves only the host may make.</summary>
    public void ActOnFacts(string playerId, Action<FactGame> move, bool hostOnly = false) =>
        ActOn<FactGame, FactRuleException>(playerId, () => facts, move, g => g.Stage == FactStage.Ended, hostOnly);

    /// <summary>
    /// One move in a side game, under the lock: the game must be running and the player in the room (the host, for
    /// host-only moves); the game's own rule errors become room errors, and a game that ends ends the room's game.
    /// </summary>
    /// <param name="current">Reads the game field inside the lock, where it cannot change underneath.</param>
    private void ActOn<TGame, TRule>(string playerId, Func<TGame?> current, Action<TGame> move, Func<TGame, bool> ended,
        bool hostOnly, Action<TGame>? check = null) where TGame : class where TRule : Exception
    {
        lock (gate)
        {
            if (Stage != RoomStage.Playing || current() is not { } game) throw new RoomException("No game is in progress.");
            Member(playerId);
            if (hostOnly) RequireHost(playerId);
            check?.Invoke(game);
            try
            {
                move(game);
            }
            catch (TRule ex)
            {
                throw new RoomException(ex.Message);
            }
            if (ended(game)) Stage = RoomStage.Ended;
            Touch();
        }
    }

    /// <summary>Applies one game action for the calling player. The player id always comes from the server.</summary>
    public void Act(string playerId, GameAction action)
    {
        lock (gate)
        {
            if ((facts is not null || guess is not null || odd is not null || match is not null || never is not null || mirror is not null || auction is not null || closest is not null || higher is not null || meYou is not null || pick is not null || codeGame is not null || map is not null || sabotage is not null || tunnels is not null || conquest is not null || standing is not null || pieces is not null || defuse is not null || have is not null || top is not null || spy is not null || mafia is not null) && action is EndGame)
            {
                EndSideGame(playerId);
                return;
            }
            if (Stage != RoomStage.Playing || game is null) throw new RoomException("No game is in progress.");
            if (action.PlayerId != playerId) throw new RoomException("Players can only act for themselves.");
            if (action is ShowAnswersNow) RequireHost(playerId);
            try
            {
                game = Game.Apply(game, action, selector);
            }
            catch (GameRuleException ex)
            {
                throw new RoomException(ex.Message);
            }
            stopped = action is EndGame;
            if (game.Phase == GamePhase.Ended) Stage = RoomStage.Ended;
            Touch();
        }
    }

    /// <summary>
    /// "New game, same group": after a game, the host takes everyone back to the lobby to pick and start the next
    /// one. The settings, the decks people brought and the topic picks stay; players who pressed Leave are dropped.
    /// </summary>
    public void BackToLobby(string playerId)
    {
        lock (gate)
        {
            Member(playerId);
            RequireHost(playerId);
            if (Stage != RoomStage.Ended) throw new RoomException("The game is not over yet.");
            members.RemoveAll(m => m.Left);
            if (hostId is not null && members.All(m => m.Id != hostId)) hostId = members.FirstOrDefault(m => !m.Bot)?.Id;
            game = null;
            facts = null;
            guess = null;
            odd = null;
            match = null;
            never = null;
            mirror = null;
            higher = null;
            meYou = null;
            pick = null;
            codeGame = null;
            map = null;
            sabotage = null;
            tunnels = null;
            conquest = null;
            standing = null;
            pieces = null;
            defuse = null;
            have = null;
            top = null;
            spy = null;
            mafia = null;
            auction = null;
            closest = null;
            libraryCards = false;
            writtenTopics = [];
            (taken, stopped) = (false, false);
            foreach (var m in members) m.Gain = null;
            selector = null;
            Stage = RoomStage.Lobby;
            Touch();
        }
    }

    private void EndSideGame(string playerId)
    {
        if (Stage != RoomStage.Playing) throw new RoomException("No game is in progress.");
        Member(playerId);
        facts?.End();
        guess?.End();
        odd?.End();
        match?.End();
        never?.End();
        mirror?.End();
        higher?.End();
        meYou?.End();
        pick?.End();
        codeGame?.End();
        map?.End();
        sabotage?.End();
        tunnels?.End();
        conquest?.End();
        standing?.End();
        pieces?.End();
        defuse?.End();
        have?.End();
        top?.End();
        spy?.End();
        mafia?.End();
        auction?.End();
        closest?.End();
        stopped = true;
        Stage = RoomStage.Ended;
        Touch();
    }

    /// <summary>Every open connection with the view that belongs to it.</summary>
    /// <summary>Everyone's connections but this player's.</summary>
    public IReadOnlyList<string> ConnectionsOfOthers(string playerId)
    {
        lock (gate) return [.. members.Where(m => m.Id != playerId).SelectMany(m => m.Connections)];
    }

    public IReadOnlyList<(string ConnectionId, RoomView View)> ViewsForEveryone()
    {
        lock (gate)
        {
            return [.. members.SelectMany(m => m.Connections.Select(c => (c, BuildView(m))))];
        }
    }

    public RoomView ViewFor(string playerId)
    {
        lock (gate) return BuildView(Member(playerId));
    }

    private RoomView BuildView(RoomMember viewer)
    {
        var players = members
            .Select(m => new RoomPlayer(m.Id, m.Name, m.Lang, m.Id == hostId, m.Connected, m.DeckId, !m.TopicPicks.IsEmpty,
                m.Emoji, m.EmojiCount, m.Suggestion, this.config.Features.Levels && m.Xp is { } xp ? this.config.Xp.LevelAt(xp) : null, m.AccountId?.ToString(), m.Look, m.Bot ? m.BotLevel : null))
            .ToImmutableArray();

        GameView? gameView = Stage == RoomStage.Playing && game is not null ? GameViews.ForPlayer(game, viewer.Id) : null;
        GameSummary? summary = Stage == RoomStage.Ended && game is not null ? Summarize(game, viewer.Lang, writtenTopics) : null;

        TopicChoice? topics = null;
        if (settings.Source == DeckSource.Topics && Stage == RoomStage.Lobby)
        {
            var byCode = topicPool.ToDictionary(t => t.Code);
            var shown = viewer.TopicOffer;
            topics = new TopicChoice(
                [.. shown.Where(byCode.ContainsKey).Select(c => new TopicOption(c, byCode[c].NameFor(viewer.Lang)))],
                viewer.TopicPicks,
                this.config.TopicPicks);
        }

        var factView = Stage is RoomStage.Playing or RoomStage.Ended ? facts?.ForPlayer(viewer.Id, viewer.Lang, viewer.Id == hostId) : null;
        var guessView = Stage is RoomStage.Playing or RoomStage.Ended ? guess?.ForPlayer(viewer.Id, viewer.Lang) : null;
        var oddView = Stage is RoomStage.Playing or RoomStage.Ended ? odd?.ForPlayer(viewer.Id, viewer.Lang) : null;
        var matchView = Stage is RoomStage.Playing or RoomStage.Ended ? match?.ForPlayer(viewer.Id, viewer.Lang) : null;
        var neverView = Stage is RoomStage.Playing or RoomStage.Ended ? never?.ForPlayer(viewer.Id, viewer.Lang) : null;
        var mirrorView = Stage is RoomStage.Playing or RoomStage.Ended ? mirror?.ForPlayer(viewer.Id, viewer.Lang) : null;
        var auctionView = Stage is RoomStage.Playing or RoomStage.Ended ? auction?.ForPlayer(viewer.Id, viewer.Lang) : null;
        var closestView = Stage is RoomStage.Playing or RoomStage.Ended ? closest?.ForPlayer(viewer.Id, viewer.Lang) : null;
        var higherView = Stage is RoomStage.Playing or RoomStage.Ended ? higher?.ForPlayer(viewer.Id, viewer.Lang) : null;
        var meYouView = Stage is RoomStage.Playing or RoomStage.Ended ? meYou?.ForPlayer(viewer.Id, viewer.Lang) : null;
        var pickView = Stage is RoomStage.Playing or RoomStage.Ended ? pick?.ForPlayer(viewer.Id, viewer.Lang) : null;
        var codeView = Stage is RoomStage.Playing or RoomStage.Ended ? codeGame?.ForPlayer(viewer.Id, viewer.Lang) : null;
        var mapView = Stage is RoomStage.Playing or RoomStage.Ended ? map?.ForPlayer(viewer.Id, viewer.Lang, clock.GetUtcNow()) : null;
        var sabotageView = Stage is RoomStage.Playing or RoomStage.Ended ? sabotage?.ForPlayer(viewer.Id, viewer.Lang, clock.GetUtcNow()) : null;
        var tunnelView = Stage is RoomStage.Playing or RoomStage.Ended ? tunnels?.ForPlayer(viewer.Id, clock.GetUtcNow()) : null;
        var conquestView = Stage is RoomStage.Playing or RoomStage.Ended ? conquest?.ForPlayer(viewer.Id, clock.GetUtcNow()) : null;
        var lastStanding = Stage is RoomStage.Playing or RoomStage.Ended ? standing : null;
        var floorView = (lastStanding as FloorGame)?.ForPlayer(viewer.Id, viewer.Lang, clock.GetUtcNow());
        var bridgeView = (lastStanding as BridgeGame)?.ForPlayer(viewer.Id, viewer.Lang, clock.GetUtcNow());
        var lightView = (lastStanding as LightGame)?.ForPlayer(viewer.Id, viewer.Lang, clock.GetUtcNow());
        var doorsView = (lastStanding as DoorsGame)?.ForPlayer(viewer.Id, viewer.Lang, clock.GetUtcNow());
        var fiveView = (lastStanding as FiveGame)?.ForPlayer(viewer.Id, viewer.Lang, clock.GetUtcNow());
        var pieceView = Stage is RoomStage.Playing or RoomStage.Ended ? pieces?.ForPlayer(viewer.Id, viewer.Lang, clock.GetUtcNow()) : null;
        var defuseView = Stage is RoomStage.Playing or RoomStage.Ended ? defuse?.ForPlayer(viewer.Id, clock.GetUtcNow()) : null;
        var haveView = Stage is RoomStage.Playing or RoomStage.Ended ? have?.ForPlayer(viewer.Id, viewer.Lang, clock.GetUtcNow()) : null;
        var topView = Stage is RoomStage.Playing or RoomStage.Ended ? top?.ForPlayer(viewer.Id, viewer.Lang, clock.GetUtcNow()) : null;
        var spyView = Stage is RoomStage.Playing or RoomStage.Ended ? spy?.ForPlayer(viewer.Id, viewer.Lang, clock.GetUtcNow()) : null;
        var mafiaView = Stage is RoomStage.Playing or RoomStage.Ended ? mafia?.ForPlayer(viewer.Id, clock.GetUtcNow()) : null;
        return new RoomView(Code, Stage, viewer.Id, players, settings, gameView, summary, topics, libraryCards, factView, guessView, oddView, matchView, neverView,
            mirrorView, auctionView, closestView, higherView, meYouView, pickView, codeView, mapView, sabotageView, tunnelView, pieceView, spyView, mafiaView, viewer.Gain, defuseView, haveView, topView, conquestView, floorView, bridgeView, lightView, doorsView, fiveView, Stage == RoomStage.Rules ? [.. read] : []);
    }

    private static GameSummary Summarize(GameState state, Lang lang, ImmutableArray<TopicInfo> topics)
    {
        var liked = state.History.Where(h => h.Likes > 0).ToList();
        // Only "Our topics" games offer their cards to keep; other games already play saved decks.
        string? cards = null;
        if (!topics.IsEmpty)
        {
            var name = string.Join(", ", topics.Select(t => t.NameFor(lang)));
            cards = DeckJson.Write(new Deck("topics", ImmutableDictionary<Lang, string>.Empty.Add(lang, name), state.Pool));
        }
        return new GameSummary(
            state.History.Count(h => !h.Passed),
            state.History.Count(h => h.Passed),
            [.. liked.Select(h => new LikedCard(h.Card.KindId, h.Card.Depth, h.Card.TextFor(lang).Text))],
            cards,
            [.. liked.Select(h => h.Card.Id)]);
    }

    private RoomMember Member(string playerId) =>
        members.FirstOrDefault(m => m.Id == playerId) ?? throw new RoomException("You are not in this room.");

    /// <summary>Read under the lock, inside a move.</summary>
    public bool IsHost(string playerId) => hostId == playerId;

    private void RequireHost(string playerId)
    {
        if (hostId != playerId) throw new RoomException("Only the host can do that.");
    }

    private void Touch() => LastActivity = clock.GetUtcNow();
}
