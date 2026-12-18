using System.Collections.Immutable;
using Mingle.API.Ai;
using Microsoft.AspNetCore.SignalR;
using Mingle.API.Rooms;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.Engine;

namespace Mingle.API.Hubs;

/// <summary>
/// Real-time rooms. The server holds the game; each connection is bound to one seat, and after
/// every change each player receives only their own view.
/// </summary>
public sealed class GameHub(RoomRegistry rooms, IDeckSource decks, UserDeckStore userDecks, ITopicSource topics, ICardWriter writer,
    DailyLimit limit, Admin.GameConfigStore config, CardPlayStore cardPlays, XpAwards xp, ProfileStore profiles, CoinStore coins, RoomBroadcaster broadcaster, ILogger<GameHub> log) : Hub<IGameClient>, IGameHub
{
    private const string RoomKey = "room";
    private const string PlayerKey = "player";

    public async Task<JoinResult> CreateRoom(string name, Lang lang, RoomSettings settings)
    {
        RequireAccount();
        await RequireAvailable(settings);
        await LeavePreviousRoom(); // only once the new room can be made
        var room = rooms.Create();
        room.UseTopics(await topics.GetPickableTopicsAsync(Context.ConnectionAborted), Random.Shared.Next());
        var member = Guard(() => room.Join(name, lang, Context.ConnectionId, Account));
        Guard(() => room.UpdateSettings(member.Id, settings));
        Bind(room, member.Id);
        await ShowLevels(room);
        await Broadcast(room);
        return new JoinResult(room.Code, member.Id, member.Token);
    }

    public async Task<JoinResult> JoinRoom(string code, string name, Lang lang)
    {
        RequireAccount();
        var room = rooms.Find(code) ?? throw new HubException("Room not found.");
        await LeavePreviousRoom(room);
        var member = Guard(() => room.Join(name, lang, Context.ConnectionId, Account));
        Bind(room, member.Id);
        await ShowLevels(room);
        await Broadcast(room);
        return new JoinResult(room.Code, member.Id, member.Token);
    }

    /// <summary>A signed-in player's own seat in this room, on this phone (it may have joined from another one); null if none.</summary>
    public async Task<JoinResult?> RejoinAccount(string code)
    {
        var room = rooms.Find(code);
        if (room is null || Account is not { } account) return null;
        await LeavePreviousRoom(room);
        if (room.RejoinAccount(account, Context.ConnectionId) is not { } member) return null;
        Bind(room, member.Id);
        await Broadcast(room);
        return new JoinResult(room.Code, member.Id, member.Token);
    }

    /// <summary>The signed-in account on this connection (from the sign-in cookie), or null for a guest.</summary>
    /// <summary>Online games need an account: it keeps your seat and the cards you have played.</summary>
    private void RequireAccount()
    {
        if (Account is null) throw new HubException(SignInFirst);
    }

    /// <summary>The host picks and starts only games open at their level; the others in the room need nothing.
    /// A game already running plays on.</summary>
    private async Task RequireAvailable(RoomSettings settings)
    {
        if (!config.Current.CanPlay(settings.GameId(), await LevelAsync(Account is { } me ? [me] : []))) throw new HubException(GameConfig.GameOff);
    }

    /// <param name="ct">The caller's connection by default; a start after someone left must not stop when they go.</param>
    private async Task<int> LevelAsync(IReadOnlyCollection<Guid> accounts, CancellationToken? ct = null) =>
        accounts.Count > 0 && config.Current.AnyLocked() ? await xp.LevelAsync(accounts, ct ?? Context.ConnectionAborted) : 1;

    /// <summary>The players' levels and looks, next to their names; the room works without them.</summary>
    private async Task ShowLevels(Room room)
    {
        try
        {
            var accounts = room.AccountIds();
            var totals = await xp.TotalsAsync(accounts, CancellationToken.None);
            room.SetXp(accounts.ToDictionary(a => a, a => totals.GetValueOrDefault(a)));
            room.SetLooks((await coins.LooksAsync(accounts, CancellationToken.None)).ToDictionary(l => l.Key, l => Controllers.ShopController.ToLook(l.Value) ?? Look.None));
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Could not read the players' XP.");
        }
    }

    public const string SignInFirst = "Sign in to play online.";

    private Guid? Account => Context.User is { } user ? Controllers.AccountController.AccountId(user) : null;

    public async Task<bool> Rejoin(string code, string playerId, string token)
    {
        var room = rooms.Find(code);
        if (room is null) return false;
        await LeavePreviousRoom(room);
        if (!room.Rejoin(playerId, token, Context.ConnectionId)) return false;
        Bind(room, playerId);
        await Broadcast(room);
        return true;
    }

    public async Task UpdateSettings(RoomSettings settings)
    {
        await RequireAvailable(settings);
        await Change((room, me) => room.UpdateSettings(me, settings));
    }

    public Task BringDeck(string? deckId) => Change((room, me) => room.BringDeck(me, deckId));

    public Task PickTopics(ImmutableArray<string> codes) => Change((room, me) => room.PickTopics(me, codes.IsDefault ? [] : codes));

    public Task SendEmoji(string emoji) => Change((room, me) => room.SendEmoji(me, emoji ?? ""));

    public Task SuggestGame(string? gameId) => Change((room, me) => room.SuggestGame(me, gameId));

    /// <summary>The host's start: everyone reads the rules first, and the last one to read starts the game.</summary>
    public async Task StartGame()
    {
        var (room, me) = Seat();
        await RequireAvailable(room.Settings); // it may have been locked while the room was waiting
        if (Guard(() => room.OpenRules(me))) await Broadcast(room);
        else await StartNow(room, me, Context.ConnectionAborted);
    }

    public async Task ReadRules()
    {
        var (room, me) = Seat();
        if (Guard(() => room.ReadRules(me))) await StartRead(room, Context.ConnectionAborted);
        else await Broadcast(room);
    }

    /// <summary>Everyone has read the rules: the game starts as the host's; if it can't, the room goes back to waiting.</summary>
    private async Task StartRead(Room room, CancellationToken ct)
    {
        try
        {
            await StartNow(room, room.HostId, ct);
        }
        catch
        {
            room.CloseRules();
            await Broadcast(room);
            throw;
        }
    }

    private async Task StartNow(Room room, string me, CancellationToken ct)
    {
        if (room.Source == DeckSource.Topics)
        {
            await StartTopicsGame(room, me, ct);
            return;
        }
        var available = await decks.GetDecksAsync(room.AccountIds(), ct);
        // Decks made in the editor are not in the starter list; load the ones this room uses by id.
        var userDeckIds = room.WantedDeckIds()
            .Where(id => available.All(d => d.Id != id))
            .Select(id => Guid.TryParse(id, out var g) ? g : Guid.Empty)
            .Where(g => g != Guid.Empty)
            .ToList();
        if (userDeckIds.Count > 0) available = available.AddRange(await userDecks.OpenAsync(userDeckIds, room.AccountIds(), ct: ct));
        var level = await LevelAsync(room.AccountIds(), ct); // everyone may bring a deck, so the highest level counts
        available = [.. available.Where(d => config.Current.CanPlayDeck(d.Id, level))];
        var fresh = await FreshnessAsync(room, ct);
        Guard(() => room.Start(me, available, Random.Shared.Next(), fresh));
        await Broadcast(room);
    }

    /// <summary>What the players at the table have played before, so the game deals them new cards.</summary>
    private async Task<CardFreshness?> FreshnessAsync(Room room, CancellationToken? ct = null)
    {
        try
        {
            var seen = await cardPlays.SeenAsync(room.AccountIds(), ct ?? Context.ConnectionAborted);
            return seen.Count == 0 ? null : new CardFreshness(seen.ToDictionary(s => s.CardId, s => new CardSeen(s.By, s.Last)));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "Could not read the played cards.");
            return null;
        }
    }

    /// <summary>What the signed-in players told about themselves, for personal AI cards; nothing if it can't be read.</summary>
    private async Task<ImmutableArray<string>> AboutPlayersAsync(Room room, CancellationToken? ct = null)
    {
        try
        {
            return [.. await profiles.DescribeAsync(room.AccountIds(), ct ?? Context.ConnectionAborted)];
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "Could not read the players' profiles.");
            return [];
        }
    }

    /// <summary>
    /// Everyone sees "writing your cards" while the AI works. If it cannot (no key, error, daily
    /// limit), library cards on the picked topics are used, so the game always starts.
    /// </summary>
    private async Task StartTopicsGame(Room room, string me, CancellationToken ct)
    {
        var (picked, languages, playerCount, depths) = Guard(() => room.BeginWriting(me));
        await Broadcast(room);

        var seed = Random.Shared.Next();
        try
        {
            Deck cards;
            var fromLibrary = false;
            try
            {
                var visitor = Context.GetHttpContext()?.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                if (writer.IsAvailable && !limit.TryTakeFor(visitor, config.Current.AiPerVisitor))
                    throw new CardWriterException("This visitor's AI share for today is used up.");
                // Not tied to the host's connection: if the host drops, the room still gets its cards.
                var about = await AboutPlayersAsync(room, ct);
                var written = await writer.WriteAsync(new CardRequest(picked, languages, playerCount, Count: config.Current.TopicCards, Depths: depths,
                    Players: about), CancellationToken.None);
                cards = new Deck("topics", ImmutableDictionary<Lang, string>.Empty, written);
            }
            catch (CardWriterException ex)
            {
                if (writer.IsAvailable) log.LogWarning("Using library cards: {Reason}", ex.Message);
                cards = TopicDeal.FromLibrary((await decks.GetDecksAsync([], CancellationToken.None)).Where(d => config.Current.Deck(d.Id).State == Access.Open), [.. picked.Select(t => t.Code)], languages, seed, config.Current.TopicCards, depths: depths);
                fromLibrary = true;
            }
            Guard(() => room.FinishWriting(cards, fromLibrary, seed));
        }
        catch
        {
            room.CancelWriting();
            await Broadcast(room);
            throw;
        }
        await Broadcast(room);
    }

    public Task SubmitAnswer(Answer answer) => Change((room, me) => room.Act(me, new SubmitAnswer(me, answer)));
    public Task Pass() => Change((room, me) => room.Act(me, new PassCard(me)));
    public Task Next() => Change((room, me) => room.Act(me, new NextCard(me)));
    public Task RevealAnswers() => Change((room, me) => room.Act(me, new ShowAnswersNow(me)));
    public Task React(bool? liked) => Change((room, me) => room.Act(me, new ReactToCard(me, liked)));
    public Task EndGame() => Change((room, me) => room.Act(me, new EndGame(me)));
    public Task BackToLobby() => Change((room, me) => room.BackToLobby(me));

    // Swipe-driven "Next" calls only move on from the revealed card. Several players can swipe at once; the late ones
    // arrive after the card has changed and must do nothing, not skip the new card.
    public Task WriteFacts(ImmutableArray<string> facts, int marked) =>
        Change((room, me) => room.ActOnFacts(me, f => f.Write(me, facts.IsDefault ? [] : facts, marked)));
    public Task ChooseTopic(int index, string topicId) =>
        Change((room, me) => room.ActOnFacts(me, f => f.ChoosePrompt(me, index, topicId ?? "", room.IsHost(me))));
    public Task BeginFacts() => Change((room, me) => room.ActOnFacts(me, f => f.Begin(), hostOnly: true));
    public Task VoteFact(string choice) => Change((room, me) => room.ActOnFacts(me, f => f.Vote(me, choice ?? "")));
    public Task RevealFact() => Change((room, me) => room.ActOnFacts(me, f => f.Reveal(), hostOnly: true));
    public Task NextFact() => Change((room, me) => room.ActOnFacts(me, f => { if (f.Stage == FactStage.Revealed) f.Next(); }));

    public Task WriteGuess(string text) => Change((room, me) => room.ActOnGuess(me, g => g.Write(me, text ?? "")));
    public Task RevealGuesses() => Change((room, me) => room.ActOnGuess(me, g => g.Reveal(), hostOnly: true));
    public Task MarkGuess(string playerId, bool right) => Change((room, me) => room.ActOnGuess(me, g => g.Mark(playerId ?? "", right), turnOrHost: true));
    public Task NextGuess() => Change((room, me) => room.ActOnGuess(me, g => { if (g.Stage == GuessStage.Marking) g.Next(); }, turnOrHost: true));

    public Task AnswerOdd(string text) => Change((room, me) => room.ActOnOdd(me, g => g.Answer(me, text ?? "")));
    public Task StartOddVote() => Change((room, me) => room.ActOnOdd(me, g => g.StartVoting(), hostOnly: true));
    public Task VoteOdd(string playerId) => Change((room, me) => room.ActOnOdd(me, g => g.Vote(me, playerId ?? "")));
    public Task RevealOdd() => Change((room, me) => room.ActOnOdd(me, g => g.Reveal(), hostOnly: true));
    public Task NextOdd() => Change((room, me) => room.ActOnOdd(me, g => { if (g.Stage == OddStage.Revealed) g.Next(); }));

    public Task AnswerMatch(string text) => Change((room, me) => room.ActOnMatch(me, g => g.Answer(me, text ?? "")));
    public Task RevealMatch() => Change((room, me) => room.ActOnMatch(me, g => g.Reveal(), hostOnly: true));
    public Task JoinMatch(string key, string intoKey) => Change((room, me) => room.ActOnMatch(me, g => g.Join(key ?? "", intoKey ?? ""), hostOnly: true));
    public Task NextMatch() => Change((room, me) => room.ActOnMatch(me, g => { if (g.Stage == MatchStage.Revealed) g.Next(); }));

    public Task AnswerNever(bool has) => Change((room, me) => room.ActOnNever(me, g => g.Answer(me, has)));
    public Task GuessNever(ImmutableArray<string> playerIds) =>
        Change((room, me) => room.ActOnNever(me, g => g.Guess(me, playerIds.IsDefault ? [] : playerIds)));
    public Task MoveNeverOn() => Change((room, me) => room.ActOnNever(me, g =>
    {
        if (g.Stage == NeverStage.Answering) g.StartGuessing();
        else g.Reveal();
    }, hostOnly: true));
    public Task NextNever() => Change((room, me) => room.ActOnNever(me, g => { if (g.Stage == NeverStage.Revealed) g.Next(); }));

    public Task PlaceMirror(int value) => Change((room, me) => room.ActOnMirror(me, g => g.Place(me, value)));
    public Task RevealMirror() => Change((room, me) => room.ActOnMirror(me, g => g.Reveal(), hostOnly: true));
    public Task SkipMirror() => Change((room, me) => room.ActOnMirror(me, g => g.Skip(), hostOnly: true));
    public Task RateHigher(ImmutableArray<int> scores) =>
        Change((room, me) => room.ActOnHigher(me, g => g.Rate(me, scores.IsDefault ? [] : scores)));
    public Task BeginHigher() => Change((room, me) => room.ActOnHigher(me, g => g.Begin(), hostOnly: true));
    public Task GuessHigher(HigherGuess guess) => Change((room, me) => room.ActOnHigher(me, g => g.Guess(me, guess)));
    public Task GuessHigherDifference(int difference) => Change((room, me) => room.ActOnHigher(me, g => g.GuessDifference(me, difference)));
    public Task OpenHigher() => Change((room, me) => room.ActOnHigher(me, g => g.Open(me)));
    public Task RevealHigher() => Change((room, me) => room.ActOnHigher(me, g => g.Reveal(), hostOnly: true));
    public Task PickMeYou(string playerId) => Change((room, me) => room.ActOnMeYou(me, g => g.Pick(me, playerId)));
    public Task SetCode(string code) => Change((room, me) => room.ActOnCode(me, g => g.SetCode(me, code ?? "")));

    public Task AnswerCode(ImmutableArray<int> aboutMe, ImmutableArray<int> guessOther) =>
        Change((room, me) => room.ActOnCode(me, g => g.Answer(me, aboutMe.IsDefault ? [] : aboutMe, guessOther.IsDefault ? [] : guessOther)));

    public Task MoveCode(CodeMove move) => Change((room, me) => room.ActOnCode(me, g => g.Move(me, move ?? throw new CodeRuleException("No move."))));

    public Task ShuffleMap(int teams) => Change((room, me) => room.ActOnMap(me, g => g.Shuffle(teams), hostOnly: true));
    public Task BeginMap() => Change((room, me) => room.ActOnMap(me, g => g.Begin(), hostOnly: true));
    public Task ChooseMap(string district, bool siege) => Change((room, me) => room.ActOnMap(me, g => g.Choose(me, district ?? "", room.Now, siege)));
    public Task AnswerMap(int option) => Change((room, me) => room.ActOnMap(me, g => g.Answer(me, option, room.Now)));
    public Task TimeUpMap() => Change((room, me) => room.ActOnMap(me, g => g.TimeUp(room.Now)));
    public Task NextMap() => Change((room, me) => room.ActOnMap(me, g => { if (g.Stage == MapStage.Result) g.Next(room.Now); }, hostOnly: true));

    public Task ShuffleSabotage(int teams) => Change((room, me) => room.ActOnSabotage(me, g => g.Shuffle(teams), hostOnly: true));
    public Task BeginSabotage() => Change((room, me) => room.ActOnSabotage(me, g => g.Begin(room.Now), hostOnly: true));
    public Task AnswerSabotage(int option) => Change((room, me) => room.ActOnSabotage(me, g => g.Answer(me, option, room.Now)));
    public Task TimeUpSabotage() => Change((room, me) => room.ActOnSabotage(me, g => g.TimeUp(room.Now)));
    public Task NextSabotage() => Change((room, me) => room.ActOnSabotage(me, g => { if (g.Stage == SabotageStage.Result) g.Next(); }, hostOnly: true));
    public Task BuySabotage(Sabotage? kind, int? target) => Change((room, me) => room.ActOnSabotage(me, g => g.Buy(me, kind, target, room.Now)));
    public Task CloseSabotageShop() => Change((room, me) => room.ActOnSabotage(me, g => { if (g.Stage == SabotageStage.Shop) g.CloseShop(room.Now); }, hostOnly: true));

    public Task ReadyTunnel() => Change((room, me) => room.ActOnTunnels(me, g => { if (g.Stage == TunnelStage.Roles) g.Ready(me, room.Now); }));
    public Task BeginTunnel() => Change((room, me) => room.ActOnTunnels(me, g => { if (g.Stage == TunnelStage.Roles) g.Begin(room.Now); }, hostOnly: true));
    public Task PowerTunnel(TraitorPower kind, string targetId) => Change((room, me) => room.ActOnTunnels(me, g => g.UsePower(me, kind, targetId ?? "")));
    public Task RecruitTunnel(string targetId) => Change((room, me) => room.ActOnTunnels(me, g => g.Recruit(me, targetId ?? "")));
    public Task GuessTunnel(string targetId) => Change((room, me) => room.ActOnTunnels(me, g => g.Guess(me, targetId ?? "")));
    public Task CheckTunnel(string targetId) => Change((room, me) => room.ActOnTunnels(me, g => g.Check(me, targetId ?? "")));
    public Task ChooseTunnel(int door) => Change((room, me) => room.ActOnTunnels(me, g => g.Choose(me, door)));
    public Task TimeUpTunnel() => Change((room, me) => room.ActOnTunnels(me, g => g.TimeUp(room.Now)));
    public Task NextTunnel() => Change((room, me) => room.ActOnTunnels(me, g => { if (g.Stage == TunnelStage.Reveal) g.Next(room.Now); }, hostOnly: true));
    public Task VoteTunnel(string targetId) => Change((room, me) => room.ActOnTunnels(me, g => g.Vote(me, targetId ?? "")));
    public Task CloseTunnelVote() => Change((room, me) => room.ActOnTunnels(me, g => { if (g.Stage == TunnelStage.Vote) g.CloseVote(); }, hostOnly: true));

    public Task ReadStanding() => Change((room, me) => room.ActOnStanding(me, g => g.Read(me, room.Now)));
    public Task PickStanding(int turn, int tile) => Change((room, me) => room.ActOnStanding(me, g => g.Pick(me, turn, tile, room.Now)));
    public Task TimeUpStanding() => Change((room, me) => room.ActOnStanding(me, g => g.TimeUp(room.Now)));
    public Task AskStanding(int offered, string targetId) => Change((room, me) => room.ActOnStanding(me, g => g.Ask(me, offered, targetId)));
    public Task AnsweredStanding(bool skip) => Change((room, me) => room.ActOnStanding(me, g => g.Answered(me, skip, room.Now)));
    public Task DropStandingQuestion() => Change((room, me) => room.ActOnStanding(me, g => g.DropQuestion(room.Now), hostOnly: true));
    public async Task RunLight(int turn, ImmutableArray<int> log)
    {
        var (room, me) = Seat();
        var taken = false;
        Guard(() => room.ActOnStanding(me, g => taken = g is LightGame light && light.Run(me, turn, log, room.Now)));
        if (taken) await Clients.Clients(room.ConnectionsOfOthers(me)).Ran(turn, me, log);
    }
    public Task ChooseLight(LightTwist twist, ImmutableArray<string> targets) => Change((room, me) => room.ActOnStanding(me, g => (g as LightGame)?.Choose(me, twist, targets)));
    public Task NextStanding() => Change((room, me) => room.ActOnStanding(me, g => { if (g.Stage == StandingStage.Result) g.Next(room.Now); }, hostOnly: true));

    public Task SendConquest(ConquestOrders orders) =>
        Change((room, me) => room.ActOnConquest(me, g => g.Send(me, orders ?? throw new ConquestRuleException("No orders."), room.Now)));
    public Task TimeUpConquest() => Change((room, me) => room.ActOnConquest(me, g => g.TimeUp(room.Now)));
    public Task NextConquest() => Change((room, me) => room.ActOnConquest(me, g => { if (g.Stage == ConquestStage.Reveal) g.Next(room.Now); }, hostOnly: true));

    public Task ReadySpy() => Change((room, me) => room.ActOnSpy(me, g => g.Ready(me, room.Now)));
    public Task BeginSpy() => Change((room, me) => room.ActOnSpy(me, g => g.Begin(room.Now), hostOnly: true));
    public Task AskedSpy() => Change((room, me) => room.ActOnSpy(me, g => g.Asked(me, room.Now)));
    public Task VoteSpy(string targetId) => Change((room, me) => room.ActOnSpy(me, g => g.Vote(me, targetId ?? "", room.Now)));
    public Task ClaimSpy() => Change((room, me) => room.ActOnSpy(me, g => g.Claim(me, room.Now)));
    public Task JudgeSpy(bool right) => Change((room, me) => room.ActOnSpy(me, g => g.Judge(me, right)));
    public Task TimeUpSpy() => Change((room, me) => room.ActOnSpy(me, g => g.TimeUp(room.Now)));
    public Task NextSpy() => Change((room, me) => room.ActOnSpy(me, g => { if (g.Stage == SpyStage.Result) g.Next(room.Now); }, hostOnly: true));

    public Task ReadyMafia() => Change((room, me) => room.ActOnMafia(me, g => g.Ready(me, room.Now)));
    public Task BeginMafia() => Change((room, me) => room.ActOnMafia(me, g => g.Begin(room.Now), hostOnly: true));
    public Task OrderMafia(string targetId) => Change((room, me) => room.ActOnMafia(me, g => g.Order(me, targetId ?? "")));
    public Task NominateMafia(string targetId) => Change((room, me) => room.ActOnMafia(me, g => g.Nominate(me, targetId ?? "")));
    public Task SpokenMafia() => Change((room, me) => room.ActOnMafia(me, g => g.Spoken(room.Now), speakerOrHost: true));
    public Task VoteMafia(string targetId) => Change((room, me) => room.ActOnMafia(me, g => g.Vote(me, targetId ?? "", room.Now)));
    public Task LiftMafia(bool leave) => Change((room, me) => room.ActOnMafia(me, g => g.VoteLift(me, leave, room.Now)));
    public Task SuspectMafia(string targetId) => Change((room, me) => room.ActOnMafia(me, g => g.Suspect(me, targetId ?? "")));
    public Task ShootMafia(string targetId) => Change((room, me) => room.ActOnMafia(me, g => g.Shoot(me, targetId ?? "", room.Now)));
    public Task LookMafia(string targetId) => Change((room, me) => room.ActOnMafia(me, g => g.Look(me, targetId ?? "", room.Now)));
    public Task TimeUpMafia() => Change((room, me) => room.ActOnMafia(me, g => g.TimeUp(room.Now)));

    public Task ShufflePieces(int teams) => Change((room, me) => room.ActOnPieces(me, g => g.Shuffle(teams), hostOnly: true));
    public Task BeginPieces() => Change((room, me) => room.ActOnPieces(me, g => g.Begin(room.Now), hostOnly: true));
    public Task AnswerPieces(int option) => Change((room, me) => room.ActOnPieces(me, g => g.Answer(me, option, room.Now)));
    public Task TimeUpPieces() => Change((room, me) => room.ActOnPieces(me, g => g.TimeUp(room.Now)));
    public Task NextPieces() => Change((room, me) => room.ActOnPieces(me, g => { if (g.Stage == PieceStage.Result) g.Next(room.Now); }, hostOnly: true));

    public Task ShuffleDefuse(int teams) => Change((room, me) => room.ActOnDefuse(me, g => g.Shuffle(teams), hostOnly: true));
    public Task BeginDefuse() => Change((room, me) => room.ActOnDefuse(me, g => g.Begin(), hostOnly: true));
    public Task ReadyDefuse() => Change((room, me) => room.ActOnDefuse(me, g => g.Ready(me, room.Now)));
    public Task PressDefuse(int puzzle, int value) => Change((room, me) => room.ActOnDefuse(me, g => g.Press(me, puzzle, value, room.Now)));
    public Task TimeUpDefuse() => Change((room, me) => room.ActOnDefuse(me, g => g.TimeUp(room.Now)));

    public Task ChooseHave(int word) => Change((room, me) => room.ActOnHave(me, g => g.Choose(me, word, room.Now)));
    public Task AskHave(string targetId) => Change((room, me) => room.ActOnHave(me, g => g.Ask(me, targetId)));
    public Task AnswerHave(HaveAnswer answer) => Change((room, me) => room.ActOnHave(me, g => g.Answer(me, answer, room.Now)));
    public Task GuessHave(string targetId, int word) => Change((room, me) => room.ActOnHave(me, g => g.Guess(me, targetId, word, room.Now)));
    public Task TimeUpHave() => Change((room, me) => room.ActOnHave(me, g => g.TimeUp(room.Now)));
    public Task NextHave() => Change((room, me) => room.ActOnHave(me, g => { if (g.Stage == HaveStage.Result) g.Next(room.Now); }, hostOnly: true));

    public Task ShuffleTop() => Change((room, me) => room.ActOnTop(me, g => g.Shuffle(), hostOnly: true));
    public Task BeginTop() => Change((room, me) => room.ActOnTop(me, g => g.Begin(room.Now), hostOnly: true));
    // Pressing a moment after somebody else is not a mistake: their name comes up instead of an error.
    public Task PressTop() => Change((room, me) => room.ActOnTop(me, g => { if (g.Stage == TopStage.Race) g.Press(me, room.Now); }));
    public Task CheckTop(int? answer) => Change((room, me) => room.ActOnTop(me, g => g.Check(me, answer, room.Now)));
    public Task UndoTop() => Change((room, me) => room.ActOnTop(me, g => g.Undo(me, room.Now)));
    public Task TimeUpTop() => Change((room, me) => room.ActOnTop(me, g => g.TimeUp(room.Now)));
    public Task NextTop() => Change((room, me) => room.ActOnTop(me, g => { if (g.Stage == TopStage.Result) g.Next(room.Now); }, hostOnly: true));

    public Task NextCode() => Change((room, me) => room.ActOnCode(me, g => { if (g.Stage == CodeStage.Results) g.Next(me); }));

    public Task NextMeYou() => Change((room, me) => room.ActOnMeYou(me, g => { if (g.Stage == MeYouStage.Revealed) g.Next(); }));
    public Task ChoosePick(ImmutableArray<string> cardIds) =>
        Change((room, me) => room.ActOnPick(me, g => g.Choose(me, cardIds.IsDefault ? [] : cardIds)));
    public Task VotePick(string cardId) => Change((room, me) => room.ActOnPick(me, g => g.Vote(me, cardId)));
    public Task NextHigher() => Change((room, me) => room.ActOnHigher(me, g => { if (g.Stage == HigherStage.Revealed) g.Next(); }));

    public Task NextMirror() => Change((room, me) => room.ActOnMirror(me, g => { if (g.Stage == MirrorStage.Revealed) g.Next(); }));

    public Task BidAuction(int amount) => Change((room, me) => room.ActOnAuction(me, g => g.Bid(me, amount)));
    public Task RevealAuction() => Change((room, me) => room.ActOnAuction(me, g => g.Reveal(), hostOnly: true));
    public Task NextAuction() => Change((room, me) => room.ActOnAuction(me, g => { if (g.Stage == AuctionStage.Revealed) g.Next(); }));

    public Task GuessClosest(double value) => Change((room, me) => room.ActOnClosest(me, g => g.Guess(me, value)));
    public Task AnswerClosest(double value) => Change((room, me) => room.ActOnClosest(me, g => g.Answer(me, value)));
    public Task RevealClosest() => Change((room, me) => room.ActOnClosest(me, g => g.Reveal(), hostOnly: true));
    public Task NextClosest() => Change((room, me) => room.ActOnClosest(me, g => { if (g.Stage == ClosestStage.Revealed) g.Next(); }));

    public Task AddBot(BotLevel level) => Change((room, me) => room.AddBot(me, level));

    public async Task RemovePlayer(string playerId)
    {
        var (room, me) = Seat();
        var gone = Guard(() => room.Remove(me, playerId));
        await Task.WhenAll(gone.Select(c => Clients.Client(c).RemovedFromRoom(room.Code)));
        await Broadcast(room);
    }

    public async Task Leave()
    {
        var (room, me) = Seat();
        room.Leave(me);
        Context.Items.Remove(RoomKey);
        Context.Items.Remove(PlayerKey);
        if (room.TakeStart()) await StartRead(room, CancellationToken.None); // the one the others waited for has gone
        else await Broadcast(room);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (Context.Items.TryGetValue(RoomKey, out var value) && value is Room room)
        {
            room.Disconnect(Context.ConnectionId);
            if (room.TakeStart())
            {
                try { await StartRead(room, CancellationToken.None); }
                catch (HubException) { } // nobody to tell: the room is back to waiting
            }
            else await Broadcast(room);
        }
        await base.OnDisconnectedAsync(exception);
    }

    private async Task Change(Action<Room, string> change)
    {
        var (room, me) = Seat();
        Guard(() => change(room, me));
        await Broadcast(room);
    }

    private (Room Room, string PlayerId) Seat() =>
        Context.Items.TryGetValue(RoomKey, out var r) && r is Room room &&
        Context.Items.TryGetValue(PlayerKey, out var p) && p is string playerId
            ? (room, playerId)
            : throw new HubException("Join a room first.");

    /// <summary>
    /// This connection stops hearing from the room it was in before (a finished game nobody left with "Home"), so a
    /// change there can never replace the new room on this phone. The old seat stays, as after a dropped connection.
    /// </summary>
    private async Task LeavePreviousRoom(Room? next = null)
    {
        if (!Context.Items.TryGetValue(RoomKey, out var value) || value is not Room previous || ReferenceEquals(previous, next)) return;
        previous.Disconnect(Context.ConnectionId);
        Context.Items.Remove(RoomKey);
        Context.Items.Remove(PlayerKey);
        await Broadcast(previous);
    }

    private void Bind(Room room, string playerId)
    {
        Context.Items[RoomKey] = room;
        Context.Items[PlayerKey] = playerId;
    }

    private Task Broadcast(Room room) => broadcaster.SendAsync(room);

    // Room rules become HubExceptions, whose message reaches the player; anything else stays hidden.
    private static T Guard<T>(Func<T> action)
    {
        try { return action(); }
        catch (RoomException ex) { throw new HubException(ex.Message); }
    }

    private static void Guard(Action action) => Guard(() => { action(); return 0; });
}
