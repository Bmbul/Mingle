using Mingle.API.Rooms;
using Mingle.Contracts;
using Mingle.DAL.Content;
using Mingle.Engine;

namespace Mingle.API.Tests;

public class GameConfigTests
{
    [Fact]
    public void A_conquest_map_is_kept_only_when_it_exists_and_history_maps_are_on()
    {
        RoomSettings On(string map) => new(new GameSettings(), [], Conquest: new ConquestSettings(Map: map));
        var config = new GameConfig();
        Assert.Equal("tigran", config.Apply(On("tigran")).Conquest!.Map);
        Assert.Equal(ConquestBoard.WorldId, config.Apply(On("atlantis")).Conquest!.Map);
        config.Features = config.Features with { ConquestMaps = false };
        Assert.Equal(ConquestBoard.WorldId, config.Apply(On("tigran")).Conquest!.Map);
    }

    [Fact]
    public void The_defaults_can_be_saved()
    {
        Assert.Empty(new GameConfig().Problems());
    }

    [Fact]
    public void A_default_outside_its_options_or_an_out_of_range_number_is_refused()
    {
        var bad = new GameConfig
        {
            GuessCards = new([10, 20], 15),
            MaxPlayers = 1,
            PickDeal = 10,
            PickKeep = 10, // must leave at least one card out
        };
        var problems = bad.Problems().ToList();
        Assert.Contains(problems, p => p.Contains("Guess the answer") && p.Contains("default"));
        Assert.Contains(problems, p => p.Contains("Players per room"));
        Assert.Contains(problems, p => p.Contains("cards kept"));
    }

    [Fact]
    public void An_unknown_score_list_style_is_refused()
    {
        Assert.Contains(new GameConfig { Scoreboard = (ScoreStyle)7 }.Problems(), p => p.Contains("score list style"));
    }

    [Fact]
    public void A_room_plays_with_the_admins_numbers_not_with_what_a_phone_sends()
    {
        var config = new GameConfig
        {
            Pieces = new PieceSettings(Seconds: 75, AnyoneSeconds: 10),
            Sabotage = new SabotageSettings(Seconds: 30, Prices: new(Fog: 90)),
            Spy = new SpySettings(QuestionSeconds: 40),
        };
        var room = new Room("ABCD", new ManualClock(), config);
        var ani = room.Join("Ani", Lang.Hy, "c-ani");
        room.Join("Arman", Lang.En, "c-arman");
        room.UpdateSettings(ani.Id, new RoomSettings(new GameSettings(), [], Pieces: new PieceSettings(4, Seconds: 9999)));
        room.Start(ani.Id, StarterContent.Current().Decks, 1);
        room.ActOnPieces(ani.Id, g => g.Begin(room.Now), hostOnly: true);
        var view = room.ViewFor(ani.Id);
        Assert.Equal((4, 75, 10), (view.Pieces!.Rounds, view.Pieces.SecondsLeft!.Value, view.Settings.Pieces!.AnyoneSeconds));

        var applied = config.Apply(new RoomSettings(new GameSettings(), [], Sabotage: new SabotageSettings(12), Spy: new SpySettings(WithTwists: false)));
        Assert.Equal((12, 30, 90, 40), (applied.Sabotage!.Rounds, applied.Sabotage.Seconds, applied.Sabotage.PriceOf(Sabotage.Fog), applied.Spy!.QuestionSeconds));
        Assert.False(applied.Spy.WithTwists); // the players' choice
        Assert.Null(applied.Pieces);
        Assert.Null(applied.Map);
    }

    [Fact]
    public void Settings_saved_before_a_number_existed_keep_its_default()
    {
        var old = System.Text.Json.JsonSerializer.Deserialize("""{"maxPlayers":9,"spy":{"rounds":4}}""", ContractsJsonContext.Default.GameConfig)!;
        Assert.Empty(old.Problems());
        Assert.True(old.Features is { Levels: true, Daily: true, Prize: true, Badges: true, Streak: true, SharedDecks: true, Friends: true }); // switches added later start on
        Assert.Equal((9, 4, 60, 60, 40), (old.MaxPlayers, old.Spy.Rounds, old.Spy.QuestionSeconds, old.Pieces.Seconds, old.Sabotage.PriceOf(Sabotage.Flip)));
    }

    [Fact]
    public void Everything_is_open_until_the_admin_locks_or_hides_it()
    {
        var config = System.Text.Json.JsonSerializer.Deserialize("""{"gameAccess":{"mafia":{"state":1,"level":4},"pick":{"state":1,"cards":7}},"deckAccess":{"a":{"state":2,"level":1}}}""", ContractsJsonContext.Default.GameConfig)!;
        Assert.Empty(config.Problems());
        Assert.True(config.CanPlay("spy", 1) && config.CanPlayDeck("b", 1));
        Assert.False(config.CanPlay("mafia", 3));
        Assert.True(config.CanPlay("mafia", 4));
        Assert.False(config.CanPlay("pick", 99)); // locked without a level: not yet
        Assert.False(config.CanPlayDeck("a", 99)); // hidden is hidden from everyone
        // Levels switched off: what a level would open is open, hidden stays hidden; on again, the locks are back.
        var noLevels = config with { Features = new() { Levels = false } };
        Assert.True(noLevels.CanPlay("mafia", 1) && noLevels.CanPlay("pick", 1) && !noLevels.AnyLocked());
        Assert.False(noLevels.CanPlayDeck("a", 99));
        Assert.True(config.Features.Levels && !config.CanPlay("mafia", 1));
        Assert.NotEmpty(new GameConfig { GameAccess = config.GameAccess.SetItem("spy", new((Access)9)) }.Problems());
        Assert.NotEmpty(new GameConfig { GameAccess = config.GameAccess.SetItem("spy", new(Access.Locked, -1)) }.Problems());
    }

    [Fact]
    public void Each_level_takes_more_xp_than_the_one_before()
    {
        var xp = new XpSettings();
        Assert.Equal([0, 100, 250, 450, 700], Enumerable.Range(1, 5).Select(xp.LevelStart));
        Assert.Equal((1, 1, 2, 4, 5), (xp.LevelAt(0), xp.LevelAt(99), xp.LevelAt(100), xp.LevelAt(699), xp.LevelAt(700)));
        Assert.Equal(1 + 10_000 / 10, new XpSettings(LevelTwo: 10, LevelStep: 0).LevelAt(10_000));

        var rolls = Enumerable.Range(0, 500).Select(_ => xp.Roll(50, Random.Shared)).ToList();
        Assert.All(rolls, r => Assert.InRange(r, 38, 62));
        Assert.True(rolls.Distinct().Count() > 10);
        Assert.Equal(50, (xp with { Vary = 0 }).Roll(50, Random.Shared));
    }

    [Fact]
    public void A_room_takes_as_many_players_as_the_settings_allow()
    {
        var room = new Room("ABCD", new ManualClock(), new GameConfig { MaxPlayers = 2 });
        room.Join("Ani", Lang.Hy, "c-ani");
        room.Join("Arman", Lang.En, "c-arman");
        Assert.Throws<RoomException>(() => room.Join("Lilit", Lang.Hy, "c-lilit"));
    }

    [Fact]
    public void A_signed_in_player_gets_their_own_seat_back_from_another_phone()
    {
        var room = new Room("ABCD", new ManualClock());
        var ani = Guid.NewGuid();
        var seat = room.Join("Ani", Lang.Hy, "phone-1", ani);
        room.Join("Arman", Lang.En, "phone-2");
        room.Disconnect("phone-1");

        var again = room.Join("Ani 2", Lang.Hy, "phone-3", ani); // a second phone, same account
        Assert.Equal(seat.Id, again.Id);
        Assert.Equal("Ani", again.Name); // the seat keeps its name
        Assert.Equal(seat.Id, room.RejoinAccount(ani, "phone-4")!.Id);
        Assert.Null(room.RejoinAccount(Guid.NewGuid(), "phone-5")); // no seat for another account
        Assert.Equal([ani], room.AccountIds()); // the guest has none
    }
}
