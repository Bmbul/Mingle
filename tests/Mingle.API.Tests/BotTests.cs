using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Mingle.API.Admin;
using Mingle.API.Rooms;
using Mingle.Contracts;
using Mingle.DAL.Content;
using Mingle.Engine;

namespace Mingle.API.Tests;

public class BotTests(GameHubTests.App app) : IClassFixture<GameHubTests.App>
{
    private static readonly RoomSettings Base = new(new GameSettings { CardCount = 10 }, []);

    private static System.Collections.Immutable.ImmutableArray<string> Questions => [.. StarterContent.Current().Decks.Where(d => d.Style == DeckStyle.Questions).Select(d => d.Id)];

    private static RoomSettings SettingsFor(string game) => game switch
    {
        "onetruth" => Base with { Facts = new() },
        "whosefact" => Base with { Facts = new(FactGameKind.WhoseFact) },
        "trueorfalse" => Base with { Facts = new(FactGameKind.TrueOrFalse, FactsEach: 2) },
        "guess" => Base with { Guess = new() },
        "odd" => Base with { Odd = new() },
        "never" => Base with { Never = new() },
        "closest" => Base with { Closest = new() },
        "mirror" => Base with { Mirror = new() },
        "higher" => Base with { Higher = new() },
        "meyou" => Base with { MeYou = new() },
        "pick" => Base with { Pick = new() },
        "code" => Base with { CodeGame = new() },
        "map" => Base with { Map = new() },
        "sabotage" => Base with { Sabotage = new() },
        "tunnels" => Base with { Tunnels = new() },
        "conquest" => Base with { Conquest = new() },
        "floor" => Base with { Floor = new(), DeckIds = Questions },
        "bridge" => Base with { Bridge = new(), DeckIds = Questions },
        "light" => Base with { Light = new(), DeckIds = Questions },
        "doors" => Base with { Doors = new(), DeckIds = Questions },
        "five" => Base with { Five = new(), DeckIds = Questions },
        "pieces" => Base with { Pieces = new() },
        "have" => Base with { Have = new() },
        "top" => Base with { Top = new() },
        "spy" => Base with { Spy = new() },
        "mafia" => Base with { Mafia = new() },
        "defuse" => Base with { Defuse = new() },
        "auction" => Base with { Auction = new() },
        "match" => Base with { Match = new() },
        _ => Base,
    };

    /// <summary>What the person presses that a bot never does: start, "Next", and the clock the phones report.</summary>
    private static void PressOn(Room room, string me, RoomView v)
    {
        try
        {
            if (v.Game is { Phase: GamePhase.Discussing }) room.Act(me, new NextCard(me));
            if (v.Facts is { Stage: FactStage.Revealed }) room.ActOnFacts(me, g => g.Next());
            if (v.Guess is { Stage: GuessStage.Marking }) room.ActOnGuess(me, g => g.Next(), turnOrHost: true);
            if (v.Odd is { Stage: OddStage.Revealed }) room.ActOnOdd(me, g => g.Next());
            if (v.Never is { Stage: NeverStage.Revealed }) room.ActOnNever(me, g => g.Next());
            if (v.Match is { Stage: MatchStage.Revealed }) room.ActOnMatch(me, g => g.Next());
            if (v.Mirror is { Stage: MirrorStage.Revealed }) room.ActOnMirror(me, g => g.Next());
            if (v.Higher is { Stage: HigherStage.Revealed }) room.ActOnHigher(me, g => g.Next());
            if (v.MeYou is { Stage: MeYouStage.Revealed }) room.ActOnMeYou(me, g => g.Next());
            if (v.Auction is { Stage: AuctionStage.Revealed }) room.ActOnAuction(me, g => g.Next());
            if (v.Closest is { Stage: ClosestStage.Revealed }) room.ActOnClosest(me, g => g.Next());
            if (v.Map is { } m) room.ActOnMap(me, g => { if (m.Stage == MapStage.Teams) g.Begin(); else if (m.Stage == MapStage.Result) g.Next(room.Now); else g.TimeUp(room.Now); });
            if (v.Sabotage is { } s) room.ActOnSabotage(me, g => { if (s.Stage == SabotageStage.Teams) g.Begin(room.Now); else if (s.Stage == SabotageStage.Result) g.Next(); else g.TimeUp(room.Now); });
            if (v.Pieces is { } p) room.ActOnPieces(me, g => { if (p.Stage == PieceStage.Teams) g.Begin(room.Now); else if (p.Stage == PieceStage.Result) g.Next(room.Now); else g.TimeUp(room.Now); });
            if (v.Conquest is { } c) room.ActOnConquest(me, g => { if (c.Stage == ConquestStage.Reveal) g.Next(room.Now); else g.TimeUp(room.Now); });
            if (v.Standing is { } f) room.ActOnStanding(me, g => { if (f.Stage == StandingStage.Ready) g.Begin(room.Now); else if (f.Stage == StandingStage.Result) g.Next(room.Now); else if (f.Question is not null) g.Answered(me, false, room.Now); else g.TimeUp(room.Now); });
            if (v.Tunnels is { } t) room.ActOnTunnels(me, g => { if (t.Stage == TunnelStage.Reveal) g.Next(room.Now); else g.TimeUp(room.Now); });
            if (v.Have is { } h) room.ActOnHave(me, g => { if (h.Stage == HaveStage.Result) g.Next(room.Now); else g.TimeUp(room.Now); });
            if (v.Top is { } q) room.ActOnTop(me, g => { if (q.Stage == TopStage.Teams) g.Begin(room.Now); else if (q.Stage == TopStage.Result) g.Next(room.Now); else g.TimeUp(room.Now); });
            if (v.Spy is { } y) room.ActOnSpy(me, g => { if (y.Stage == SpyStage.Result) g.Next(room.Now); else g.TimeUp(room.Now); });
            if (v.Mafia is not null) room.ActOnMafia(me, g => g.TimeUp(room.Now));
            if (v.Defuse is not null) room.ActOnDefuse(me, g => { if (g.Stage == DefuseStage.Teams) g.Begin(); else g.TimeUp(room.Now); });
        }
        catch (RoomException) { }
    }

    /// <summary>One person and the bots play until the game ends; how often a bot moved.</summary>
    private static int PlayToTheEnd(Room room, string me, ManualClock clock)
    {
        var random = new Random(5);
        // The person plays at random too, and decides for their team.
        var everyone = room.ViewFor(me).Players.Select(p => p.Id).ToHashSet();
        var botMoves = 0;
        for (var i = 0; i < 20_000 && room.Stage == RoomStage.Playing; i++)
        {
            clock.Now = clock.Now.AddSeconds(1);
            if (room.PlayBots(random)) botMoves++;
            if (room.Stage != RoomStage.Playing) break;
            try { BotMoves.Move(room, room.ViewFor(me), everyone, random); }
            catch (RoomException) { }
            if (room.Stage == RoomStage.Playing) PressOn(room, me, room.ViewFor(me));
        }
        return botMoves;
    }

    [Theory]
    [InlineData("questions", 3)]
    [InlineData("onetruth", 3)]
    [InlineData("whosefact", 4)]
    [InlineData("trueorfalse", 2)]
    [InlineData("guess", 3)]
    [InlineData("odd", 4)]
    [InlineData("never", 2)]
    [InlineData("never", 5)]
    [InlineData("closest", 3)]
    [InlineData("mirror", 3)]
    [InlineData("higher", 4)]
    [InlineData("meyou", 2)]
    [InlineData("pick", 2)]
    [InlineData("code", 2)]
    [InlineData("map", 5)]
    [InlineData("sabotage", 5)]
    [InlineData("tunnels", 6)]
    [InlineData("conquest", 2)]
    [InlineData("conquest", 6)]
    [InlineData("floor", 2)]
    [InlineData("floor", 7)]
    [InlineData("bridge", 2)]
    [InlineData("bridge", 10)]
    [InlineData("light", 2)]
    [InlineData("light", 10)]
    [InlineData("doors", 2)]
    [InlineData("doors", 10)]
    [InlineData("five", 2)]
    [InlineData("pieces", 6)]
    [InlineData("top", 2)]
    [InlineData("top", 3)]
    [InlineData("top", 7)]
    [InlineData("spy", 8)]
    [InlineData("mafia", 10)]
    [InlineData("defuse", 2)]
    [InlineData("defuse", 5)]
    [InlineData("defuse", 9)]
    [InlineData("have", 2)]
    [InlineData("have", 6)]
    [InlineData("auction", 4)]
    [InlineData("match", 4)]
    public void One_person_and_bots_play_every_game_to_the_end(string game, int players)
    {
        var clock = new ManualClock();
        var room = new Room("ABCD", clock);
        var me = room.Join("Ani", Lang.Hy, "c").Id;
        room.UpdateSettings(me, SettingsFor(game));
        Assert.Equal(game, room.Settings.GameId());
        room.AddBots(players - 1);
        room.Start(me, StarterContent.Current().Decks, 1);

        var botMoves = PlayToTheEnd(room, me, clock);

        Assert.Equal(RoomStage.Ended, room.Stage);
        Assert.True(botMoves > 0);
    }

    [Fact]
    public void Players_can_be_asked_to_be_friends_but_not_guests_and_bots()
    {
        var room = new Room("ABCD", new ManualClock());
        var (id, ani) = (Guid.NewGuid(), room.Join("Ani", Lang.Hy, "c").Id);
        room.Join("Arman", Lang.Hy, "c2", id);
        room.AddBots(1);
        Assert.Equal([null, id.ToString(), null], room.ViewFor(ani).Players.Select(p => p.AccountId));
    }

    [Fact]
    public void A_couple_room_takes_one_bot()
    {
        var room = new Room("ABCD", new ManualClock());
        var ani = room.Join("Ani", Lang.Hy, "c").Id;
        room.UpdateSettings(ani, SettingsFor("have") with { Couple = true });
        Assert.Throws<RoomException>(() => room.AddBots(2));
        room.AddBots(1);
        Assert.Throws<RoomException>(() => room.AddBots(1));
        Assert.Equal(2, room.ViewFor(ani).Players.Length);

        // Three came for a group game, then the host picked one for a couple.
        room.UpdateSettings(ani, SettingsFor("have"));
        room.AddBots(1);
        room.UpdateSettings(ani, SettingsFor("have") with { Couple = true });
        Assert.Equal("The room is full.", Assert.Throws<RoomException>(() => room.AddBots(1)).Message);
    }

    [Fact]
    public void A_host_adds_bots_only_where_they_think_and_they_leave_with_the_game()
    {
        var room = new Room("ABCD", new ManualClock());
        var ani = room.Join("Ani", Lang.En, "c").Id;
        var arman = room.Join("Arman", Lang.En, "c2").Id;
        Assert.Throws<RoomException>(() => room.AddBot(ani, BotLevel.Easy)); // questions: bots cannot talk
        room.UpdateSettings(ani, SettingsFor("floor"));
        Assert.Throws<RoomException>(() => room.AddBot(arman, BotLevel.Easy));
        for (var i = 0; i < 8; i++) room.AddBot(ani, BotLevel.Hard);
        Assert.Throws<RoomException>(() => room.AddBot(ani, BotLevel.Hard)); // ten seats

        room.UpdateSettings(ani, SettingsFor("conquest")); // six seats
        Assert.Equal(6, room.ViewFor(ani).Players.Length);
        room.UpdateSettings(ani, SettingsFor("closest"));
        Assert.Equal(["Ani", "Arman"], room.ViewFor(ani).Players.Select(p => p.Name));

        var off = new Room("ABCE", new ManualClock(), new GameConfig { Features = new() { Bots = false } });
        var host = off.Join("Ani", Lang.En, "c").Id;
        off.UpdateSettings(host, SettingsFor("floor"));
        Assert.Throws<RoomException>(() => off.AddBot(host, BotLevel.Easy));
    }

    [Fact]
    public void The_average_of_the_bots_decides_what_a_game_gives()
    {
        var clock = new ManualClock();
        var room = new Room("ABCD", clock);
        var ani = room.Join("Ani", Lang.En, "c", Guid.NewGuid()).Id;
        room.UpdateSettings(ani, SettingsFor("floor"));
        room.AddBot(ani, BotLevel.Hard);
        room.AddBot(ani, BotLevel.Medium);
        room.Start(ani, StarterContent.Current().Decks, 1);
        Assert.False(room.ViewFor(ani).Standing!.Talk); // nobody to ask
        room.Act(ani, new EndGame(ani));
        Assert.Equal([BotLevel.Hard, BotLevel.Medium], room.TakePlayedGame()!.Value.Bots);

        var rewards = new BotRewards();
        Assert.Equal(25, rewards.Percent([BotLevel.Hard, BotLevel.Medium]));
        Assert.Equal(17, rewards.Percent([BotLevel.Medium, BotLevel.Medium, BotLevel.Easy]));
        Assert.Equal(100, rewards.Percent([]));
    }

    [Fact]
    public void Two_people_with_a_bot_play_a_game_like_any_other()
    {
        Assert.Empty(Play(friendStays: true));
        Assert.Equal([BotLevel.Hard], Play(friendStays: false)); // alone at the end

        static IReadOnlyList<BotLevel> Play(bool friendStays)
        {
            var clock = new ManualClock();
            var room = new Room("ABCD", clock);
            var ani = room.Join("Ani", Lang.En, "c", Guid.NewGuid()).Id;
            var arman = room.Join("Arman", Lang.En, "d", Guid.NewGuid()).Id;
            room.UpdateSettings(ani, SettingsFor("floor") with { DeckIds = [] }); // no asking: Arman does nothing here
            room.AddBot(ani, BotLevel.Hard);
            room.Start(ani, StarterContent.Current().Decks, 1);
            if (!friendStays) room.Leave(arman);
            PlayToTheEnd(room, ani, clock);
            var played = room.TakePlayedGame()!.Value;
            Assert.Equal(friendStays ? 2 : 1, played.Finished.Count);
            return played.Bots;
        }
    }

    [Fact]
    public void Bots_fill_free_seats_but_are_never_the_host_and_do_not_keep_a_room_open()
    {
        var room = new Room("ABCD", new ManualClock());
        var ani = room.Join("Ani", Lang.Ru, "c");
        room.AddBots(2);
        room.Remove(ani.Id, room.ViewFor(ani.Id).Players[1].Id);
        room.AddBots(2);
        var players = room.ViewFor(ani.Id).Players;
        Assert.Equal(["Ani", "Чип", "Винтик", "Батарейка"], players.Select(p => p.Name));
        Assert.All(players, p => Assert.True(p.Connected && p.Lang == Lang.Ru));
        Assert.Throws<RoomException>(() => room.AddBots(0));
        Assert.Throws<RoomException>(() => room.AddBots(9)); // twelve seats

        room.UpdateSettings(ani.Id, SettingsFor("closest"));
        room.Start(ani.Id, TestDecks.All, 1);
        Assert.Throws<RoomException>(() => room.AddBots(1));
        room.Leave(ani.Id);
        Assert.False(room.AnyoneConnected);
        Assert.All(Enumerable.Range(0, 20), _ => Assert.False(room.PlayBots(new Random(1)))); // nobody to play with
        room.Rejoin(ani.Id, ani.Token, "c2");
        Assert.True(room.ViewFor(ani.Id).YouAreHost);
    }

    [Fact]
    public async Task The_admin_adds_bots_by_room_code_and_they_play_by_themselves()
    {
        await using var withPassword = app.WithWebHostBuilder(b => b.UseSetting("Admin:Password", "correct horse battery"));
        var http = withPassword.CreateClient();
        var room = withPassword.Services.GetRequiredService<RoomRegistry>().Create();
        var ani = room.Join("Ani", Lang.En, "c");
        room.UpdateSettings(ani.Id, SettingsFor("closest"));

        Assert.Equal(HttpStatusCode.Unauthorized, (await http.PostAsync($"api/admin/rooms/{room.Code}/bots?count=2", null)).StatusCode);
        http.DefaultRequestHeaders.Add(AdminController.KeyHeader, "correct horse battery");
        Assert.Equal(HttpStatusCode.NotFound, (await http.PostAsync("api/admin/rooms/0000/bots?count=2", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsync($"api/admin/rooms/{room.Code}/bots?count=50", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await http.PostAsync($"api/admin/rooms/{room.Code.ToLowerInvariant()}/bots?count=2", null)).StatusCode);

        room.Start(ani.Id, TestDecks.All, 1);
        for (var i = 0; i < 300 && room.ViewFor(ani.Id).Closest!.GuessedIds.Length < 2; i++) await Task.Delay(100);
        Assert.Equal(2, room.ViewFor(ani.Id).Closest!.GuessedIds.Length);
    }
}
