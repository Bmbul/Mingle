using System.Collections.Immutable;
using Mingle.DAL.Content;

namespace Mingle.Engine.Tests;

public class PieceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 20, 0, 0, TimeSpan.Zero);

    private static readonly Card[] Cards = [.. StarterContent.Current().Decks.Where(d => d.Style == DeckStyle.Pieces).SelectMany(d => d.Cards)];
    private static readonly Card[] Messages = [.. Cards.Where(c => c.Kind == CardKinds.TornMessage)];

    private static Player[] People(int n) => [.. Enumerable.Range(0, n).Select(i => new Player($"p{i}", $"P{i}", Lang.En))];

    private static PieceGame Started(int players = 4, int rounds = 4, int seed = 7, CardFreshness? fresh = null)
    {
        var game = new PieceGame(People(players), Cards, new PieceSettings(rounds), seed, fresh);
        game.Begin(Now);
        return game;
    }

    private static PieceView View(PieceGame g, string id = "p0", DateTimeOffset? at = null) => g.ForPlayer(id, Lang.En, at ?? Now);

    private static PieceBoard Board(PieceGame g, string id) => View(g, id).Boards.Single();

    /// <summary>The right option of a team's board, which nobody sees before the reveal: found by looking in a copy of the game.</summary>
    private static int Correct(int players, int rounds, int seed, int round, int team)
    {
        var copy = Started(players, rounds, seed);
        while (true)
        {
            copy.TimeUp(Now.AddSeconds(PieceGame.RoundSeconds * copy.Round));
            if (copy.Round == round) return View(copy).Boards.Single(b => b.Team == team).Correct!.Value;
            copy.Next(Now.AddSeconds(PieceGame.RoundSeconds * copy.Round));
        }
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 1)]
    [InlineData(4, 2)]
    [InlineData(7, 2)]
    public void Two_or_three_players_are_one_team_and_more_are_two(int players, int teams) =>
        Assert.Equal(teams, View(Started(players)).Teams.Length);

    [Fact]
    public void Nobody_can_be_left_to_play_alone()
    {
        var game = new PieceGame(People(5), Cards, new PieceSettings(), seed: 1);
        Assert.Throws<PieceRuleException>(() => game.Shuffle(3));
        game.Shuffle(1);
        Assert.Equal(5, View(game).Teams.Single().PlayerIds.Length);
        Assert.Throws<PieceRuleException>(() => new PieceGame(People(1), Cards, new PieceSettings(), seed: 1));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(7)]
    [InlineData(10)]
    public void A_team_holds_every_piece_between_them_and_nobody_is_empty_handed(int players)
    {
        var game = Started(players, rounds: 4);
        for (var round = 1; round <= 4; round++)
        {
            var at = Now.AddSeconds(PieceGame.RoundSeconds * round);
            var hands = View(game).Teams.Select(t => t.PlayerIds.Select(id => Board(game, id).Pieces).ToList()).ToList();
            Assert.All(hands.SelectMany(h => h), hand => Assert.NotEmpty(hand));
            game.TimeUp(at);
            foreach (var board in View(game).Boards)
            {
                Assert.Equal(board.Pieces.Order(), hands[board.Team].SelectMany(h => h).Distinct().Order());
                // The second half of the game has pieces that do not matter.
                Assert.Equal(round > 2, board.Pieces.Length > board.Needed);
            }
            game.Next(at);
        }
        Assert.Equal(PieceStage.Ended, game.Stage);
    }

    [Fact]
    public void While_talking_a_player_sees_only_their_own_teams_puzzle_and_no_answer()
    {
        var game = Started();
        var view = View(game);
        var board = Assert.Single(view.Boards);
        Assert.Equal(view.MyTeam, board.Team);
        Assert.Null(board.Correct);
        Assert.Null(board.Needed);
        Assert.Equal(2, board.Pieces.Length);
        Assert.Empty(View(game, "stranger").Boards);
    }

    [Fact]
    public void The_captain_answers_once_and_faster_is_worth_more()
    {
        var game = Started();
        var boards = View(game).Teams.Select(t => Board(game, t.PlayerIds[0])).ToList();
        var mate = View(game).Teams[0].PlayerIds.Single(id => id != boards[0].CaptainId);
        Assert.Throws<PieceRuleException>(() => game.Answer(mate, 0, Now));

        game.Answer(boards[0].CaptainId, Correct(4, 4, 7, 1, 0), Now);
        Assert.Throws<PieceRuleException>(() => game.Answer(boards[0].CaptainId, 0, Now));
        Assert.Equal(PieceStage.Talking, game.Stage);
        Assert.Equal([0], View(game).AnsweredTeams.ToArray());

        game.Answer(boards[1].CaptainId, Correct(4, 4, 7, 1, 1), Now.AddSeconds(PieceGame.RoundSeconds / 2));
        var view = View(game);
        Assert.Equal(PieceStage.Result, view.Stage);
        Assert.Equal([150, 125], view.Boards.Select(b => b.Gain).ToArray());
        Assert.Equal([150, 125], view.Teams.Select(t => t.Points).ToArray());
        Assert.Equal([1, 1], view.Solved.ToArray());
    }

    [Fact]
    public void A_wrong_answer_earns_nothing_and_the_next_captain_is_someone_else()
    {
        var game = Started(players: 2);
        var first = Board(game, "p0").CaptainId;
        game.Answer(first, (Correct(2, 4, 7, 1, 0) + 1) % 4, Now);
        Assert.Equal(0, View(game).Teams[0].Points);
        game.Next(Now);
        Assert.NotEqual(first, Board(game, "p0").CaptainId);
    }

    [Fact]
    public void In_the_last_seconds_anyone_on_the_team_can_answer_until_time_is_up()
    {
        var game = Started(players: 2);
        var mate = Board(game, "p0").CaptainId == "p0" ? "p1" : "p0";
        game.TimeUp(Now.AddSeconds(PieceGame.RoundSeconds - 1)); // too early: nothing happens
        Assert.Equal(PieceStage.Talking, game.Stage);
        Assert.Throws<PieceRuleException>(() => game.Answer(mate, 0, Now.AddSeconds(PieceGame.RoundSeconds)));
        game.Answer(mate, 0, Now.AddSeconds(PieceGame.RoundSeconds - PieceGame.AnyoneSeconds));
        Assert.Equal(PieceStage.Result, game.Stage);
    }

    [Fact]
    public void The_most_points_win_and_a_tie_has_two_winners()
    {
        var game = Started(rounds: 1);
        game.Answer(Board(game, View(game).Teams[1].PlayerIds[0]).CaptainId, Correct(4, 1, 7, 1, 1), Now);
        game.TimeUp(Now.AddSeconds(PieceGame.RoundSeconds));
        game.Next(Now);
        Assert.Equal([1], View(game).WinnerTeams.ToArray());

        var tie = Started(rounds: 1);
        tie.End();
        Assert.Equal([0, 1], View(tie).WinnerTeams.ToArray());
    }

    [Fact]
    public void Messages_the_table_has_seen_come_last()
    {
        var seen = Messages.Skip(2).ToDictionary(m => m.Id, _ => new CardSeen(1, Now));
        var game = Started(rounds: 2, fresh: new CardFreshness(seen));
        game.TimeUp(Now.AddSeconds(PieceGame.RoundSeconds));
        game.Next(Now);
        Assert.Equal(Messages.Take(2).Select(m => m.Id), game.PlayedCardIds.Order());
    }

    [Fact]
    public void Every_message_is_whole_in_every_language()
    {
        Assert.Equal(40, Messages.Length);
        Assert.All(Messages, m => Assert.All(Langs.All, lang =>
        {
            var text = m.Texts[lang];
            Assert.False(string.IsNullOrEmpty(text.Text), m.Id);
            Assert.Equal(m.Kind.Extras, text.Options.Length);
            Assert.Equal(4, text.Options[..4].Distinct().Count());
            Assert.Equal(PieceGame.MessageParts + 1, text.Options[4..].Distinct().Count());
            Assert.All(text.Options, s => Assert.NotEmpty(s));
            Assert.All(text.Options, s => Assert.DoesNotMatch(@"\d \d{3}\b", s)); // no number split over two lines
            // The language lines are in the right order.
            var script = text.Text.First(char.IsLetter);
            Assert.Equal(lang, script is >= 'Ա' and <= 'և' ? Lang.Hy : script is >= 'А' and <= 'я' or 'Ё' ? Lang.Ru : Lang.En);
        }));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void Who_did_it_clears_everyone_but_one_and_needs_every_piece(int traits)
    {
        for (var seed = 0; seed < 300; seed++)
        {
            var puzzle = WhoDidIt.Make(new Random(seed), traits, [.. Cards.Where(c => c.Kind == CardKinds.WhoClue)], [.. Cards.Where(c => c.Kind == CardKinds.WhoCase)]);
            Assert.Equal(traits * 2, puzzle.Needed);
            var text = puzzle.TextFor(Lang.En);
            var needed = text.Pieces[..puzzle.Needed];
            Assert.Equal(puzzle.Needed + 2, text.Pieces.Distinct().Count());
            Assert.Equal(4, text.Options.Distinct().Count());
            // Every other suspect is cleared by exactly one fact, so losing a fact or its clue leaves two suspects.
            Assert.DoesNotContain(needed, p => p.Contains(text.Options[0]));
            Assert.All(text.Options.Skip(1), name => Assert.Single(needed, p => p.Contains(name)));
            Assert.Equal(traits, needed.Count(p => text.Options.Any(p.Contains)));
            Assert.All(puzzle.Texts.Values, t => Assert.All(t.Pieces, p => Assert.DoesNotContain("{", p)));
            Assert.All(puzzle.Texts.Values, t => Assert.Equal(puzzle.Needed + 2, t.Pieces.Length));
        }
    }

    [Fact]
    public void One_kind_of_deck_is_enough_and_no_puzzles_is_an_error()
    {
        PieceKind[] Rounds(IEnumerable<Card> cards)
        {
            var game = new PieceGame(People(2), cards, new PieceSettings(2), seed: 1);
            game.Begin(Now);
            var first = Board(game, "p0").Kind;
            game.TimeUp(Now.AddSeconds(PieceGame.RoundSeconds));
            game.Next(Now);
            return [first, Board(game, "p0").Kind];
        }
        Assert.Equal([PieceKind.WhoDidIt, PieceKind.Torn], Rounds(Cards));
        Assert.Equal([PieceKind.Torn, PieceKind.Torn], Rounds(Messages));
        Assert.Equal([PieceKind.WhoDidIt, PieceKind.WhoDidIt], Rounds(Cards.Except(Messages)));
        Assert.Throws<PieceRuleException>(() => Rounds(Cards.Where(c => c.Kind == CardKinds.WhoClue)));
    }
}
