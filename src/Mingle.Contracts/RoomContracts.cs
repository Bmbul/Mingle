using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Mingle.Engine;

namespace Mingle.Contracts;

public static class HubRoutes
{
    public const string Game = "/hubs/game";
}

/// <summary>What a player gets back after creating or joining a room. Keep the token to rejoin later.</summary>
public sealed record JoinResult(string RoomCode, string PlayerId, string Token);

/// <summary>Writing: the "Our topics" cards are being written; it comes between the lobby and play.</summary>
/// <summary>Rules: the host has started and everyone reads the rules; the game begins once all have.</summary>
public enum RoomStage { Lobby, Playing, Ended, Writing, Rules }

/// <param name="DeckId">The deck this player brings to an "Everyone's decks" game, if chosen yet.</param>
/// <param name="PickedTopics">Whether this player has picked topics; never which ones.</param>
/// <param name="Emoji">The last emoji this player sent in the lobby; <paramref name="EmojiCount"/> goes up with each one,
/// so a phone shows it for a moment each time it changes.</param>
/// <param name="Suggestion">The game (games-screen id) this player suggests playing next.</param>
/// <param name="Level">The level of the player's account; null when it is not known.</param>
/// <param name="Bot">How well it plays; null for a person.</param>
/// <param name="AccountId">To ask them to be friends; null for a guest or a bot.</param>
/// <summary>The emojis players can send in the lobby; nothing else is accepted.</summary>
public static class LobbyEmojis
{
    public static readonly ImmutableArray<string> All = ["😂", "🔥", "👍", "🥳", "😴", "❤️"];
}

public sealed record RoomPlayer(string Id, string Name, Lang Lang, bool IsHost, bool Connected, string? DeckId = null, bool PickedTopics = false,
    string? Emoji = null, int EmojiCount = 0, string? Suggestion = null, int? Level = null, string? AccountId = null, Look? Look = null, BotLevel? Bot = null);

/// <summary>Where a room's cards come from.</summary>
public enum DeckSource
{
    /// <summary>The host picks the decks when creating the room.</summary>
    Chosen,
    /// <summary>Every player brings one deck; a few random cards from each are shuffled together.</summary>
    Everyone,
    /// <summary>Every player picks topics; AI writes the cards (library cards if it cannot).</summary>
    Topics,
}

public sealed record TopicOption(string Code, string Name);

/// <summary>Your own topic offer and picks in an "Our topics" lobby. Other players' picks are never sent.</summary>
public sealed record TopicChoice(ImmutableArray<TopicOption> Offer, ImmutableArray<string> Picked, int MaxPicks);

/// <summary>The game settings chosen in the lobby, plus which decks to play.</summary>
/// <param name="Depths">"Our topics" only: the depths to write (1 light, 2 personal, 3 deep); none or all three mixes them.</param>
/// <param name="Facts">Set when the room plays a fact game ("One truth", "Whose fact?") instead of questions; its prompts
/// come from the chosen decks.</param>
/// <param name="Guess">Set when the room plays "Guess the answer", with cards from the chosen decks.</param>
/// <param name="Couple">The room was started from the couple games, so changing the game offers those again.</param>
public sealed record RoomSettings(GameSettings Game, ImmutableArray<string> DeckIds, DeckSource Source = DeckSource.Chosen,
    ImmutableArray<int> Depths = default, FactSettings? Facts = null, GuessSettings? Guess = null, OddSettings? Odd = null,
    MatchSettings? Match = null, NeverSettings? Never = null, MirrorSettings? Mirror = null, AuctionSettings? Auction = null,
    ClosestSettings? Closest = null, HigherSettings? Higher = null,
    MeYouSettings? MeYou = null, PickSettings? Pick = null, CodeSettings? CodeGame = null, MapSettings? Map = null, SabotageSettings? Sabotage = null, TunnelSettings? Tunnels = null, bool Couple = false, PieceSettings? Pieces = null, SpySettings? Spy = null, MafiaSettings? Mafia = null, DefuseSettings? Defuse = null, HaveSettings? Have = null, TopSettings? Top = null, ConquestSettings? Conquest = null, FloorSettings? Floor = null, BridgeSettings? Bridge = null, LightSettings? Light = null, DoorsSettings? Doors = null, FiveSettings? Five = null)
{
    // Missing from older clients: an empty list, since a default ImmutableArray cannot be serialized.
    public ImmutableArray<int> Depths { get; init; } = Depths.IsDefault ? [] : Depths;

    /// <summary>The id of the game these settings start, as the setup page takes it ("closest"). A method, so it is not sent.</summary>
    public string GameId() =>
        Facts is { } f ? f.Kind switch { FactGameKind.WhoseFact => "whosefact", FactGameKind.TrueOrFalse => "trueorfalse", _ => "onetruth" }
        : Guess is not null ? "guess"
        : Odd is not null ? "odd"
        : Never is not null ? "never"
        : Closest is not null ? "closest"
        : Mirror is not null ? "mirror"
        : Higher is not null ? "higher"
        : MeYou is not null ? "meyou"
        : Pick is not null ? "pick"
        : CodeGame is not null ? "code"
        : Map is not null ? "map"
        : Sabotage is not null ? "sabotage"
        : Tunnels is not null ? "tunnels"
        : Pieces is not null ? "pieces"
        : Spy is not null ? "spy"
        : Mafia is not null ? "mafia"
        : Defuse is not null ? "defuse"
        : Have is not null ? "have"
        : Top is not null ? "top"
        : Conquest is not null ? "conquest"
        : Floor is not null ? "floor"
        : Bridge is not null ? "bridge"
        : Light is not null ? "light"
        : Doors is not null ? "doors"
        : Five is not null ? "five"
        : Auction is not null ? "auction"
        : Match is not null ? "match"
        : "questions";
}

public sealed record LikedCard(string KindId, int Depth, string Text);

/// <param name="Cards">In an "Our topics" game, every written card as a deck file (named after the topics,
/// in the viewer's language), so each player can save them as their own deck.</param>
/// <param name="LikedIds">Ids of the cards anyone liked, to save only those.</param>
public sealed record GameSummary(int Played, int Passed, ImmutableArray<LikedCard> Liked,
    string? Cards = null, ImmutableArray<string> LikedIds = default)
{
    public ImmutableArray<string> LikedIds { get; init; } = LikedIds.IsDefault ? [] : LikedIds;
}

/// <summary>
/// Everything one player's screen needs. Built per player on the server, so it never contains
/// other players' answers before the reveal.
/// </summary>
public sealed record RoomView(
    string Code,
    RoomStage Stage,
    string YouId,
    ImmutableArray<RoomPlayer> Players,
    RoomSettings Settings,
    GameView? Game,
    GameSummary? Summary,
    TopicChoice? Topics = null,
    bool LibraryCards = false,
    FactView? Facts = null,
    GuessView? Guess = null,
    OddView? Odd = null,
    MatchView? Match = null,
    NeverView? Never = null,
    MirrorView? Mirror = null,
    AuctionView? Auction = null,
    ClosestView? Closest = null,
    HigherView? Higher = null,
    MeYouView? MeYou = null,
    PickView? Pick = null,
    CodeView? CodeGame = null,
    MapView? Map = null,
    SabotageView? Sabotage = null,
    TunnelView? Tunnels = null,
    PieceView? Pieces = null,
    SpyView? Spy = null,
    MafiaView? Mafia = null,
    XpGain? Xp = null,
    DefuseView? Defuse = null,
    HaveView? Have = null,
    TopView? Top = null,
    ConquestView? Conquest = null,
    FloorView? Floor = null,
    BridgeView? Bridge = null,
    LightView? Light = null,
    DoorsView? Doors = null,
    FiveView? Five = null,
    ImmutableArray<string> ReadIds = default)
{
    /// <summary>The game of the last one standing, whichever it is.</summary>
    [JsonIgnore] public StandingView? Standing => (StandingView?)Floor ?? (StandingView?)Bridge ?? (StandingView?)Light ?? (StandingView?)Doors ?? Five;
    [JsonIgnore] public RoomPlayer? You => Players.FirstOrDefault(p => p.Id == YouId);
    [JsonIgnore] public bool YouAreHost => You?.IsHost == true;
}

/// <summary>Calls a player can make. The server knows who is calling, so no call takes a player id.</summary>
public interface IGameHub
{
    Task<JoinResult> CreateRoom(string name, Lang lang, RoomSettings settings);
    Task<JoinResult> JoinRoom(string code, string name, Lang lang);
    Task<bool> Rejoin(string code, string playerId, string token);
    /// <summary>Signed in: your own seat in the room, on this phone; null when your account has no seat there.</summary>
    Task<JoinResult?> RejoinAccount(string code);
    Task UpdateSettings(RoomSettings settings);
    /// <summary>Picks the deck you bring to an "Everyone's decks" game; null takes it back.</summary>
    Task BringDeck(string? deckId);
    /// <summary>Sets your topic picks (up to three, from your offer) in an "Our topics" lobby.</summary>
    Task PickTopics(ImmutableArray<string> codes);
    /// <summary>Lobby only: one of <see cref="LobbyEmojis"/>, shown next to the player for a moment.</summary>
    Task SendEmoji(string emoji);
    /// <summary>Lobby only: suggest the next game (a games-screen id), or null to take it back.</summary>
    Task SuggestGame(string? gameId);
    /// <summary>The host takes a player out of the lobby (before the game starts).</summary>
    Task RemovePlayer(string playerId);
    /// <summary>The host adds a bot to the lobby, only in <see cref="BotRules.Games"/>.</summary>
    Task AddBot(BotLevel level);
    Task StartGame();
    Task SubmitAnswer(Answer answer);
    Task Pass();
    Task Next();
    /// <summary>Host: show the answers given so far without waiting for the rest.</summary>
    Task RevealAnswers();
    Task React(bool? liked);
    Task EndGame();
    /// <summary>Host only, after a game: everyone goes back to the lobby to play again as the same group.</summary>
    Task BackToLobby();
    Task Leave();

    // Fact games.
    /// <summary>Your facts; in "One truth" three, with <paramref name="marked"/> the true one (or the lie).</summary>
    Task WriteFacts(ImmutableArray<string> facts, int marked);
    /// <summary>"One truth": another prompt, before you have written.</summary>
    /// <summary>Fact games: the topic for one of my facts (in Whose fact, the host's pick for everyone).</summary>
    Task ChooseTopic(int index, string topicId);
    /// <summary>Host: start with whoever has written, without waiting for the rest.</summary>
    Task BeginFacts();
    /// <summary>A position (One truth) or a player id (Whose fact).</summary>
    Task VoteFact(string choice);
    /// <summary>Host: show the answer before everyone has voted.</summary>
    Task RevealFact();
    Task NextFact();

    // "Guess the answer".
    /// <summary>Your answer (your turn) or your guess.</summary>
    Task WriteGuess(string text);
    /// <summary>Host: show the answers before everyone has written.</summary>
    Task RevealGuesses();
    /// <summary>The turn player (or the host): marks a guess right or not.</summary>
    Task MarkGuess(string playerId, bool right);
    /// <summary>The turn player (or the host): on to the next card.</summary>
    Task NextGuess();

    // "Who got a different question?".
    Task AnswerOdd(string text);
    /// <summary>Host: on to the vote without waiting for a missing answer.</summary>
    Task StartOddVote();
    Task VoteOdd(string playerId);
    /// <summary>Host: show the answer before everyone has voted.</summary>
    Task RevealOdd();
    Task NextOdd();

    // "Same wavelength".
    Task AnswerMatch(string text);
    /// <summary>Host: show the answers before everyone has written.</summary>
    Task RevealMatch();
    /// <summary>Host: count one answer as the same as another.</summary>
    Task JoinMatch(string key, string intoKey);
    Task NextMatch();

    // «Ես երբեք…» / Never have I ever.
    Task AnswerNever(bool has);
    /// <summary>The other players you think have done it.</summary>
    Task GuessNever(ImmutableArray<string> playerIds);
    /// <summary>Host: on to the guessing without a missing answer, or show the names without a missing guess.</summary>
    Task MoveNeverOn();
    Task NextNever();

    // "How you see me".
    /// <summary>Where you put the player on the scale (or yourself, on your turn), 1 to 10.</summary>
    Task PlaceMirror(int value);
    /// <summary>Host: show the placements before everyone has placed.</summary>
    Task RevealMirror();
    /// <summary>Host: skip the player on the scale when they have not placed themselves (left, or away).</summary>
    Task SkipMirror();
    Task NextMirror();

    // "Higher or lower".
    /// <summary>Your own score on every trait, in the game's order.</summary>
    Task RateHigher(ImmutableArray<int> scores);
    /// <summary>Host: start with the players who have rated, without waiting for the rest.</summary>
    Task BeginHigher();
    Task GuessHigher(HigherGuess guess);
    /// <summary>The difference game: second − first, from −9 to +9.</summary>
    Task GuessHigherDifference(int difference);
    /// <summary>Open the first card for yourself, for half the points this round.</summary>
    Task OpenHigher();
    Task RevealHigher();
    Task NextHigher();

    // «Ես, թե՞ դու» (Me or you?).
    /// <summary>The player you point at: yourself or your partner.</summary>
    Task PickMeYou(string playerId);
    Task NextMeYou();

    // «Կոդը» (The code).
    /// <summary>Your secret six-digit code.</summary>
    Task SetCode(string code);
    /// <summary>Your answer to the question about you, and your guess at theirs: one choice, or all four in order.</summary>
    Task AnswerCode(ImmutableArray<int> aboutMe, ImmutableArray<int> guessOther);
    Task MoveCode(CodeMove move);
    Task NextCode();

    // «Քարտեզի վիկտորինա» (Map quiz).
    /// <summary>Host, before the start: split everyone into this many teams again.</summary>
    Task ShuffleMap(int teams);
    /// <summary>Host: the teams are good, start.</summary>
    Task BeginMap();
    /// <summary>The team whose turn it is goes for a district; <paramref name="siege"/> besieges it instead of attacking.</summary>
    Task ChooseMap(string district, bool siege);
    /// <summary>Your pick (0–3) for your team's question.</summary>
    Task AnswerMap(int option);
    /// <summary>The answer time ran out on this phone; the server checks its own clock.</summary>
    Task TimeUpMap();
    /// <summary>Host: everyone has seen the result, go on.</summary>
    Task NextMap();

    // «Սաբոտաժ» (Sabotage quiz).
    /// <summary>Host, before the start: split everyone into this many teams again.</summary>
    Task ShuffleSabotage(int teams);
    /// <summary>Host: the teams are good, start.</summary>
    Task BeginSabotage();
    /// <summary>Your pick (0–3) for your team's question.</summary>
    Task AnswerSabotage(int option);
    /// <summary>The answer time ran out on this phone; the server checks its own clock.</summary>
    Task TimeUpSabotage();
    /// <summary>Host: everyone has seen the result, open the shop (or end after the last round).</summary>
    Task NextSabotage();
    /// <summary>Your team's sabotage for the next round and its target (none for a shield); null kind passes.</summary>
    Task BuySabotage(Sabotage? kind, int? target);
    /// <summary>Host: start the next round without waiting for every team to choose.</summary>
    Task CloseSabotageShop();

    // «Թունելներ» (The tunnels).
    /// <summary>I've seen my role.</summary>
    Task ReadyTunnel();
    /// <summary>Host: open the first room without waiting for everyone.</summary>
    Task BeginTunnel();
    /// <summary>Traitor: cut a player off from clues, or poison their clue, for the next room.</summary>
    Task PowerTunnel(TraitorPower kind, string targetId);
    /// <summary>Traitor, at the lantern's last light: turn an explorer.</summary>
    Task RecruitTunnel(string targetId);
    /// <summary>Traitor, in a mirror room: guess whom the leader will check.</summary>
    Task GuessTunnel(string targetId);
    /// <summary>Leader of a mirror room: check one player's clue.</summary>
    Task CheckTunnel(string targetId);
    /// <summary>Leader: open a door (0 left, 1 middle, 2 right).</summary>
    Task ChooseTunnel(int door);
    /// <summary>A collapse room's time ran out on this phone; the server checks its own clock.</summary>
    Task TimeUpTunnel();
    /// <summary>Host: everyone has seen the doors, go on.</summary>
    Task NextTunnel();
    /// <summary>At the exit: who was a traitor?</summary>
    Task VoteTunnel(string targetId);
    /// <summary>Host: end the vote without waiting for everyone.</summary>
    Task CloseTunnelVote();

    // Games of the last one standing: «Փլվող հատակ» (Falling Floor), «Ապակե կամուրջ» (Glass Bridge) and «Երեք դուռ» (Three Doors); and the race
    // «Կարմիր լույս, կանաչ լույս» (Red Light, Green Light).
    /// <summary>Host: everyone has read the rules, start.</summary>
    Task ReadStanding();
    /// <summary>I have read the rules; the last one to do so starts the game.</summary>
    Task ReadRules();
    /// <summary>The tile I step on, or break once I am out, in the turn my screen shows.</summary>
    Task PickStanding(int turn, int tile);
    /// <summary>The turn's time ran out on this phone; the server checks its own clock.</summary>
    Task TimeUpStanding();
    /// <summary>I am the last one standing: which of the offered questions I ask, and whom.</summary>
    Task AskStanding(int offered, string targetId);
    /// <summary>The question was answered out loud, or I was asked and skip it.</summary>
    Task AnsweredStanding(bool skip);
    /// <summary>Host: on without the question.</summary>
    Task DropStandingQuestion();
    /// <summary>Host: everyone has seen the points, go on.</summary>
    Task NextStanding();
    /// <summary>When I pressed and let go in the race my screen shows, all of it so far; the others hear it in <see cref="IGameClient.Ran"/>.</summary>
    Task RunLight(int turn, ImmutableArray<int> log);
    /// <summary>I won the race: what I decide about the next one, and on whom.</summary>
    Task ChooseLight(LightTwist twist, ImmutableArray<string> targets);

    // «Նվաճում» (Conquest).
    /// <summary>My new armies, a new general and my moves for this round, all at once.</summary>
    Task SendConquest(ConquestOrders orders);
    /// <summary>The time for orders ran out on this phone; the server checks its own clock.</summary>
    Task TimeUpConquest();
    /// <summary>Host: everyone has seen the battles, go on.</summary>
    Task NextConquest();

    // «Կտորներ» (Pieces).
    /// <summary>Host, before the start: split everyone again into this many teams.</summary>
    Task ShufflePieces(int teams);
    /// <summary>Host: the teams are set, start.</summary>
    Task BeginPieces();
    /// <summary>My team's one answer (0–3): the captain's, or anyone's in the last seconds.</summary>
    Task AnswerPieces(int option);
    /// <summary>My clock says time is up; the server checks its own.</summary>
    Task TimeUpPieces();
    /// <summary>Host: after the result, on to the next round.</summary>
    Task NextPieces();

    // «Կտրիր լարը» (Defuse).
    /// <summary>Host, in a group before the start: everyone on one bomb (1), or split again into two teams (2).</summary>
    Task ShuffleDefuse(int teams);
    /// <summary>Host: the teams are set, go on.</summary>
    Task BeginDefuse();
    /// <summary>I know whether I have the bomb or the instructions.</summary>
    Task ReadyDefuse();
    /// <summary>One press on a puzzle; <see cref="DefuseKind"/> says what the value is.</summary>
    Task PressDefuse(int puzzle, int value);
    /// <summary>My clock says time is up; the server checks its own.</summary>
    Task TimeUpDefuse();

    // «Ի՞նչ ունեմ» (What do I have?).
    /// <summary>My secret thing: a place on the board, one of my offer.</summary>
    Task ChooseHave(int word);
    /// <summary>My turn: whom I am asking, out loud.</summary>
    Task AskHave(string targetId);
    /// <summary>I was asked.</summary>
    Task AnswerHave(HaveAnswer answer);
    /// <summary>My turn: what I think they have.</summary>
    Task GuessHave(string targetId, int word);
    /// <summary>My clock says time is up; the server checks its own.</summary>
    Task TimeUpHave();
    /// <summary>Host: the next board, or the end.</summary>
    Task NextHave();

    // «Ասա մի բան…» (Name something).
    /// <summary>Host, before the start: other random teams.</summary>
    Task ShuffleTop();
    /// <summary>Host: the teams are set, go on.</summary>
    Task BeginTop();
    /// <summary>I know an answer; only the first press counts.</summary>
    Task PressTop();
    /// <summary>I check: the place of the answer that was said, or null when it is not on the board.</summary>
    Task CheckTop(int? answer);
    /// <summary>I check: my last tap was wrong.</summary>
    Task UndoTop();
    /// <summary>My clock says time is up; the server checks its own.</summary>
    Task TimeUpTop();
    /// <summary>Host, after a question: the next one, or the end.</summary>
    Task NextTop();

    // «Լրտես» (Spy).
    /// <summary>I have read my card.</summary>
    Task ReadySpy();
    /// <summary>Host: start without waiting for everyone.</summary>
    Task BeginSpy();
    /// <summary>I have asked my question; the next one asks.</summary>
    Task AskedSpy();
    /// <summary>Who I think a spy is.</summary>
    Task VoteSpy(string targetId);
    /// <summary>A spy: I know the word and say it out loud now.</summary>
    Task ClaimSpy();
    /// <summary>Not a spy: whether they said the right word.</summary>
    Task JudgeSpy(bool right);
    /// <summary>My clock says time is up; the server checks its own.</summary>
    Task TimeUpSpy();
    /// <summary>Host: after the result, on to the next round.</summary>
    Task NextSpy();

    // «Մաֆիա» (Mafia).
    /// <summary>I have read my card.</summary>
    Task ReadyMafia();
    /// <summary>Host: start without waiting for everyone.</summary>
    Task BeginMafia();
    /// <summary>The don, on the first night: put a player in the order of the shots, or take them out.</summary>
    Task OrderMafia(string targetId);
    /// <summary>The one speaking puts a player up for the vote.</summary>
    Task NominateMafia(string targetId);
    /// <summary>The one speaking is done; the host can also move on from somebody who is not there.</summary>
    Task SpokenMafia();
    Task VoteMafia(string targetId);
    /// <summary>After the same tie twice: do all the tied ones leave?</summary>
    Task LiftMafia(bool leave);
    /// <summary>The first one shot names a suspect, or takes the name back.</summary>
    Task SuspectMafia(string targetId);
    /// <summary>My first pick of the night; the mafia's is a shot.</summary>
    Task ShootMafia(string targetId);
    /// <summary>My second pick of the night; the don's and the sheriff's is a check.</summary>
    Task LookMafia(string targetId);
    /// <summary>My clock says time is up; the server checks its own.</summary>
    Task TimeUpMafia();

    // «Մեր ընտրությունը» (Our pick).
    /// <summary>The cards you keep from the deal.</summary>
    Task ChoosePick(ImmutableArray<string> cardIds);
    /// <summary>Your card in the bracket match being played.</summary>
    Task VotePick(string cardId);

    // "Life auction".
    /// <summary>Your secret bid on this lot; 0 passes.</summary>
    Task BidAuction(int amount);
    /// <summary>Host: the hammer falls before everyone has bid (the rest pass).</summary>
    Task RevealAuction();
    Task NextAuction();

    // "Closest wins".
    /// <summary>Your guess for this card.</summary>
    Task GuessClosest(double value);
    /// <summary>The real number, from the player a live card is about.</summary>
    Task AnswerClosest(double value);
    /// <summary>Host: show the answer before everyone has guessed.</summary>
    Task RevealClosest();
    Task NextClosest();
}

/// <summary>Messages the server sends to a player.</summary>
public interface IGameClient
{
    Task RoomUpdated(RoomView view);

    /// <summary>A player pressed or let go in the race: only that, since it happens all the time.</summary>
    Task Ran(int turn, string playerId, ImmutableArray<int> log);

    /// <summary>The host took this player out of the lobby of room <paramref name="code"/>.</summary>
    Task RemovedFromRoom(string code);
}
