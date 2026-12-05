using System.Collections.Immutable;

namespace Mingle.Engine.Tests;

public class CodeTests
{
    private static readonly Player[] Two = [new("a", "Ani", Lang.En), new("b", "Arman", Lang.En)];

    private static Card Q(string id, string kind) => new(id, kind, 1, [],
        ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText("What would {@} pick?", ["w", "x", "y", "z"])));

    private static CodeGame Started(string kind = "codepick")
    {
        var game = new CodeGame(Two, [Q("q1", kind), Q("q2", kind)], seed: 1);
        game.SetCode("a", "123456");
        game.SetCode("b", "907912");
        return game;
    }

    private static CodeMove Guess(string g, params CodeReward[] r) => new(g, null, [.. r]);

    [Fact]
    public void Both_set_codes_then_a_question_about_the_other_names_them()
    {
        var game = new CodeGame(Two, [Q("q1", "codepick")], seed: 1);
        Assert.Throws<CodeRuleException>(() => game.SetCode("a", "12345"));
        game.SetCode("a", "112233"); // repeats are fine
        Assert.Equal(CodeStage.Setting, game.Stage);
        game.SetCode("b", "000000");
        Assert.Equal(CodeStage.Answering, game.Stage);
        var view = game.ForPlayer("a", Lang.En);
        Assert.Equal("What would Arman pick?", view.Question!.Text);
        Assert.Equal("What would Ani pick?", view.Question.AboutMe);
        Assert.Equal("••••••", view.Theirs);
    }

    [Fact]
    public void A_guess_tells_how_many_digits_are_in_the_code_and_a_right_answer_buys_more()
    {
        var game = Started();
        game.Answer("a", [2], [1]); // Ani's own answer 2; she guesses Arman picked 1
        game.Answer("b", [1], [0]); // Arman picked 1 (Ani is right); he guesses 0 (wrong: Ani picked 2)
        Assert.Equal(CodeStage.Moving, game.Stage);
        Assert.Equal(1, game.ForPlayer("a", Lang.En).Answers!.Rewards);
        Assert.Throws<CodeRuleException>(() => game.Move("b", Guess("111111", CodeReward.Count))); // he earned nothing

        game.Move("a", Guess("917000", CodeReward.Count)); // vs 907912: 9,1,7,0 are in it; 9 and 7 in place
        game.Move("b", new CodeMove(null, 4, []));          // is there a 4 in 123456?
        var a = game.ForPlayer("a", Lang.En).History[0];
        Assert.Equal(4, a.Matches);
        Assert.Equal(2, a.Exact);
        Assert.True(game.ForPlayer("b", Lang.En).History[0].Has);
        Assert.Equal(CodeStage.Results, game.Stage);
    }

    [Fact]
    public void A_shield_hides_one_digit_from_the_other_move()
    {
        var game = Started();
        game.Answer("a", [0], [0]);
        game.Answer("b", [0], [0]); // both right
        game.Move("a", new CodeMove(null, 1, [CodeReward.Shield], Shield: 0)); // Ani hides her 1 (place 0)
        game.Move("b", new CodeMove(null, 1, []));                             // Arman checks for a 1
        Assert.False(game.ForPlayer("b", Lang.En).History[0].Has);
        Assert.True(game.ForPlayer("b", Lang.En).History[0].Shielded);
    }

    [Fact]
    public void An_exact_order_buys_two_rewards_and_one_swap_off_buys_one()
    {
        var game = Started("coderank");
        game.Answer("a", [0, 1, 2, 3], [3, 2, 1, 0]);
        game.Answer("b", [3, 2, 0, 1], [0, 1, 2, 3]); // Ani is one swap off; Arman exactly right
        Assert.Equal(1, game.ForPlayer("a", Lang.En).Answers!.Rewards);
        Assert.Equal(2, game.ForPlayer("b", Lang.En).Answers!.Rewards);
    }

    [Fact]
    public void A_wrong_answer_on_a_stakes_round_lets_the_other_change_two_unlocked_digits()
    {
        var game = Started();
        for (var round = 1; round < CodeGame.StakesEvery; round++)
        {
            game.Answer("a", [0], [0]);
            game.Answer("b", [0], [0]);
            game.Move("a", new CodeMove(null, 9, [], Lock: round == 1 ? 1 : null)); // Ani locks place 1 of Arman's code
            game.Move("b", new CodeMove(null, 9, []));
            game.Next("a");
            game.Next("b");
        }
        Assert.True(game.Stakes);
        game.Answer("a", [0], [3]); // Ani guesses wrong
        game.Answer("b", [0], [0]);
        Assert.True(game.ForPlayer("b", Lang.En).MayChange);
        Assert.False(game.ForPlayer("a", Lang.En).MayChange);
        Assert.Throws<CodeRuleException>(() => game.Move("b", new CodeMove(null, 1, [], NewCode: "917912"))); // place 1 is locked
        Assert.Throws<CodeRuleException>(() => game.Move("b", new CodeMove(null, 1, [], NewCode: "807923"))); // three places
        game.Move("b", new CodeMove(null, 1, [], NewCode: "902917")); // a swap of the last and fourth digits
        game.Move("a", Guess("902917"));
        Assert.Equal(CodeStage.Ended, game.Stage);
        Assert.Equal("a", Assert.Single(game.ForPlayer("b", Lang.En).WinnerIds));
        Assert.True(game.ForPlayer("a", Lang.En).History[0].Changed);
    }

    [Fact]
    public void Clues_come_every_second_round_and_sudden_death_opens_a_digit_each_round()
    {
        var game = Started();
        for (var round = 1; round < CodeGame.SuddenDeathFrom; round++)
        {
            game.Answer("a", [0], [1]);
            game.Answer("b", [0], [1]);
            game.Move("a", Guess("000000"));
            game.Move("b", Guess("000000"));
            Assert.Equal(round % CodeGame.ClueEvery == 0, game.ForPlayer("a", Lang.En).History[0].Clue is not null);
            game.Next("a");
            game.Next("b");
        }
        Assert.True(game.SuddenDeath);
        game.Answer("a", [0], [1]);
        game.Answer("b", [0], [1]);
        game.Move("a", Guess("000000"));
        game.Move("b", Guess("000000"));
        var view = game.ForPlayer("a", Lang.En);
        Assert.Equal(1, view.Theirs.Count(c => c != '•'));
        Assert.Single(game.ForPlayer("b", Lang.En).MineKnown);
    }
}
