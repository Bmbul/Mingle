using System.Collections.Immutable;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.JSInterop;
using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.Client.Services;

/// <summary>
/// This device's connection to an online room. Seats are saved in the browser, so a reload or a
/// dropped connection puts the player straight back in their seat.
/// </summary>
public sealed class RoomClient : IAsyncDisposable
{
    private readonly NavigationManager nav;
    private readonly IJSRuntime js;

    public RoomClient(NavigationManager nav, IJSRuntime js, AccountService accounts)
    {
        (this.nav, this.js) = (nav, js);
        accounts.Changed += () => accountChanged = true;
    }

    /// <summary>The server knows a connection by who was signed in when it opened, so after signing in or out
    /// the next call opens a new one.</summary>
    private bool accountChanged;

    private sealed record Seat(string PlayerId, string Token)
    {
        public override string ToString() => $"{PlayerId}|{Token}";

        public static Seat? Parse(string? text) =>
            text?.Split('|') is [var id, var token] && id.Length > 0 && token.Length > 0 ? new Seat(id, token) : null;
    }

    private HubConnection? hub;
    private string? currentCode;
    /// <summary>The latest view of each room this connection heard from, by room code.</summary>
    private readonly Dictionary<string, RoomView> views = [];

    /// <summary>The room this phone is in. Only that room's updates ever show: a late update from a room played
    /// before (a finished game) can never replace it.</summary>
    public RoomView? View => currentCode is { } code ? views.GetValueOrDefault(code) : null;
    public bool Reconnecting { get; private set; }
    public string? Error { get; private set; }

    /// <summary>The room the host took this player out of, until they go somewhere else.</summary>
    public string? RemovedFrom { get; private set; }

    public event Action? Changed;

    /// <summary>Another player pressed or let go in the race: its turn, who, and all their presses so far.</summary>
    public event Action<int, string, ImmutableArray<int>>? Ran;

    public async Task<JoinResult> CreateRoom(string name, Lang lang, RoomSettings settings)
    {
        var result = await (await Hub()).InvokeAsync<JoinResult>(nameof(IGameHub.CreateRoom), name, lang, settings);
        await Remember(result);
        return result;
    }

    public async Task<JoinResult> JoinRoom(string code, string name, Lang lang)
    {
        var result = await (await Hub()).InvokeAsync<JoinResult>(nameof(IGameHub.JoinRoom), code, name, lang);
        await Remember(result);
        return result;
    }

    /// <summary>Takes back this device's saved seat in the room, if there is one.</summary>
    public async Task<bool> RejoinSaved(string code)
    {
        code = code.ToUpperInvariant();
        if (accountChanged) await Hub(); // forgets the old connection's room, so the seat is taken back below
        if (View?.Code == code) return true;

        var saved = await js.InvokeAsync<string?>("mingle.get", SeatKey(code));
        if (Seat.Parse(saved) is not { } seat)
        {
            // No seat saved on this phone: a signed-in player may have one from another phone.
            if (await (await Hub()).InvokeAsync<JoinResult?>(nameof(IGameHub.RejoinAccount), code) is not { } mine) return false;
            await Remember(mine);
            return true;
        }

        var ok = await (await Hub()).InvokeAsync<bool>(nameof(IGameHub.Rejoin), code, seat.PlayerId, seat.Token);
        if (ok)
        {
            foreach (var other in views.Keys.Where(c => c != code).ToList()) views.Remove(other);
            currentCode = code;
            Changed?.Invoke();
        }
        else await js.InvokeVoidAsync("mingle.remove", SeatKey(code));
        return ok;
    }

    public Task UpdateSettings(RoomSettings settings) => Send(nameof(IGameHub.UpdateSettings), settings);
    public Task BringDeck(string? deckId) => Send(nameof(IGameHub.BringDeck), deckId);
    public Task PickTopics(ImmutableArray<string> codes) => Send(nameof(IGameHub.PickTopics), codes);
    public Task SendEmoji(string emoji) => Send(nameof(IGameHub.SendEmoji), emoji);
    public Task SuggestGame(string? gameId) => Send(nameof(IGameHub.SuggestGame), gameId);
    public Task StartGame() => Send(nameof(IGameHub.StartGame));
    public Task RemovePlayer(string playerId) => Send(nameof(IGameHub.RemovePlayer), playerId);
    public Task AddBot(BotLevel level) => Send(nameof(IGameHub.AddBot), level);
    public Task SubmitAnswer(Answer answer) => Send(nameof(IGameHub.SubmitAnswer), answer);
    public Task Pass() => Send(nameof(IGameHub.Pass));
    public Task Next() => Send(nameof(IGameHub.Next));
    public Task React(bool? liked) => Send(nameof(IGameHub.React), liked);
    public Task EndGame() => Send(nameof(IGameHub.EndGame));
    public Task BackToLobby() => Send(nameof(IGameHub.BackToLobby));
    public Task WriteFacts(ImmutableArray<string> facts, int marked) => Send(nameof(IGameHub.WriteFacts), facts, marked);
    public Task ChooseTopic(int index, string topicId) => Send(nameof(IGameHub.ChooseTopic), index, topicId);
    public Task BeginFacts() => Send(nameof(IGameHub.BeginFacts));
    public Task VoteFact(string choice) => Send(nameof(IGameHub.VoteFact), choice);
    public Task RevealFact() => Send(nameof(IGameHub.RevealFact));
    public Task NextFact() => Send(nameof(IGameHub.NextFact));
    public Task WriteGuess(string text) => Send(nameof(IGameHub.WriteGuess), text);
    public Task RevealGuesses() => Send(nameof(IGameHub.RevealGuesses));
    public Task MarkGuess(string playerId, bool right) => Send(nameof(IGameHub.MarkGuess), playerId, right);
    public Task NextGuess() => Send(nameof(IGameHub.NextGuess));
    public Task AnswerOdd(string text) => Send(nameof(IGameHub.AnswerOdd), text);
    public Task StartOddVote() => Send(nameof(IGameHub.StartOddVote));
    public Task VoteOdd(string playerId) => Send(nameof(IGameHub.VoteOdd), playerId);
    public Task RevealOdd() => Send(nameof(IGameHub.RevealOdd));
    public Task NextOdd() => Send(nameof(IGameHub.NextOdd));
    public Task AnswerMatch(string text) => Send(nameof(IGameHub.AnswerMatch), text);
    public Task RevealMatch() => Send(nameof(IGameHub.RevealMatch));
    public Task JoinMatch(string key, string intoKey) => Send(nameof(IGameHub.JoinMatch), key, intoKey);
    public Task NextMatch() => Send(nameof(IGameHub.NextMatch));
    public Task AnswerNever(bool has) => Send(nameof(IGameHub.AnswerNever), has);
    public Task GuessNever(ImmutableArray<string> playerIds) => Send(nameof(IGameHub.GuessNever), playerIds);
    public Task MoveNeverOn() => Send(nameof(IGameHub.MoveNeverOn));
    public Task NextNever() => Send(nameof(IGameHub.NextNever));
    public Task PlaceMirror(int value) => Send(nameof(IGameHub.PlaceMirror), value);
    public Task RevealMirror() => Send(nameof(IGameHub.RevealMirror));
    public Task NextMirror() => Send(nameof(IGameHub.NextMirror));
    public Task RateHigher(ImmutableArray<int> scores) => Send(nameof(IGameHub.RateHigher), scores);
    public Task GuessHigher(HigherGuess guess) => Send(nameof(IGameHub.GuessHigher), guess);
    public Task GuessHigherDifference(int difference) => Send(nameof(IGameHub.GuessHigherDifference), difference);
    public Task OpenHigher() => Send(nameof(IGameHub.OpenHigher));
    public Task RevealHigher() => Send(nameof(IGameHub.RevealHigher));
    public Task NextHigher() => Send(nameof(IGameHub.NextHigher));
    public Task BeginHigher() => Send(nameof(IGameHub.BeginHigher));
    public Task SkipMirror() => Send(nameof(IGameHub.SkipMirror));
    public Task RevealAnswers() => Send(nameof(IGameHub.RevealAnswers));
    public Task PickMeYou(string playerId) => Send(nameof(IGameHub.PickMeYou), playerId);
    public Task NextMeYou() => Send(nameof(IGameHub.NextMeYou));
    public Task SetCode(string code) => Send(nameof(IGameHub.SetCode), code);
    public Task AnswerCode(ImmutableArray<int> aboutMe, ImmutableArray<int> guessOther) => Send(nameof(IGameHub.AnswerCode), aboutMe, guessOther);
    public Task MoveCode(CodeMove move) => Send(nameof(IGameHub.MoveCode), move);
    public Task NextCode() => Send(nameof(IGameHub.NextCode));
    public Task ShuffleMap(int teams) => Send(nameof(IGameHub.ShuffleMap), teams);
    public Task BeginMap() => Send(nameof(IGameHub.BeginMap));
    public Task ChooseMap(string district, bool siege) => Send(nameof(IGameHub.ChooseMap), district, siege);
    public Task AnswerMap(int option) => Send(nameof(IGameHub.AnswerMap), option);
    public Task TimeUpMap() => Send(nameof(IGameHub.TimeUpMap));
    public Task NextMap() => Send(nameof(IGameHub.NextMap));
    public Task ShuffleSabotage(int teams) => Send(nameof(IGameHub.ShuffleSabotage), teams);
    public Task BeginSabotage() => Send(nameof(IGameHub.BeginSabotage));
    public Task AnswerSabotage(int option) => Send(nameof(IGameHub.AnswerSabotage), option);
    public Task TimeUpSabotage() => Send(nameof(IGameHub.TimeUpSabotage));
    public Task NextSabotage() => Send(nameof(IGameHub.NextSabotage));
    public Task BuySabotage(Sabotage? kind, int? target) => Send(nameof(IGameHub.BuySabotage), kind, target);
    public Task CloseSabotageShop() => Send(nameof(IGameHub.CloseSabotageShop));
    public Task ReadStanding() => Send(nameof(IGameHub.ReadStanding));
    public Task ReadRules() => Send(nameof(IGameHub.ReadRules));
    public Task PickStanding(int turn, int tile) => Send(nameof(IGameHub.PickStanding), turn, tile);
    public Task TimeUpStanding() => Send(nameof(IGameHub.TimeUpStanding));
    public Task AskStanding(int offered, string targetId) => Send(nameof(IGameHub.AskStanding), offered, targetId);
    public Task AnsweredStanding(bool skip) => Send(nameof(IGameHub.AnsweredStanding), skip);
    public Task DropStandingQuestion() => Send(nameof(IGameHub.DropStandingQuestion));
    /// <summary>My presses in the race. One that does not get through comes with the next, so there is no error to show.</summary>
    public async Task RunLight(int turn, ImmutableArray<int> log)
    {
        try { await (await Hub()).InvokeAsync(nameof(IGameHub.RunLight), turn, log); }
        catch (Exception ex) when (ex is HubException or InvalidOperationException or OperationCanceledException) { }
    }
    public Task ChooseLight(LightTwist twist, ImmutableArray<string> targets) => Send(nameof(IGameHub.ChooseLight), twist, targets);
    public Task NextStanding() => Send(nameof(IGameHub.NextStanding));

    public Task SendConquest(ConquestOrders orders) => Send(nameof(IGameHub.SendConquest), orders);
    public Task TimeUpConquest() => Send(nameof(IGameHub.TimeUpConquest));
    public Task NextConquest() => Send(nameof(IGameHub.NextConquest));
    public Task ReadyTunnel() => Send(nameof(IGameHub.ReadyTunnel));
    public Task BeginTunnel() => Send(nameof(IGameHub.BeginTunnel));
    public Task PowerTunnel(TraitorPower kind, string targetId) => Send(nameof(IGameHub.PowerTunnel), kind, targetId);
    public Task RecruitTunnel(string targetId) => Send(nameof(IGameHub.RecruitTunnel), targetId);
    public Task GuessTunnel(string targetId) => Send(nameof(IGameHub.GuessTunnel), targetId);
    public Task CheckTunnel(string targetId) => Send(nameof(IGameHub.CheckTunnel), targetId);
    public Task ChooseTunnel(int door) => Send(nameof(IGameHub.ChooseTunnel), door);
    public Task TimeUpTunnel() => Send(nameof(IGameHub.TimeUpTunnel));
    public Task NextTunnel() => Send(nameof(IGameHub.NextTunnel));
    public Task VoteTunnel(string targetId) => Send(nameof(IGameHub.VoteTunnel), targetId);
    public Task CloseTunnelVote() => Send(nameof(IGameHub.CloseTunnelVote));
    public Task ReadySpy() => Send(nameof(IGameHub.ReadySpy));
    public Task BeginSpy() => Send(nameof(IGameHub.BeginSpy));
    public Task AskedSpy() => Send(nameof(IGameHub.AskedSpy));
    public Task VoteSpy(string targetId) => Send(nameof(IGameHub.VoteSpy), targetId);
    public Task ClaimSpy() => Send(nameof(IGameHub.ClaimSpy));
    public Task JudgeSpy(bool right) => Send(nameof(IGameHub.JudgeSpy), right);
    public Task TimeUpSpy() => Send(nameof(IGameHub.TimeUpSpy));
    public Task NextSpy() => Send(nameof(IGameHub.NextSpy));

    public Task ReadyMafia() => Send(nameof(IGameHub.ReadyMafia));
    public Task BeginMafia() => Send(nameof(IGameHub.BeginMafia));
    public Task OrderMafia(string targetId) => Send(nameof(IGameHub.OrderMafia), targetId);
    public Task NominateMafia(string targetId) => Send(nameof(IGameHub.NominateMafia), targetId);
    public Task SpokenMafia() => Send(nameof(IGameHub.SpokenMafia));
    public Task VoteMafia(string targetId) => Send(nameof(IGameHub.VoteMafia), targetId);
    public Task LiftMafia(bool leave) => Send(nameof(IGameHub.LiftMafia), leave);
    public Task SuspectMafia(string targetId) => Send(nameof(IGameHub.SuspectMafia), targetId);
    public Task ShootMafia(string targetId) => Send(nameof(IGameHub.ShootMafia), targetId);
    public Task LookMafia(string targetId) => Send(nameof(IGameHub.LookMafia), targetId);
    public Task TimeUpMafia() => Send(nameof(IGameHub.TimeUpMafia));
    public Task ShufflePieces(int teams) => Send(nameof(IGameHub.ShufflePieces), teams);
    public Task BeginPieces() => Send(nameof(IGameHub.BeginPieces));
    public Task AnswerPieces(int option) => Send(nameof(IGameHub.AnswerPieces), option);
    public Task TimeUpPieces() => Send(nameof(IGameHub.TimeUpPieces));
    public Task NextPieces() => Send(nameof(IGameHub.NextPieces));
    public Task ShuffleDefuse(int teams) => Send(nameof(IGameHub.ShuffleDefuse), teams);
    public Task BeginDefuse() => Send(nameof(IGameHub.BeginDefuse));
    public Task ReadyDefuse() => Send(nameof(IGameHub.ReadyDefuse));
    public Task PressDefuse(int puzzle, int value) => Send(nameof(IGameHub.PressDefuse), puzzle, value);
    public Task TimeUpDefuse() => Send(nameof(IGameHub.TimeUpDefuse));
    public Task ChooseHave(int word) => Send(nameof(IGameHub.ChooseHave), word);
    public Task AskHave(string targetId) => Send(nameof(IGameHub.AskHave), targetId);
    public Task AnswerHave(HaveAnswer answer) => Send(nameof(IGameHub.AnswerHave), answer);
    public Task GuessHave(string targetId, int word) => Send(nameof(IGameHub.GuessHave), targetId, word);
    public Task TimeUpHave() => Send(nameof(IGameHub.TimeUpHave));
    public Task NextHave() => Send(nameof(IGameHub.NextHave));
    public Task ShuffleTop() => Send(nameof(IGameHub.ShuffleTop));
    public Task BeginTop() => Send(nameof(IGameHub.BeginTop));
    public Task PressTop() => Send(nameof(IGameHub.PressTop));
    public Task CheckTop(int? answer) => Send(nameof(IGameHub.CheckTop), answer);
    public Task UndoTop() => Send(nameof(IGameHub.UndoTop));
    public Task TimeUpTop() => Send(nameof(IGameHub.TimeUpTop));
    public Task NextTop() => Send(nameof(IGameHub.NextTop));
    public Task ChoosePick(ImmutableArray<string> cardIds) => Send(nameof(IGameHub.ChoosePick), cardIds);
    public Task VotePick(string cardId) => Send(nameof(IGameHub.VotePick), cardId);
    public Task BidAuction(int amount) => Send(nameof(IGameHub.BidAuction), amount);
    public Task RevealAuction() => Send(nameof(IGameHub.RevealAuction));
    public Task NextAuction() => Send(nameof(IGameHub.NextAuction));
    public Task GuessClosest(double value) => Send(nameof(IGameHub.GuessClosest), value);
    public Task AnswerClosest(double value) => Send(nameof(IGameHub.AnswerClosest), value);
    public Task RevealClosest() => Send(nameof(IGameHub.RevealClosest));
    public Task NextClosest() => Send(nameof(IGameHub.NextClosest));

    public async Task Leave()
    {
        if (currentCode is { } code)
        {
            await Send(nameof(IGameHub.Leave));
            await js.InvokeVoidAsync("mingle.remove", SeatKey(code));
        }
        currentCode = null;
        views.Clear();
        Changed?.Invoke();
    }

    public void ClearError()
    {
        Error = null;
        Changed?.Invoke();
    }

    private async Task Send(string method, params object?[] args)
    {
        try
        {
            Error = null;
            await (await Hub()).InvokeCoreAsync(method, args);
        }
        catch (HubException ex)
        {
            // The server sends "An unexpected error occurred invoking 'X' on the server. HubException: <reason>".
            var reason = ex.Message;
            var marker = reason.IndexOf("HubException: ", StringComparison.Ordinal);
            Error = marker >= 0 ? reason[(marker + "HubException: ".Length)..] : reason;
            Changed?.Invoke();
        }
    }

    private async Task<HubConnection> Hub()
    {
        if (accountChanged)
        {
            accountChanged = false;
            if (hub is { } old)
            {
                hub = null;
                views.Clear();
                await old.DisposeAsync();
            }
        }
        if (hub is not null)
        {
            if (hub.State == HubConnectionState.Disconnected) await hub.StartAsync();
            return hub;
        }

        hub = new HubConnectionBuilder()
            .WithUrl(nav.ToAbsoluteUri(HubRoutes.Game.TrimStart('/')))
            .WithAutomaticReconnect()
            .AddJsonProtocol(o => ContractsJsonContext.Register(o.PayloadSerializerOptions))
            .Build();

        hub.On<RoomView>(nameof(IGameClient.RoomUpdated), view =>
        {
            views[view.Code] = view;
            if (view.Code == currentCode) Changed?.Invoke();
        });
        hub.On<int, string, ImmutableArray<int>>(nameof(IGameClient.Ran), (turn, playerId, log) => Ran?.Invoke(turn, playerId, log));
        hub.On<string>(nameof(IGameClient.RemovedFromRoom), async code =>
        {
            views.Remove(code);
            if (code == currentCode) currentCode = null;
            RemovedFrom = code;
            await js.InvokeVoidAsync("mingle.remove", SeatKey(code));
            Changed?.Invoke();
        });
        hub.Reconnecting += _ =>
        {
            Reconnecting = true;
            Changed?.Invoke();
            return Task.CompletedTask;
        };
        hub.Reconnected += async _ =>
        {
            Reconnecting = false;
            // A new connection has no seat yet; claim it again with the saved token.
            if (currentCode is { } code)
            {
                views.Remove(code);
                await RejoinSaved(code);
            }
            Changed?.Invoke();
        };

        await hub.StartAsync();
        return hub;
    }

    private async Task Remember(JoinResult result)
    {
        // The rooms played before are done with: forget their views.
        foreach (var code in views.Keys.Where(c => c != result.RoomCode).ToList()) views.Remove(code);
        currentCode = result.RoomCode;
        RemovedFrom = null;
        Changed?.Invoke();
        await js.InvokeVoidAsync("mingle.set", SeatKey(result.RoomCode), new Seat(result.PlayerId, result.Token).ToString());
    }

    private static string SeatKey(string code) => $"mingle.seat.{code}";

    public async ValueTask DisposeAsync()
    {
        if (hub is not null) await hub.DisposeAsync();
    }
}
