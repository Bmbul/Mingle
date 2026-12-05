using Mingle.API.Rooms;
using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.API.Tests;

public class GameConfigTests
{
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
    public void A_room_takes_as_many_players_as_the_settings_allow()
    {
        var room = new Room("ABCD", new ManualClock(), new GameConfig { MaxPlayers = 2 });
        room.Join("Ani", Lang.Hy, "c-ani");
        room.Join("Arman", Lang.En, "c-arman");
        Assert.Throws<RoomException>(() => room.Join("Lilit", Lang.Hy, "c-lilit"));
    }
}
