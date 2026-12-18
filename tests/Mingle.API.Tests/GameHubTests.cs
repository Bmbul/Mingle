using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.Engine;

namespace Mingle.API.Tests;

/// <summary>Two real SignalR clients play through the hub, end to end, without a database.</summary>
public class GameHubTests(GameHubTests.App app) : IClassFixture<GameHubTests.App>
{
    public sealed class App : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("Database:MigrateOnStartup", "false");
            builder.UseSetting("Ai:ApiKey", ""); // never call the real AI from tests: topics games use library cards
            builder.UseSetting("Admin:Password", ""); // not the developer's own one from user secrets
            builder.ConfigureServices(services =>
            {
                services.Replace(ServiceDescriptor.Singleton<IDeckSource, TestDecks>());
                services.Replace(ServiceDescriptor.Singleton<ITopicSource, TestTopics>());
                services.Replace(ServiceDescriptor.Singleton<IStorySource, TestStories>());
                services.Replace(ServiceDescriptor.Singleton<IXpStore, TestXp>());
                services.Replace(ServiceDescriptor.Singleton<Mingle.API.IBadgePayer, NoBadges>()); // badges count games in the database
                // Signing keys live in the database in the real app; here there is none, so they stay in memory.
                services.AddSingleton<Microsoft.Extensions.Options.IConfigureOptions<Microsoft.AspNetCore.DataProtection.KeyManagement.KeyManagementOptions>>(
                    new Microsoft.Extensions.Options.ConfigureOptions<Microsoft.AspNetCore.DataProtection.KeyManagement.KeyManagementOptions>(
                        o => o.XmlRepository = new MemoryKeys()));
                // A test request is signed in by a header instead of an account cookie (no database here).
                services.AddAuthentication().AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, TestSignIn>(TestSignIn.SchemeName, null);
                services.PostConfigure<Microsoft.AspNetCore.Authentication.AuthenticationOptions>(o =>
                    o.DefaultScheme = o.DefaultAuthenticateScheme = o.DefaultChallengeScheme = TestSignIn.SchemeName);
            });
        }
    }

    /// <summary>Finished games in memory.</summary>
    private sealed class TestXp : IXpStore
    {
        public ConcurrentBag<Mingle.DAL.Entities.GameFinish> Finishes { get; } = [];
        public Task<Dictionary<Guid, XpRow>> GetAsync(IReadOnlyCollection<Guid> accounts, DateTimeOffset since, CancellationToken ct = default) =>
            Task.FromResult(Finishes.Where(f => accounts.Contains(f.AccountId)).GroupBy(f => f.AccountId)
                .ToDictionary(g => g.Key, g => new XpRow(g.Sum(f => f.Xp), g.Count(f => f.At >= since && !f.Bots), g.Count(f => f.At >= since && !f.Online))));
        public Task<List<GameCount>> CountsAsync(DateTimeOffset since, CancellationToken ct = default) => Task.FromResult(new List<GameCount>());
        public Task AddAsync(IEnumerable<Mingle.DAL.Entities.GameFinish> finishes, CancellationToken ct = default)
        {
            foreach (var f in finishes) Finishes.Add(f);
            return Task.CompletedTask;
        }
    }

    private sealed class NoBadges : Mingle.API.IBadgePayer
    {
        public Task<List<BadgeUp>?> PayBadgesAsync(Guid account, int[] amounts, CancellationToken ct = default) => Task.FromResult<List<BadgeUp>?>(null);
    }

    /// <summary>Signing keys kept in memory, for the test app that has no database.</summary>
    private sealed class MemoryKeys : Microsoft.AspNetCore.DataProtection.Repositories.IXmlRepository
    {
        private readonly List<System.Xml.Linq.XElement> keys = [];
        public IReadOnlyCollection<System.Xml.Linq.XElement> GetAllElements() { lock (keys) return [.. keys]; }
        public void StoreElement(System.Xml.Linq.XElement element, string friendlyName) { lock (keys) keys.Add(element); }
    }

    /// <summary>A connected player that records every view the server sends.</summary>
    private sealed class Player : IAsyncDisposable
    {
        private readonly ConcurrentQueue<RoomView> views = new();
        public HubConnection Hub { get; }
        public Guid Account { get; } = Guid.NewGuid();

        /// <param name="guest">Not signed in; online rooms turn guests away.</param>
        public Player(App app, bool guest = false)
        {
            Hub = new HubConnectionBuilder()
                .WithUrl(new Uri(app.Server.BaseAddress, HubRoutes.Game), o =>
                {
                    o.HttpMessageHandlerFactory = _ => app.Server.CreateHandler();
                    if (!guest) o.Headers[TestSignIn.Header] = Account.ToString();
                    o.Transports = HttpTransportType.LongPolling;
                })
                .AddJsonProtocol(o => ContractsJsonContext.Register(o.PayloadSerializerOptions))
                .Build();
            Hub.On<RoomView>(nameof(IGameClient.RoomUpdated), views.Enqueue);
        }

        public RoomView? Latest => views.LastOrDefault();

        /// <summary>Waits until a view arrives that satisfies the condition.</summary>
        public async Task<RoomView> WaitFor(Func<RoomView, bool> condition)
        {
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (DateTime.UtcNow < deadline)
            {
                if (views.LastOrDefault() is { } view && condition(view)) return view;
                await Task.Delay(25);
            }
            throw new TimeoutException($"No matching view. Last: {views.LastOrDefault()}");
        }

        public ValueTask DisposeAsync() => Hub.DisposeAsync();
    }

    [Fact]
    public async Task A_finished_game_gives_xp_and_a_stopped_one_does_not()
    {
        await using var ani = new Player(app);
        await using var arman = new Player(app);
        await ani.Hub.StartAsync();
        await arman.Hub.StartAsync();
        var seat = await ani.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.CreateRoom), "Ani", Lang.En, Settings with { Game = Settings.Game with { CardCount = 1 } });
        await arman.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.JoinRoom), seat.RoomCode, "Arman", Lang.En);
        Assert.Equal(1, (await ani.WaitFor(v => v.Players.Length == 2)).Players[1].Level);

        await Start(ani, arman);
        await ani.WaitFor(v => v.Stage == RoomStage.Playing);
        await ani.Hub.InvokeAsync(nameof(IGameHub.EndGame));
        await Task.Delay(200);
        Assert.Null((await ani.WaitFor(v => v.Stage == RoomStage.Ended)).Xp);

        await ani.Hub.InvokeAsync(nameof(IGameHub.BackToLobby));
        await Start(ani, arman);
        await ani.WaitFor(v => v.Stage == RoomStage.Playing);
        await ani.Hub.InvokeAsync(nameof(IGameHub.Pass)); // the only card: the game is over
        var gain = (await arman.WaitFor(v => v.Xp is not null)).Xp!;
        Assert.True(gain.FirstToday > 0 && gain.Won == 0 && gain.Xp == gain.Total && gain.Xp > gain.FirstToday);

        await ani.Hub.InvokeAsync(nameof(IGameHub.BackToLobby));
        Assert.Null((await ani.WaitFor(v => v.Stage == RoomStage.Lobby)).Xp);
        await Start(ani, arman);
        await ani.Hub.InvokeAsync(nameof(IGameHub.Pass));
        var second = (await ani.WaitFor(v => v.Xp is not null)).Xp!;
        Assert.Equal(0, second.FirstToday);
        Assert.True(second.Total > second.Xp);
    }

    [Fact]
    public async Task One_phone_games_give_xp_only_a_few_times_a_day()
    {
        using var scope = app.Services.CreateScope();
        var awards = scope.ServiceProvider.GetRequiredService<XpAwards>();
        var me = Guid.NewGuid();
        async Task<XpGain> Finish(bool online, bool won = false) => (await awards.GiveAsync("spy", online, new Dictionary<Guid, bool> { [me] = won }))[me];

        for (var i = 0; i < new XpSettings().PhonePerDay; i++) Assert.True((await Finish(online: false)).Xp > 0);
        var total = (await awards.TotalsAsync([me]))[me];
        Assert.Equal(new XpGain(0, total), await Finish(online: false));
        Assert.True((await Finish(online: true, won: true)) is { Won: > 0, FirstToday: 0 }); // online goes on giving
    }

    [Fact]
    public async Task A_game_with_bots_gives_a_part_and_is_not_the_first_of_the_day()
    {
        using var scope = app.Services.CreateScope();
        var awards = scope.ServiceProvider.GetRequiredService<XpAwards>();
        var me = Guid.NewGuid();
        async Task<XpGain> Finish(params BotLevel[] bots) => (await awards.GiveAsync("floor", online: true, new Dictionary<Guid, bool> { [me] = true }, bots))[me];

        var (easy, hard) = (await Finish(BotLevel.Easy), await Finish(BotLevel.Hard));
        Assert.InRange(easy.Xp, 3, 9); // 10% of 50 and 10, each a quarter more or less
        Assert.InRange(hard.Xp, 13, 24);
        Assert.InRange(hard.Coins, 0, 2);
        Assert.Equal(0, easy.FirstToday + hard.FirstToday);
        Assert.True((await Finish()) is { FirstToday: > 0, Coins: >= 3 }); // the first real one still is
    }

    [Fact]
    public async Task Only_the_host_adds_a_bot_through_the_hub()
    {
        await using var ani = new Player(app);
        await using var arman = new Player(app);
        await ani.Hub.StartAsync();
        await arman.Hub.StartAsync();
        var created = await ani.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.CreateRoom), "Ani", Lang.En, Settings with { Floor = new() });
        await arman.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.JoinRoom), created.RoomCode, "Arman", Lang.En);
        await ani.Hub.InvokeAsync(nameof(IGameHub.AddBot), BotLevel.Hard);
        Assert.Equal((BotLevel.Hard, "Bolt"), (await arman.WaitFor(v => v.Players.Length == 3)).Players.Where(p => p.Bot is not null).Select(p => (p.Bot!.Value, p.Name)).Single());
        await Assert.ThrowsAsync<HubException>(() => arman.Hub.InvokeAsync(nameof(IGameHub.AddBot), BotLevel.Easy));
    }

    [Fact]
    public void The_winner_is_who_beat_somebody()
    {
        RoomView View(string me, int a, int b)
        {
            var never = new NeverView(NeverStage.Ended, 1, 1, 1, null, null, [], 0, 0, [], [], [], null, [new("a", a, 0), new("b", b, 0)]);
            return new RoomView("CODE", RoomStage.Ended, me, [], Settings, null, null, null, Never: never);
        }
        Assert.True(Mingle.API.Rooms.Winners.Won(View("a", 3, 1)));
        Assert.False(Mingle.API.Rooms.Winners.Won(View("b", 3, 1)));
        Assert.False(Mingle.API.Rooms.Winners.Won(View("a", 2, 2)));
        Assert.False(Mingle.API.Rooms.Winners.Won(View("a", 0, 0)));
    }

    [Fact]
    public async Task A_locked_game_is_only_for_a_host_with_the_level_and_a_hidden_deck_is_not_listed()
    {
        var store = app.Services.GetRequiredService<Mingle.API.Admin.GameConfigStore>();
        var xp = (TestXp)app.Services.GetRequiredService<IXpStore>();
        await using var ani = new Player(app);
        await ani.Hub.StartAsync();
        await ani.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.CreateRoom), "Ani", Lang.En, Settings);
        try
        {
            store.Use(new GameConfig
            {
                GameAccess = System.Collections.Immutable.ImmutableDictionary<string, ItemAccess>.Empty.Add("questions", new(Access.Locked, 2)),
                DeckAccess = System.Collections.Immutable.ImmutableDictionary<string, ItemAccess>.Empty.Add("test", new(Access.Hidden)).Add("numbers", new(Access.Locked)),
            });
            foreach (var attempt in new Func<Task>[]
            {
                () => ani.Hub.InvokeAsync(nameof(IGameHub.StartGame)), // locked while the room was waiting
                () => ani.Hub.InvokeAsync(nameof(IGameHub.UpdateSettings), Settings),
                () => ani.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.CreateRoom), "Ani", Lang.En, Settings),
            })
                Assert.Contains(GameConfig.GameOff, (await Assert.ThrowsAsync<HubException>(attempt)).Message);

            xp.Finishes.Add(new() { AccountId = ani.Account, Game = "spy", Xp = 100, At = DateTimeOffset.UtcNow });
            await ani.Hub.InvokeAsync(nameof(IGameHub.UpdateSettings), Settings);

            var listed = DeckJson.ParseMany(await app.CreateClient().GetStringAsync("/api/decks"));
            Assert.Equal(["numbers"], listed.Select(d => d.Id)); // a locked deck is listed, to show its lock
        }
        finally { store.Use(new GameConfig()); }
    }

    [Fact]
    public async Task A_guest_must_sign_in_to_play_online()
    {
        await using var app = new App();
        await using var guest = new Player(app, guest: true);
        await guest.Hub.StartAsync();
        var ex = await Assert.ThrowsAsync<HubException>(() => guest.Hub.InvokeAsync<JoinResult>(nameof(Mingle.API.Hubs.GameHub.CreateRoom), "Ani", Lang.En, Settings));
        Assert.Contains(Mingle.API.Hubs.GameHub.SignInFirst, ex.Message);
    }

    /// <summary>The host starts, and everyone reads the rules; the last to read starts the game.</summary>
    private static async Task Start(Player host, params Player[] others)
    {
        await host.Hub.InvokeAsync(nameof(IGameHub.StartGame));
        foreach (var p in (Player[])[host, .. others]) await p.Hub.InvokeAsync(nameof(IGameHub.ReadRules));
    }

    [Fact]
    public async Task The_game_starts_when_everyone_has_read_the_rules_not_before()
    {
        await using var ani = new Player(app);
        await using var arman = new Player(app);
        await using var lilit = new Player(app);
        foreach (var p in new[] { ani, arman, lilit }) await p.Hub.StartAsync();
        var seat = await ani.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.CreateRoom), "Ani", Lang.En, Settings);
        await arman.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.JoinRoom), seat.RoomCode, "Arman", Lang.En);
        await lilit.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.JoinRoom), seat.RoomCode, "Lilit", Lang.En);

        await ani.Hub.InvokeAsync(nameof(IGameHub.StartGame));
        await ani.Hub.InvokeAsync(nameof(IGameHub.ReadRules));
        await ani.WaitFor(v => v is { Stage: RoomStage.Rules, ReadIds.Length: 1 });
        await Assert.ThrowsAsync<HubException>(() => ani.Hub.InvokeAsync(nameof(IGameHub.StartGame))); // the host can't skip it
        await arman.Hub.InvokeAsync(nameof(IGameHub.ReadRules));
        await lilit.Hub.InvokeAsync(nameof(IGameHub.Leave)); // the last one goes: the others need not wait
        await ani.WaitFor(v => v.Stage == RoomStage.Playing);
    }

    private static readonly RoomSettings Settings = new(new GameSettings { KindIds = ["finish"], CardCount = 3 }, ["test"]);

    [Fact]
    public async Task Two_players_create_join_answer_and_see_the_reveal()
    {
        await using var ani = new Player(app);
        await using var arman = new Player(app);
        await ani.Hub.StartAsync();
        await arman.Hub.StartAsync();

        var created = await ani.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.CreateRoom), "Ani", Lang.Hy, Settings);
        await arman.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.JoinRoom), created.RoomCode.ToLowerInvariant(), "Arman", Lang.En);
        await ani.WaitFor(v => v.Players.Length == 2);

        await Start(ani, arman);
        var armanCard = await arman.WaitFor(v => v.Stage == RoomStage.Playing);
        Assert.EndsWith("in en", armanCard.Game!.Prompt);

        await ani.Hub.InvokeAsync(nameof(IGameHub.SubmitAnswer), Answer.FromText("a secret"));
        var waiting = await arman.WaitFor(v => v.Game!.AnsweredCount == 1);
        Assert.Empty(waiting.Game!.RevealedAnswers); // Ani's answer must not reach Arman yet

        await arman.Hub.InvokeAsync(nameof(IGameHub.SubmitAnswer), Answer.FromText("mine"));
        var revealed = await ani.WaitFor(v => v.Game!.Phase == GamePhase.Discussing);
        Assert.Contains(revealed.Game!.RevealedAnswers, a => a.Text == "a secret");
        Assert.Contains(revealed.Game!.RevealedAnswers, a => a.Text == "mine");

        await arman.Hub.InvokeAsync(nameof(IGameHub.Next));
        await ani.WaitFor(v => v.Game!.CardNumber == 2);
    }

    [Fact]
    public async Task The_host_removes_a_player_and_that_phone_is_told()
    {
        await using var ani = new Player(app);
        await using var arman = new Player(app);
        await ani.Hub.StartAsync();
        await arman.Hub.StartAsync();
        var told = new TaskCompletionSource<string>();
        arman.Hub.On<string>(nameof(IGameClient.RemovedFromRoom), code => told.TrySetResult(code));

        var created = await ani.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.CreateRoom), "Ani", Lang.Hy, Settings);
        var seat = await arman.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.JoinRoom), created.RoomCode, "Arman", Lang.En);
        await ani.WaitFor(v => v.Players.Length == 2);

        await ani.Hub.InvokeAsync(nameof(IGameHub.RemovePlayer), seat.PlayerId);
        Assert.Equal(created.RoomCode, await told.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        await ani.WaitFor(v => v.Players.Length == 1);
    }

    [Fact]
    public async Task Two_players_swiping_at_once_move_on_one_card_only()
    {
        await using var ani = new Player(app);
        await using var arman = new Player(app);
        await ani.Hub.StartAsync();
        await arman.Hub.StartAsync();
        var settings = new RoomSettings(new GameSettings(), ["numbers"], Closest: new ClosestSettings(5));
        var created = await ani.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.CreateRoom), "Ani", Lang.En, settings);
        await arman.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.JoinRoom), created.RoomCode, "Arman", Lang.En);
        await ani.WaitFor(v => v.Players.Length == 2);
        await Start(ani, arman);
        await arman.WaitFor(v => v.Closest?.Round == 1);

        await ani.Hub.InvokeAsync(nameof(IGameHub.GuessClosest), 1.0);
        await arman.Hub.InvokeAsync(nameof(IGameHub.GuessClosest), 2.0);
        await ani.WaitFor(v => v.Closest!.Stage == ClosestStage.Revealed);

        // Both swipe the revealed card; the second "Next" arrives after the card has changed.
        await Task.WhenAll(
            ani.Hub.InvokeAsync(nameof(IGameHub.NextClosest)),
            arman.Hub.InvokeAsync(nameof(IGameHub.NextClosest)));
        await ani.Hub.InvokeAsync(nameof(IGameHub.NextClosest)); // a late one more, for good measure

        var now = await arman.WaitFor(v => v.Closest!.Round == 2);
        Assert.Equal(ClosestStage.Guessing, now.Closest!.Stage);
        // Asked of the room itself: a phone may get its last view a moment after its own call has returned.
        var room = app.Services.GetRequiredService<Mingle.API.Rooms.RoomRegistry>().Find(created.RoomCode)!;
        Assert.Equal(2, room.ViewFor(created.PlayerId).Closest!.Round);
    }

    [Fact]
    public async Task After_a_game_the_host_starts_a_new_one_with_the_same_group()
    {
        await using var ani = new Player(app);
        await using var arman = new Player(app);
        await ani.Hub.StartAsync();
        await arman.Hub.StartAsync();
        var created = await ani.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.CreateRoom), "Ani", Lang.Hy, Settings);
        await arman.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.JoinRoom), created.RoomCode, "Arman", Lang.En);
        await ani.WaitFor(v => v.Players.Length == 2);
        await Start(ani, arman);
        await arman.WaitFor(v => v.Stage == RoomStage.Playing);
        await ani.Hub.InvokeAsync(nameof(IGameHub.EndGame));
        await arman.WaitFor(v => v.Stage == RoomStage.Ended);

        await Assert.ThrowsAsync<HubException>(() => arman.Hub.InvokeAsync(nameof(IGameHub.BackToLobby)));
        await ani.Hub.InvokeAsync(nameof(IGameHub.BackToLobby));

        var lobby = await arman.WaitFor(v => v.Stage == RoomStage.Lobby);
        Assert.Equal(2, lobby.Players.Length);
        await Start(ani, arman);
        await arman.WaitFor(v => v.Stage == RoomStage.Playing);
    }

    [Fact]
    public async Task A_new_room_never_hears_from_the_room_this_phone_was_in_before()
    {
        // Ani finishes a game with Arman and makes a new room without leaving the old one (no "Home" tap).
        await using var ani = new Player(app);
        await using var arman = new Player(app);
        await ani.Hub.StartAsync();
        await arman.Hub.StartAsync();
        var old = await ani.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.CreateRoom), "Ani", Lang.Hy, Settings);
        await arman.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.JoinRoom), old.RoomCode, "Arman", Lang.En);
        await ani.WaitFor(v => v.Players.Length == 2);

        var fresh = await ani.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.CreateRoom), "Ani", Lang.Hy, Settings);
        await ani.WaitFor(v => v.Code == fresh.RoomCode);

        // Something happens in the old room: Arman taps "Home" there.
        await arman.Hub.InvokeAsync(nameof(IGameHub.Leave));
        await Task.Delay(300);
        Assert.Equal(fresh.RoomCode, ani.Latest!.Code);
    }

    [Fact]
    public async Task A_dropped_player_gets_their_seat_back_with_the_token()
    {
        await using var ani = new Player(app);
        await ani.Hub.StartAsync();
        var created = await ani.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.CreateRoom), "Ani", Lang.Hy, Settings);
        await ani.Hub.StopAsync();

        await using var again = new Player(app);
        await again.Hub.StartAsync();
        Assert.False(await again.Hub.InvokeAsync<bool>(nameof(IGameHub.Rejoin), created.RoomCode, created.PlayerId, "not-the-token"));
        Assert.True(await again.Hub.InvokeAsync<bool>(nameof(IGameHub.Rejoin), created.RoomCode, created.PlayerId, created.Token));

        var view = await again.WaitFor(v => v.YouId == created.PlayerId);
        Assert.True(view.YouAreHost);
    }

    [Fact]
    public async Task Room_rules_reach_the_player_as_readable_errors()
    {
        await using var ani = new Player(app);
        await ani.Hub.StartAsync();
        await ani.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.CreateRoom), "Ani", Lang.Hy, Settings);

        var ex = await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(() => ani.Hub.InvokeAsync(nameof(IGameHub.StartGame)));
        Assert.Contains("At least 2 players", ex.Message);
    }

    [Fact]
    public async Task Joining_an_unknown_room_fails_clearly()
    {
        await using var ani = new Player(app);
        await ani.Hub.StartAsync();

        var ex = await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(
            () => ani.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.JoinRoom), "ZZZZ", "Ani", Lang.Hy));
        Assert.Contains("Room not found", ex.Message);
    }

    [Fact]
    public async Task A_topics_game_without_ai_starts_with_library_cards()
    {
        await using var ani = new Player(app);
        await using var arman = new Player(app);
        await ani.Hub.StartAsync();
        await arman.Hub.StartAsync();

        var settings = new RoomSettings(new GameSettings(), [], DeckSource.Topics);
        var created = await ani.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.CreateRoom), "Ani", Lang.Hy, settings);
        await arman.Hub.InvokeAsync<JoinResult>(nameof(IGameHub.JoinRoom), created.RoomCode, "Arman", Lang.En);

        var armanLobby = await arman.WaitFor(v => v.Players.Length == 2 && v.Topics is not null);
        Assert.Equal(10, armanLobby.Topics!.Offer.Length);
        Assert.EndsWith("in en", armanLobby.Topics.Offer[0].Name);

        await arman.Hub.InvokeAsync(nameof(IGameHub.PickTopics), System.Collections.Immutable.ImmutableArray.Create(armanLobby.Topics.Offer[0].Code));
        var aniLobby = await ani.WaitFor(v => v.Players.Any(p => p.PickedTopics));
        Assert.Empty(aniLobby.Topics!.Picked); // Arman's picks are never shown to Ani

        await Start(ani, arman);
        var playing = await arman.WaitFor(v => v.Stage == RoomStage.Playing);
        Assert.True(playing.LibraryCards);
        Assert.Equal(TestDecks.Deck.Cards.Length, playing.Game!.CardCount);
    }
}
