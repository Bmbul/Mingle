using System.Collections.Immutable;
using Mingle.API.Rooms;
using Mingle.Contracts;
using Mingle.DAL.Content;
using Mingle.Engine;

namespace Mingle.API.Tests;

public class RoomTests
{
    private static readonly RoomSettings Written = new(new GameSettings { KindIds = ["finish"], CardCount = 5 }, ["test"]);

    private static (Room Room, RoomMember Ani, RoomMember Arman) Lobby()
    {
        var room = new Room("ABCD", new ManualClock());
        var ani = room.Join("Ani", Lang.Hy, "c-ani");
        var arman = room.Join("Arman", Lang.En, "c-arman");
        room.UpdateSettings(ani.Id, Written);
        return (room, ani, arman);
    }

    [Fact]
    public void The_first_player_is_the_host()
    {
        var (room, ani, arman) = Lobby();
        var view = room.ViewFor(arman.Id);

        Assert.True(view.Players.Single(p => p.Id == ani.Id).IsHost);
        Assert.False(view.YouAreHost);
    }

    [Fact]
    public void Lobby_emojis_and_suggestions_reach_everyone_and_reject_anything_else()
    {
        var (room, ani, arman) = Lobby();

        room.SendEmoji(arman.Id, "🔥");
        room.SendEmoji(arman.Id, "🔥");
        room.SuggestGame(arman.Id, "closest");
        var seen = room.ViewFor(ani.Id).Players.Single(p => p.Id == arman.Id);
        Assert.Equal(("🔥", 2, "closest"), (seen.Emoji, seen.EmojiCount, seen.Suggestion));

        Assert.Throws<RoomException>(() => room.SendEmoji(arman.Id, "<script>"));
        Assert.Throws<RoomException>(() => room.SuggestGame(arman.Id, "Closest Wins!"));

        // Starting the game clears the suggestions, and emojis wait for the next lobby.
        room.Start(ani.Id, TestDecks.All, 1);
        Assert.Null(room.ViewFor(ani.Id).Players.Single(p => p.Id == arman.Id).Suggestion);
        Assert.Throws<RoomException>(() => room.SendEmoji(arman.Id, "🔥"));
    }

    [Fact]
    public void Spy_plays_its_decks_in_a_room_and_only_the_spy_does_not_get_the_word()
    {
        var (room, ani, arman) = Lobby();
        room.UpdateSettings(ani.Id, Written with { DeckIds = [], Spy = new SpySettings() });
        Assert.Throws<RoomException>(() => room.Start(ani.Id, [], 1)); // two are not enough
        var lia = room.Join("Lia", Lang.Ru, "c-lia");
        room.Start(ani.Id, StarterContent.Current().Decks, 1);
        string[] all = [ani.Id, arman.Id, lia.Id];
        Assert.Throws<RoomException>(() => room.ActOnSpy(arman.Id, g => g.Begin(room.Now), hostOnly: true));
        foreach (var id in all) room.ActOnSpy(id, g => g.Ready(id, room.Now));

        var spy = all.Single(id => room.ViewFor(id).Spy!.IsSpy);
        var other = all.First(id => id != spy);
        Assert.Null(room.ViewFor(spy).Spy!.Word);
        Assert.NotNull(room.ViewFor(other).Spy!.Word);

        room.ActOnSpy(spy, g => g.Claim(spy, room.Now));
        Assert.Throws<RoomException>(() => room.ActOnSpy(spy, g => g.Judge(spy, true)));
        room.ActOnSpy(other, g => g.Judge(other, true));
        Assert.Equal(RoomStage.Ended, room.Stage);
        Assert.Equal(SpyOutcome.Named, room.ViewFor(ani.Id).Spy!.Outcome);
    }

    [Fact]
    public void Mafia_keeps_roles_secret_and_ends_when_the_last_mafia_player_leaves()
    {
        var (room, ani, arman) = Lobby();
        room.UpdateSettings(ani.Id, Written with { DeckIds = [], Mafia = new MafiaSettings(SpeechSeconds: 45, NightSeconds: 9999) });
        Assert.Throws<RoomException>(() => room.Start(ani.Id, [], 1)); // two are not enough
        List<string> all = [ani.Id, arman.Id, .. Enumerable.Range(0, 4).Select(i => room.Join($"P{i}", Lang.Ru, $"c-{i}").Id)];
        room.Start(ani.Id, [], 1);
        foreach (var id in all) room.ActOnMafia(id, g => g.Ready(id, room.Now));
        Assert.Equal(MafiaStage.Meeting, room.ViewFor(ani.Id).Mafia!.Stage);
        Assert.Equal((45, new MafiaSettings().NightSeconds), (room.ViewFor(ani.Id).Settings.Mafia!.SpeechSeconds, room.ViewFor(ani.Id).Settings.Mafia!.NightSeconds));
        Assert.All(all, id => Assert.Single(room.ViewFor(id).Mafia!.Seats, s => s.Role is not null));

        room.ActOnMafia(ani.Id, g => g.EndMeeting(room.Now));
        Assert.Throws<RoomException>(() => room.ActOnMafia(all[2], g => g.Spoken(room.Now), speakerOrHost: true));
        room.ActOnMafia(ani.Id, g => g.Spoken(room.Now), speakerOrHost: true);

        room.Leave(all.Single(id => room.ViewFor(id).Mafia!.Role == MafiaRole.Don));
        Assert.Equal(RoomStage.Ended, room.Stage);
        Assert.True(room.ViewFor(ani.Id).Mafia!.TownWon);
    }

    [Fact]
    public void Pieces_plays_its_decks_in_a_room_each_phone_with_its_own_pieces_and_language()
    {
        var (room, ani, arman) = Lobby();
        room.UpdateSettings(ani.Id, Written with { DeckIds = [], Pieces = new PieceSettings(1) });
        room.Start(ani.Id, StarterContent.Current().Decks, 1);
        room.ActOnPieces(ani.Id, g => g.Begin(room.Now), hostOnly: true);

        var hers = room.ViewFor(ani.Id).Pieces!.Boards.Single();
        var his = room.ViewFor(arman.Id).Pieces!.Boards.Single();
        Assert.Contains(hers.Question, c => c is >= 'Ա' and <= 'և');
        Assert.Contains(his.Question, char.IsAsciiLetter);
        Assert.Equal(6, hers.Pieces.Length + his.Pieces.Length); // four needed, two that do not matter

        var captain = hers.CaptainId;
        Assert.Throws<RoomException>(() => room.ActOnPieces(captain == ani.Id ? arman.Id : ani.Id, g => g.Answer(captain == ani.Id ? arman.Id : ani.Id, 0, room.Now)));
        room.ActOnPieces(captain, g => g.Answer(captain, 0, room.Now));
        Assert.Throws<RoomException>(() => room.ActOnPieces(arman.Id, g => g.Next(room.Now), hostOnly: true));
        room.ActOnPieces(ani.Id, g => g.Next(room.Now), hostOnly: true);
        Assert.Equal(RoomStage.Ended, room.Stage);
    }

    [Fact]
    public void Defuse_gives_one_phone_the_bomb_and_the_other_the_instructions_and_ends_with_the_last_bomb()
    {
        var (room, ani, arman) = Lobby();
        room.UpdateSettings(ani.Id, Written with { DeckIds = [], Defuse = new DefuseSettings(1) });
        Assert.Equal("defuse", room.Settings.GameId());
        room.Start(ani.Id, [], 1);
        room.ActOnDefuse(ani.Id, g => g.Ready(ani.Id, room.Now));
        room.ActOnDefuse(arman.Id, g => g.Ready(arman.Id, room.Now));

        var views = new[] { room.ViewFor(ani.Id), room.ViewFor(arman.Id) };
        var bomb = views.Single(v => v.Defuse!.HolderId == v.YouId);
        Assert.All(bomb.Defuse!.Puzzles, p => Assert.Empty(p.Manual));
        Assert.All(views.Single(v => v != bomb).Defuse!.Puzzles, p => Assert.Empty(p.Shown));

        var wrong = bomb.Defuse.Puzzles.ToList().FindIndex(p => p.Kind is not DefuseKind.Maze);
        for (var i = 0; i < 3; i++) room.ActOnDefuse(bomb.YouId, g => g.Press(bomb.YouId, wrong, 9999, room.Now.AddSeconds(i)));
        Assert.Equal(RoomStage.Ended, room.Stage);
        Assert.False(Winners.Won(room.ViewFor(ani.Id)));
    }

    [Fact]
    public void Guests_get_new_quiz_questions_in_the_next_game_even_in_another_quiz_game()
    {
        var (room, ani, arman) = Lobby();
        var quiz = new Deck("quiz", ImmutableDictionary<Lang, string>.Empty, [.. Enumerable.Range(1, 40).Select(i => new Card(
            $"q{i}", "quiz", 1, [], Langs.All.ToImmutableDictionary(l => l, l => new CardText($"Question {i}", ["a", "b", "c", "d"]))))]);
        var seen = new HashSet<string>();

        for (var game = 0; game < 6; game++)
        {
            room.UpdateSettings(ani.Id, game % 2 == 0 ? Written with { DeckIds = [], Sabotage = new SabotageSettings(3) } : Written with { DeckIds = [], Map = new MapSettings() });
            room.Start(ani.Id, [quiz], game);
            if (game % 2 == 0) room.ActOnSabotage(ani.Id, g => g.Begin(room.Now), hostOnly: true);
            else
                room.ActOnMap(ani.Id, g =>
                {
                    g.Begin();
                    var team = g.ForPlayer(ani.Id, Lang.En, room.Now).MyTeam == g.TurnTeam ? ani.Id : arman.Id;
                    g.Choose(team, g.Choosable(g.TurnTeam).First(), room.Now);
                }, hostOnly: true);

            // Taken once, when the game is over, and nothing the room has shown before.
            Assert.Null(room.TakePlayedGame());
            room.Act(ani.Id, new EndGame(ani.Id));
            var played = room.TakePlayedGame()!.Value.CardIds;
            Assert.NotEmpty(played);
            Assert.All(played, id => Assert.True(seen.Add(id), $"{id} came back in game {game}"));
            Assert.Null(room.TakePlayedGame());

            room.BackToLobby(ani.Id);
        }
    }

    [Fact]
    public void Only_the_host_can_change_settings_or_start()
    {
        var (room, _, arman) = Lobby();

        Assert.Throws<RoomException>(() => room.UpdateSettings(arman.Id, Written));
        Assert.Throws<RoomException>(() => room.Start(arman.Id, TestDecks.All, 1));
    }

    [Fact]
    public void After_a_game_the_host_takes_the_same_group_back_to_the_lobby()
    {
        var (room, ani, arman) = Lobby();
        var lilit = room.Join("Lilit", Lang.Ru, "c-lilit");
        room.Start(ani.Id, TestDecks.All, 1);
        Assert.Throws<RoomException>(() => room.BackToLobby(ani.Id)); // not before the game is over
        room.Act(ani.Id, new EndGame(ani.Id));
        room.Leave(lilit.Id); // went home from the end screen

        Assert.Throws<RoomException>(() => room.BackToLobby(arman.Id)); // only the host
        room.BackToLobby(ani.Id);

        var view = room.ViewFor(arman.Id);
        Assert.Equal(RoomStage.Lobby, view.Stage);
        Assert.Null(view.Summary);
        Assert.Equal(["Ani", "Arman"], view.Players.Select(p => p.Name));
        Assert.Equal(Written, view.Settings); // the same game is ready again
        // Someone new can join for the next game, and it starts as usual.
        room.Join("Narek", Lang.Hy, "c-narek");
        room.Start(ani.Id, TestDecks.All, 2);
        Assert.Equal(RoomStage.Playing, room.Stage);
        Assert.Equal(3, room.ViewFor(ani.Id).Players.Length);
    }

    [Fact]
    public void A_player_who_only_lost_the_connection_stays_for_the_next_game()
    {
        var (room, ani, arman) = Lobby();
        room.Start(ani.Id, TestDecks.All, 1);
        room.Act(ani.Id, new EndGame(ani.Id));
        room.Disconnect("c-arman");

        room.BackToLobby(ani.Id);

        Assert.Contains(room.ViewFor(ani.Id).Players, p => p.Id == arman.Id && !p.Connected);
        Assert.True(room.Rejoin(arman.Id, arman.Token, "c-arman-2"));
    }

    [Fact]
    public void A_room_plays_closest_wins_with_its_decks()
    {
        var room = new Room("ABCD", new ManualClock());
        var ani = room.Join("Ani", Lang.En, "c-ani");
        var arman = room.Join("Arman", Lang.En, "c-arman");
        var fact = new Card("f", "number", 1, [], ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText("How many legs?", ["8", "Spiders."])));
        var deck = new Deck("closest", ImmutableDictionary<Lang, string>.Empty.Add(Lang.En, "Numbers"), [fact]);
        room.UpdateSettings(ani.Id, new RoomSettings(new GameSettings(), [], Closest: new ClosestSettings(5)));

        room.Start(ani.Id, [deck], 1);
        room.ActOnClosest(ani.Id, g => g.Guess(ani.Id, 8));
        Assert.Throws<RoomException>(() => room.ActOnClosest(arman.Id, g => g.Reveal(), hostOnly: true));
        room.ActOnClosest(arman.Id, g => g.Guess(arman.Id, 6));

        var view = room.ViewFor(arman.Id).Closest!;
        Assert.Equal(ClosestStage.Revealed, view.Stage);
        Assert.Equal(8, view.Reveal!.Answer);
        room.ActOnClosest(arman.Id, g => g.Next());
        Assert.Equal(RoomStage.Ended, room.Stage);
        Assert.Equal(ani.Id, room.ViewFor(ani.Id).Closest!.Scores[0].PlayerId);
    }

    [Fact]
    public void A_game_needs_two_players()
    {
        var room = new Room("ABCD", new ManualClock());
        var ani = room.Join("Ani", Lang.Hy, "c1");

        Assert.Throws<RoomException>(() => room.Start(ani.Id, TestDecks.All, 1));
    }

    [Fact]
    public void Nobody_can_join_once_the_game_has_started()
    {
        var (room, ani, _) = Lobby();
        room.Start(ani.Id, TestDecks.All, 1);

        Assert.Throws<RoomException>(() => room.Join("Lilit", Lang.Ru, "c3"));
    }

    [Fact]
    public void Players_only_act_for_themselves()
    {
        var (room, ani, arman) = Lobby();
        room.Start(ani.Id, TestDecks.All, 1);

        Assert.Throws<RoomException>(() => room.Act(arman.Id, new SubmitAnswer(ani.Id, Answer.FromText("not mine"))));
    }

    [Fact]
    public void Each_view_hides_the_other_answers_until_everyone_has_answered()
    {
        var (room, ani, arman) = Lobby();
        room.Start(ani.Id, TestDecks.All, 1);

        room.Act(ani.Id, new SubmitAnswer(ani.Id, Answer.FromText("secret")));
        var armanView = room.ViewFor(arman.Id).Game!;
        Assert.Empty(armanView.RevealedAnswers);
        Assert.True(armanView.MustAnswer);
        Assert.Equal("secret", room.ViewFor(ani.Id).Game!.MyAnswer!.Text);

        room.Act(arman.Id, new SubmitAnswer(arman.Id, Answer.FromText("mine")));
        Assert.Equal(2, room.ViewFor(arman.Id).Game!.RevealedAnswers.Length);
    }

    [Fact]
    public void Each_player_reads_the_card_in_their_own_language()
    {
        var (room, ani, arman) = Lobby();
        room.Start(ani.Id, TestDecks.All, 1);

        Assert.EndsWith("in hy", room.ViewFor(ani.Id).Game!.Prompt);
        Assert.EndsWith("in en", room.ViewFor(arman.Id).Game!.Prompt);
    }

    [Fact]
    public void A_seat_is_reclaimed_only_with_its_token()
    {
        var (room, ani, _) = Lobby();
        room.Disconnect("c-ani");

        Assert.False(room.Rejoin(ani.Id, "wrong-token", "c-new"));
        Assert.True(room.Rejoin(ani.Id, ani.Token, "c-new"));
        Assert.Contains(room.ViewsForEveryone(), v => v.ConnectionId == "c-new");
    }

    [Fact]
    public void When_the_host_leaves_the_lobby_someone_else_becomes_host()
    {
        var (room, ani, arman) = Lobby();
        room.Leave(ani.Id);

        var view = room.ViewFor(arman.Id);
        Assert.Single(view.Players);
        Assert.True(view.YouAreHost);
    }

    [Fact]
    public void The_host_removes_a_player_from_the_lobby_and_their_phone_hears_it()
    {
        var (room, ani, arman) = Lobby();
        Assert.Throws<RoomException>(() => room.Remove(arman.Id, ani.Id)); // only the host
        Assert.Throws<RoomException>(() => room.Remove(ani.Id, ani.Id));   // not themselves: that's Leave

        Assert.Equal(["c-arman"], room.Remove(ani.Id, arman.Id));
        Assert.Single(room.ViewFor(ani.Id).Players);
        Assert.DoesNotContain(room.ViewsForEveryone(), v => v.ConnectionId == "c-arman");
    }

    [Fact]
    public void Nobody_is_removed_once_the_game_has_started()
    {
        var (room, ani, arman) = Lobby();
        room.Start(ani.Id, TestDecks.All, 1);
        Assert.Throws<RoomException>(() => room.Remove(ani.Id, arman.Id));
    }

    [Fact]
    public void Ending_the_game_gives_everyone_a_summary()
    {
        var (room, ani, arman) = Lobby();
        room.Start(ani.Id, TestDecks.All, 1);
        room.Act(ani.Id, new PassCard(ani.Id));
        room.Act(arman.Id, new EndGame(arman.Id));

        var view = room.ViewFor(ani.Id);
        Assert.Equal(RoomStage.Ended, view.Stage);
        Assert.Equal(1, view.Summary!.Passed);
    }

    [Fact]
    public void Rooms_nobody_uses_are_cleaned_up()
    {
        var clock = new ManualClock();
        var registry = new RoomRegistry(clock);
        var empty = registry.Create();
        var busy = registry.Create();
        busy.Join("Ani", Lang.Hy, "c1");

        clock.Now += TimeSpan.FromHours(3);
        var removed = registry.RemoveIdle(TimeSpan.FromHours(2));

        Assert.Equal(1, removed);
        Assert.Null(registry.Find(empty.Code));
        Assert.NotNull(registry.Find(busy.Code.ToLowerInvariant())); // codes are case-insensitive
    }

    private static Deck Pack(string id, int cards) => new(
        id, ImmutableDictionary<Lang, string>.Empty.Add(Lang.En, id),
        [.. Enumerable.Range(1, cards).Select(i => new Card(
            $"{id}-{i}", "open", 1 + i % 3, [],
            Langs.All.ToImmutableDictionary(l => l, l => new CardText($"{id} {i} in {l.Code()}"))))]);

    private static readonly RoomSettings EveryoneBrings = new(new GameSettings { KindIds = ["finish"], CardCount = 3 }, [], DeckSource.Everyone);

    [Fact]
    public void Everyone_brings_a_deck_and_ten_cards_come_from_each()
    {
        var (room, ani, arman) = Lobby();
        room.UpdateSettings(ani.Id, EveryoneBrings);
        room.BringDeck(ani.Id, "party");
        room.BringDeck(arman.Id, "deep");

        Assert.Equal("deep", room.ViewFor(ani.Id).Players.Single(p => p.Id == arman.Id).DeckId);

        room.Start(ani.Id, [Pack("party", 30), Pack("deep", 30), Pack("unused", 30)], 5);
        var game = room.ViewFor(ani.Id).Game!;

        // Every card type and depth counts, whatever the settings said: 10 from each of the two decks.
        Assert.Equal(20, game.CardCount);
        Assert.Equal("open", game.KindId);
        Assert.DoesNotContain("unused", game.Prompt);
    }

    [Fact]
    public void Everyone_brings_needs_at_least_one_deck_and_only_in_the_lobby()
    {
        var (room, ani, arman) = Lobby();
        room.UpdateSettings(ani.Id, EveryoneBrings);

        Assert.Throws<RoomException>(() => room.Start(ani.Id, [Pack("party", 30)], 5));

        room.BringDeck(arman.Id, "party");
        room.Start(ani.Id, [Pack("party", 30)], 5);

        Assert.Equal(10, room.ViewFor(ani.Id).Game!.CardCount);
        Assert.Throws<RoomException>(() => room.BringDeck(ani.Id, "party"));
    }

    private static (Room Room, RoomMember Ani, RoomMember Arman) TopicsLobby()
    {
        var room = new Room("TOPS", new ManualClock());
        room.UseTopics(TestTopics.All, 1);
        var ani = room.Join("Ani", Lang.Hy, "c-ani");
        var arman = room.Join("Arman", Lang.En, "c-arman");
        room.UpdateSettings(ani.Id, new RoomSettings(new GameSettings(), [], DeckSource.Topics));
        return (room, ani, arman);
    }

    [Fact]
    public void Topic_picks_come_from_your_own_offer_and_stay_private()
    {
        var (room, ani, arman) = TopicsLobby();
        var offer = room.ViewFor(ani.Id).Topics!.Offer;

        Assert.Equal(10, offer.Length);
        Assert.StartsWith("Topic", offer[0].Name);
        Assert.EndsWith("in hy", offer[0].Name);
        Assert.Throws<RoomException>(() => room.PickTopics(ani.Id, offer.Take(4).Select(o => o.Code)));

        var notOffered = TestTopics.All.Select(t => t.Code).Except(offer.Select(o => o.Code)).First();
        Assert.Throws<RoomException>(() => room.PickTopics(ani.Id, [notOffered]));

        room.PickTopics(ani.Id, [offer[0].Code, offer[1].Code]);
        Assert.Equal(2, room.ViewFor(ani.Id).Topics!.Picked.Length);
        Assert.Empty(room.ViewFor(arman.Id).Topics!.Picked);
        Assert.True(room.ViewFor(arman.Id).Players.Single(p => p.Id == ani.Id).PickedTopics);
    }

    [Fact]
    public void Writing_waits_between_the_lobby_and_play()
    {
        var (room, ani, arman) = TopicsLobby();
        Assert.Throws<RoomException>(() => room.BeginWriting(ani.Id)); // nobody picked yet

        var code = room.ViewFor(arman.Id).Topics!.Offer[0].Code;
        room.PickTopics(arman.Id, [code]);
        Assert.Throws<RoomException>(() => room.BeginWriting(arman.Id)); // only the host

        var (topics, languages, players, depths) = room.BeginWriting(ani.Id);
        Assert.Empty(depths); // nothing chosen: the usual mix
        Assert.Equal([code], topics.Select(t => t.Code).ToArray());
        Assert.Equal([Lang.En, Lang.Hy], languages.Order().ToArray());
        Assert.Equal(2, players);
        Assert.Equal(RoomStage.Writing, room.Stage);
        Assert.Throws<RoomException>(() => room.Join("Late", Lang.Ru, "c-late"));

        room.FinishWriting(TestDecks.Deck, fromLibrary: false, seed: 1);
        Assert.Equal(RoomStage.Playing, room.Stage);
        Assert.Equal(10, room.ViewFor(ani.Id).Game!.CardCount);
        Assert.False(room.ViewFor(ani.Id).LibraryCards);
    }

    [Fact]
    public void Writing_can_be_cancelled_back_to_the_lobby()
    {
        var (room, ani, arman) = TopicsLobby();
        room.PickTopics(arman.Id, [room.ViewFor(arman.Id).Topics!.Offer[0].Code]);
        room.BeginWriting(ani.Id);

        room.CancelWriting();

        Assert.Equal(RoomStage.Lobby, room.Stage);
    }

    [Fact]
    public void Chosen_depths_reach_the_writer_and_all_three_means_the_mix()
    {
        var (room, ani, arman) = TopicsLobby();
        room.PickTopics(arman.Id, [room.ViewFor(arman.Id).Topics!.Offer[0].Code]);

        room.UpdateSettings(ani.Id, new RoomSettings(new GameSettings(), [], DeckSource.Topics, [3, 1, 7]));
        Assert.Equal([1, 3], room.BeginWriting(ani.Id).Depths.ToArray()); // 7 is ignored
        room.CancelWriting();

        room.UpdateSettings(ani.Id, new RoomSettings(new GameSettings(), [], DeckSource.Topics, [1, 2, 3]));
        Assert.Empty(room.BeginWriting(ani.Id).Depths);
    }
}
