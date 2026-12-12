using Mingle.Engine;

namespace Mingle.Engine.Tests;

public class MafiaTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 12, 20, 0, 0, TimeSpan.Zero);
    private static readonly MafiaSettings Defaults = new();

    private static MafiaGame New(int players = 10, int seed = 1) =>
        new(Enumerable.Range(0, players).Select(i => new Player($"p{i}", $"P{i}", Lang.Hy)), Defaults, seed);

    /// <summary>The first day, the first player about to speak.</summary>
    private static MafiaGame FirstDay(int players = 10, int seed = 1)
    {
        var game = New(players, seed);
        game.Begin(T0);
        game.EndMeeting(T0);
        return game;
    }

    private static MafiaView Judge(MafiaGame game) => game.ForJudge(T0);
    private static List<string> Alive(MafiaGame game) => [.. Judge(game).Seats.Where(s => !s.Out).Select(s => s.Id)];
    private static string Who(MafiaGame game, MafiaRole role) => Judge(game).Seats.First(s => s.Role == role).Id;
    private static List<string> Town(MafiaGame game) => [.. Alive(game).Where(id => !game.IsMafia(id))];

    /// <summary>Everyone speaks; the first ones put up the given players.</summary>
    private static void Speeches(MafiaGame game, params string[] up)
    {
        var next = 0;
        while (game.Stage == MafiaStage.Speeches)
        {
            if (next < up.Length) game.Nominate(game.SpeakerId!, up[next++]);
            game.Spoken(T0);
        }
    }

    private static void TalkToNight(MafiaGame game)
    {
        while (game.SpeakerId is not null) game.Spoken(T0);
    }

    private static void Votes(MafiaGame game, params string[] targets)
    {
        var voters = Alive(game);
        for (var i = 0; i < voters.Count; i++) game.Vote(voters[i], targets[i % targets.Length], T0);
    }

    [Theory]
    [InlineData(6, 1)]
    [InlineData(7, 2)]
    [InlineData(9, 2)]
    [InlineData(10, 3)]
    [InlineData(12, 3)]
    public void There_is_one_don_one_sheriff_and_as_many_mafia_as_the_table_needs(int players, int mafia)
    {
        var view = Judge(New(players));
        Assert.Equal(mafia, view.MafiaCount);
        Assert.Equal(mafia - 1, view.Seats.Count(s => s.Role == MafiaRole.Mafia));
        Assert.Single(view.Seats, s => s.Role == MafiaRole.Don);
        Assert.Single(view.Seats, s => s.Role == MafiaRole.Sheriff);
        Assert.Throws<MafiaRuleException>(() => New(5));
    }

    [Fact]
    public void The_mafia_know_each_other_and_nobody_else_knows_anyone()
    {
        var game = New();
        foreach (var seat in Judge(game).Seats)
        {
            var known = game.ForPlayer(seat.Id, T0).Seats.Where(s => s.Role is not null).Select(s => s.Id).ToList();
            if (game.IsMafia(seat.Id)) Assert.Equal(Judge(game).Seats.Where(s => game.IsMafia(s.Id)).Select(s => s.Id), known);
            else Assert.Equal([seat.Id], known);
        }
        Assert.All(game.ForPlayer("stranger", T0).Seats, s => Assert.Null(s.Role));
    }

    [Fact]
    public void Only_the_don_sets_the_order_and_only_the_mafia_see_it()
    {
        var game = New();
        game.Begin(T0);
        var town = Town(game);
        game.Order(Who(game, MafiaRole.Don), town[0]);
        game.Order(Who(game, MafiaRole.Don), town[1]);
        Assert.Throws<MafiaRuleException>(() => game.Order(Who(game, MafiaRole.Mafia), town[2]));
        Assert.Equal([town[0], town[1]], game.ForPlayer(Who(game, MafiaRole.Mafia), T0).KillOrder.AsEnumerable());
        Assert.Empty(game.ForPlayer(Who(game, MafiaRole.Sheriff), T0).KillOrder);
    }

    [Fact]
    public void Each_day_starts_with_the_next_player()
    {
        var game = FirstDay();
        Assert.Equal("p0", game.SpeakerId);
        Speeches(game);
        game.EndNight(null, T0);
        Assert.Equal(("p1", 2), (game.SpeakerId, game.Day));
        Assert.Equal("p0", Judge(game).Speakers[^1]);
        Speeches(game);
        game.EndNight("p2", T0);
        game.Spoken(T0); // last words
        Assert.Equal("p3", game.SpeakerId);
    }

    [Fact]
    public void One_name_on_the_first_day_is_not_voted_on_later_it_is_enough()
    {
        var game = FirstDay();
        var town = Town(game);
        Speeches(game, town[0]);
        Assert.Equal((MafiaStage.Night, MafiaNewsKind.NoVote), (game.Stage, Judge(game).News!.Kind));
        game.EndNight(null, T0);
        Speeches(game, town[0]);
        Assert.Equal((MafiaStage.LastWords, town[0]), (game.Stage, game.SpeakerId));
        game.Spoken(T0);
        Assert.Equal(MafiaStage.Night, game.Stage);
    }

    [Fact]
    public void A_speaker_puts_up_one_player_and_nobody_twice()
    {
        var game = FirstDay();
        game.Nominate("p0", "p5");
        game.Nominate("p0", "p6"); // changed their mind
        Assert.Throws<MafiaRuleException>(() => game.Nominate("p1", "p5"));
        game.Spoken(T0);
        Assert.Throws<MafiaRuleException>(() => game.Nominate("p1", "p6"));
        Assert.Equal(["p6"], Judge(game).Nominees.AsEnumerable());
    }

    [Fact]
    public void Who_does_not_vote_votes_for_the_last_one_up()
    {
        var game = FirstDay();
        var town = Town(game);
        Speeches(game, town[0], town[1]);
        game.Vote("p0", town[0], T0);
        game.TimeUp(T0.AddSeconds(Defaults.VoteSeconds));
        Assert.Equal(town[1], game.SpeakerId);
        Assert.Equal(9, Judge(game).Votes.Count(v => v.ForId == town[1]));
        // The clock waits until the screens have shown the votes.
        Assert.True(game.ForJudge(T0.AddSeconds(Defaults.VoteSeconds)).SecondsLeft > Defaults.SpeechSeconds);
    }

    [Fact]
    public void A_tie_speaks_again_and_the_same_tie_lets_the_table_decide()
    {
        foreach (var leave in new[] { true, false })
        {
            var game = FirstDay();
            var town = Town(game);
            Speeches(game, town[0], town[1], town[2]);
            Votes(game, town[0], town[1]);
            Assert.Equal(MafiaStage.TieSpeeches, game.Stage);
            TalkToNight(game);
            Assert.Equal([town[0], town[1]], Judge(game).Nominees.AsEnumerable());
            Votes(game, town[0], town[1]);
            Assert.Equal(MafiaStage.Lift, game.Stage);
            foreach (var id in Alive(game)) game.VoteLift(id, leave, T0);
            Assert.Equal(leave ? MafiaStage.LastWords : MafiaStage.Night, game.Stage);
            Assert.Equal(leave ? 8 : 10, Alive(game).Count);
        }
    }

    [Fact]
    public void A_smaller_tie_after_a_tie_speaks_again()
    {
        var game = FirstDay(12);
        var town = Town(game);
        Speeches(game, town[0], town[1], town[2]);
        Votes(game, town[0], town[1], town[2]);
        TalkToNight(game);
        Votes(game, town[0], town[1]);
        Assert.Equal((MafiaStage.TieSpeeches, 2), (game.Stage, Judge(game).Speakers.Length));
    }

    [Fact]
    public void The_judge_counts_hands_and_every_player_has_one_vote()
    {
        var game = FirstDay();
        var town = Town(game);
        Speeches(game, town[0], town[1]);
        Assert.Throws<MafiaRuleException>(() => game.CountVotes([3, 4], T0));
        game.CountVotes([7, 3], T0);
        Assert.Equal(town[0], game.SpeakerId);
    }

    [Fact]
    public void A_shot_counts_only_when_all_the_mafia_pick_the_same_player()
    {
        foreach (var same in new[] { true, false })
        {
            var game = FirstDay();
            Speeches(game);
            var town = Town(game);
            var mafia = Alive(game).Where(game.IsMafia).ToList();
            foreach (var id in Alive(game)) game.Shoot(id, id == mafia[0] && !same ? town[1] : town[0], T0);
            Assert.Equal(MafiaStage.Night, game.Stage); // the second picks are still to come
            game.TimeUp(T0.AddSeconds(Defaults.NightSeconds));
            Assert.Equal(same ? MafiaNewsKind.Killed : MafiaNewsKind.Missed, Judge(game).News!.Kind);
            Assert.Equal(same ? town[0] : "p1", game.SpeakerId);
        }
    }

    [Fact]
    public void A_night_ends_soon_after_everyone_has_picked_twice()
    {
        var game = FirstDay();
        Speeches(game);
        foreach (var id in Alive(game)) game.Shoot(id, "p1", T0);
        foreach (var id in Alive(game).Skip(1)) game.Look(id, "p1", T0);
        Assert.Equal(Defaults.NightSeconds, Judge(game).SecondsLeft);
        game.Look("p0", "p1", T0);
        Assert.Equal(MafiaGame.DawnSeconds, Judge(game).SecondsLeft);
        game.TimeUp(T0.AddSeconds(MafiaGame.DawnSeconds));
        Assert.Equal(MafiaStage.LastWords, game.Stage);
    }

    [Fact]
    public void The_sheriff_finds_mafia_the_don_finds_the_sheriff_and_the_rest_find_nothing()
    {
        var game = FirstDay();
        Speeches(game);
        var (don, sheriff) = (Who(game, MafiaRole.Don), Who(game, MafiaRole.Sheriff));
        var citizen = Who(game, MafiaRole.Citizen);
        game.Look(sheriff, don, T0);
        game.Look(don, sheriff, T0);
        game.Look(citizen, don, T0);
        Assert.Throws<MafiaRuleException>(() => game.Look(sheriff, citizen, T0));
        Assert.Equal(new MafiaCheck(don, true), Assert.Single(game.ForPlayer(sheriff, T0).Checks));
        Assert.Equal(new MafiaCheck(sheriff, true), Assert.Single(game.ForPlayer(don, T0).Checks));
        Assert.Empty(game.ForPlayer(citizen, T0).Checks);
    }

    [Fact]
    public void The_first_one_shot_names_three_and_sees_the_roles_only_after_their_last_words()
    {
        var game = FirstDay();
        Speeches(game);
        var victim = Who(game, MafiaRole.Citizen);
        game.EndNight(victim, T0);
        var others = Alive(game);
        Assert.True(game.ForPlayer(victim, T0).CanName);
        foreach (var id in others.Take(3)) game.Suspect(victim, id);
        Assert.Throws<MafiaRuleException>(() => game.Suspect(victim, others[3]));
        Assert.Equal(1, game.ForPlayer(victim, T0).Seats.Count(s => s.Role is not null));
        game.Spoken(T0);
        Assert.All(game.ForPlayer(victim, T0).Seats, s => Assert.NotNull(s.Role));
        Assert.Equal(1, game.ForPlayer(Who(game, MafiaRole.Sheriff), T0).Seats.Count(s => s.Role is not null)); // the role of the one who left stays hidden
    }

    [Fact]
    public void The_town_wins_without_mafia_and_the_mafia_when_they_are_half()
    {
        var town = FirstDay(6);
        Speeches(town);
        town.EndNight(Who(town, MafiaRole.Don), T0);
        Assert.Equal((MafiaStage.Ended, true), (town.Stage, Judge(town).TownWon));

        var mafia = FirstDay(6);
        while (mafia.Stage != MafiaStage.Ended)
        {
            if (mafia.Stage == MafiaStage.Night) mafia.EndNight(Town(mafia)[0], T0);
            else mafia.Spoken(T0);
        }
        Assert.Equal((2, false), (Alive(mafia).Count, Judge(mafia).TownWon));
    }

    [Fact]
    public void The_clock_alone_plays_a_game_on_and_too_early_does_nothing()
    {
        var game = New();
        game.Begin(T0);
        game.TimeUp(T0.AddSeconds(1));
        Assert.Equal(MafiaStage.Meeting, game.Stage);
        var now = T0;
        for (var i = 0; i < 100; i++) game.TimeUp(now = now.AddMinutes(1));
        Assert.True(game.Day > 5);
        Assert.Equal(10, Alive(game).Count);
    }

    [Fact]
    public void Whoever_leaves_for_good_is_out_and_the_game_goes_on_at_every_step()
    {
        // The one speaking.
        var game = FirstDay();
        game.Leave("p0", T0);
        Assert.Equal("p1", game.SpeakerId);
        // The last one still to speak.
        while (game.SpeakerId != "p9") game.Spoken(T0);
        game.Leave("p9", T0);
        Assert.NotEqual(MafiaStage.Speeches, game.Stage);

        // One who is up, in the vote; then the last one the vote waits for.
        game = FirstDay();
        Speeches(game, "p4", "p5", "p6");
        game.Leave("p4", T0);
        Assert.Equal((MafiaStage.Night, MafiaNewsKind.Stayed), (game.Stage, Judge(game).News!.Kind));
        game = FirstDay();
        Speeches(game, "p4", "p5");
        foreach (var id in Alive(game).Where(id => id != "p9")) game.Vote(id, "p5", T0);
        game.Leave("p9", T0);
        Assert.NotEqual(MafiaStage.Voting, game.Stage);

        // The mafia one by one: the town has won.
        game = New();
        foreach (var id in Alive(game).Where(game.IsMafia)) game.Leave(id, T0);
        Assert.True(Judge(game).TownWon);
    }
}
