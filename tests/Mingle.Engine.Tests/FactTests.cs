using static Mingle.Engine.Tests.TestData;

namespace Mingle.Engine.Tests;

public class FactTests
{
    private static readonly Player[] Three = [new("a", "Ani", Lang.Hy), new("b", "Bob", Lang.En), new("c", "Cat", Lang.Ru)];

    private static Card[] Prompts(int count) => [.. Enumerable.Range(1, count).Select(i => Card($"f{i}", CardKinds.FactPrompt))];

    private static FactGame OneTruth(bool votes = true) => new(Three, new FactSettings(FactGameKind.OneTruth), Prompts(5), seed: 7, votes);

    private static void WriteAll(FactGame game)
    {
        foreach (var p in Three) game.Write(p.Id, [$"{p.Id} true", $"{p.Id} lie 1", $"{p.Id} lie 2"], marked: 0);
    }

    [Fact]
    public void One_truth_starts_once_everyone_has_written_and_keeps_the_answer_secret()
    {
        var game = OneTruth();
        game.Write("a", ["1", "2", "3"], 1);
        Assert.Equal(FactStage.Writing, game.Stage);
        Assert.True(game.ForPlayer("a", Lang.En).YouWrote);
        Assert.False(game.ForPlayer("b", Lang.En).YouWrote);

        game.Write("b", ["1", "2", "3"], 0);
        game.Write("c", ["1", "2", "3"], 2);
        Assert.Equal(FactStage.Showing, game.Stage);
        Assert.Equal(3, game.Items.Count);

        var view = game.ForPlayer("a", Lang.En).Item!;
        Assert.NotNull(view.AuthorId); // the spotlight player is named
        Assert.Null(view.Answer);
        Assert.Empty(view.Votes);
    }

    [Fact]
    public void Each_player_gets_a_different_prompt_and_can_pick_another_from_the_menu()
    {
        var game = OneTruth();
        var prompts = Three.Select(p => game.PromptsFor(p.Id).Single()).ToList();
        Assert.Equal(3, prompts.Distinct().Count());

        var menu = game.TopicMenu(Lang.En);
        Assert.Equal(FactGame.AnyTopic, menu[^1].Id);
        Assert.Null(menu[^1].Text);
        Assert.Equal(menu.Length, menu.Select(m => m.Id).Distinct().Count());
        // The menu offers topics nobody was handed first.
        Assert.DoesNotContain(menu.Take(2), m => prompts.Contains(m.Id));

        game.ChoosePrompt("a", 0, menu[0].Id, isHost: false);
        Assert.Equal(menu[0].Id, game.PromptsFor("a").Single());
        Assert.Equal(prompts[1], game.PromptsFor("b").Single()); // only mine changed
        game.ChoosePrompt("a", 0, FactGame.AnyTopic, isHost: false);
        Assert.Null(game.PromptText(game.PromptsFor("a").Single(), Lang.En));
        Assert.Throws<FactRuleException>(() => game.ChoosePrompt("a", 0, "made-up", isHost: false));
        Assert.Throws<FactRuleException>(() => game.ChoosePrompt("a", 1, menu[0].Id, isHost: false));

        game.Write("a", ["x", "y", "z"], 0);
        Assert.False(game.CanChooseTopic("a", isHost: false));
        Assert.Throws<FactRuleException>(() => game.ChoosePrompt("a", 0, menu[0].Id, isHost: false));
    }

    [Fact]
    public void Whose_fact_topics_are_the_hosts_to_change_for_everyone_until_someone_writes()
    {
        var game = new FactGame(Three, new FactSettings(FactGameKind.WhoseFact, FactsEach: 2), Prompts(15), seed: 3);
        var topic = game.TopicMenu(Lang.En)[0].Id;
        Assert.False(game.ForPlayer("b", Lang.En).CanChooseTopic);
        Assert.Empty(game.ForPlayer("b", Lang.En).TopicMenu);
        Assert.Throws<FactRuleException>(() => game.ChoosePrompt("b", 1, topic, isHost: false));

        Assert.True(game.ForPlayer("a", Lang.En, isHost: true).CanChooseTopic);
        game.ChoosePrompt("a", 1, topic, isHost: true);
        Assert.All(Three, p => Assert.Equal(topic, game.PromptsFor(p.Id)[1]));

        game.Write("b", ["b-1", "b-2"]);
        Assert.False(game.CanChooseTopic("a", isHost: true));
        Assert.Throws<FactRuleException>(() => game.ChoosePrompt("a", 0, topic, isHost: true));
    }

    [Fact]
    public void Right_votes_score_for_the_voter_and_wrong_votes_for_the_author()
    {
        var game = OneTruth();
        WriteAll(game);
        var item = game.Current!;
        var right = item.Marked.ToString();
        var wrong = ((item.Marked + 1) % 3).ToString();
        var voters = game.VotersFor(item);
        Assert.DoesNotContain(item.AuthorId, voters);
        Assert.Throws<FactRuleException>(() => game.Vote(item.AuthorId, right));

        game.Vote(voters[0], right);
        Assert.Equal(FactStage.Showing, game.Stage);
        game.Vote(voters[1], wrong);
        Assert.Equal(FactStage.Revealed, game.Stage);

        var scores = game.Scores().ToDictionary(s => s.PlayerId);
        Assert.Equal(1, scores[voters[0]].RightGuesses);
        Assert.Equal(1, scores[item.AuthorId].Fooled);
        Assert.Equal(0, scores[voters[1]].Points);
        Assert.Equal(1, scores[item.AuthorId].Round); // fooled one voter with this fact
        Assert.Equal(0, scores[voters[1]].Round);
        // The texts were shuffled, but the marked one is still the true fact.
        Assert.EndsWith("true", item.Texts[item.Marked]);
    }

    [Fact]
    public void On_one_phone_nobody_votes_and_the_group_reveals()
    {
        var game = OneTruth(votes: false);
        WriteAll(game);
        Assert.Throws<FactRuleException>(() => game.Vote("a", "0"));
        game.Reveal();
        Assert.NotNull(game.ForPlayer("a", Lang.En).Item!.Answer);
        game.Next();
        game.Next(); // skipping the reveal is fine at the table
        game.Next();
        Assert.Equal(FactStage.Ended, game.Stage);
    }

    [Fact]
    public void Whose_fact_hides_the_author_until_the_reveal()
    {
        var game = new FactGame(Three, new FactSettings(FactGameKind.WhoseFact, FactsEach: 2), Prompts(5), seed: 3);
        // Everyone writes to the same prompts.
        Assert.Single(Three.Select(p => string.Join(",", game.PromptsFor(p.Id))).Distinct());
        foreach (var p in Three) game.Write(p.Id, [$"{p.Id}-1", $"{p.Id}-2"]);
        Assert.Equal(6, game.Items.Count);
        // No author twice in a row.
        Assert.All(game.Items.Zip(game.Items.Skip(1)), pair => Assert.NotEqual(pair.First.AuthorId, pair.Second.AuthorId));

        var item = game.Current!;
        Assert.Null(game.ForPlayer("a", Lang.En).Item!.AuthorId);
        Assert.True(game.ForPlayer(item.AuthorId, Lang.En).Item!.YouWrote);

        // Everyone votes, the author bluffs; nobody may pick themselves.
        Assert.Throws<FactRuleException>(() => game.Vote("a", "a"));
        foreach (var p in Three) game.Vote(p.Id, p.Id == item.AuthorId ? Three.First(o => o.Id != p.Id).Id : item.AuthorId);
        Assert.Equal(FactStage.Revealed, game.Stage);
        Assert.Equal(item.AuthorId, game.ForPlayer("a", Lang.En).Item!.AuthorId);

        var scores = game.Scores().ToDictionary(s => s.PlayerId);
        Assert.Equal(0, scores[item.AuthorId].Points); // the bluff scores nothing, and nobody was fooled
        Assert.All(Three.Where(p => p.Id != item.AuthorId), p => Assert.Equal(1, scores[p.Id].RightGuesses));
    }

    [Fact]
    public void Whose_fact_can_keep_every_author_for_the_end()
    {
        var game = new FactGame(Three, new FactSettings(FactGameKind.WhoseFact, RevealEachFact: false), Prompts(2), seed: 1);
        foreach (var p in Three) game.Write(p.Id, [$"{p.Id} fact"]);

        var first = game.Current!;
        foreach (var p in Three) game.Vote(p.Id, Three.First(o => o.Id != p.Id && o.Id != first.AuthorId)?.Id ?? first.AuthorId);
        // Straight on to the next fact, nothing given away.
        Assert.Equal(FactStage.Showing, game.Stage);
        Assert.Equal(1, game.Index);
        Assert.Empty(game.ForPlayer("a", Lang.En).Scores);

        game.End();
        var end = game.ForPlayer("a", Lang.En);
        Assert.Single(end.Recap); // only the fact that came up before the game ended
        Assert.NotEmpty(end.Scores);
    }

    [Fact]
    public void The_host_can_start_without_someone_who_never_wrote()
    {
        var game = OneTruth();
        Assert.Throws<FactRuleException>(game.Begin);
        game.Write("a", ["1", "2", "3"], 0);
        game.Write("b", ["1", "2", "3"], 0);
        game.Begin();
        Assert.Equal(2, game.Items.Count);
        Assert.Throws<FactRuleException>(() => game.Write("c", ["1", "2", "3"], 0));
    }

    [Fact]
    public void Facts_must_be_written_in_full()
    {
        var game = OneTruth();
        Assert.Throws<FactRuleException>(() => game.Write("a", ["1", "", "3"], 0));
        Assert.Throws<FactRuleException>(() => game.Write("a", ["1", "2"], 0));
        Assert.Throws<FactRuleException>(() => game.Write("a", ["1", "2", "3"], 3));
        Assert.Throws<FactRuleException>(() => game.Write("a", ["1", "2", new string('x', FactGame.MaxFactLength + 1)], 0));
    }

    [Fact]
    public void True_or_false_names_the_author_and_scores_like_the_others()
    {
        var game = new FactGame(Three, new FactSettings(FactGameKind.TrueOrFalse, FactsEach: 2), Prompts(8), seed: 5);
        // Everyone has their own two prompts.
        Assert.All(Three, p => Assert.Equal(2, game.PromptsFor(p.Id).Length));
        Assert.Throws<FactRuleException>(() => game.Write("a", ["x", "y"], 4)); // a bit for a third fact
        // Bit 0: first fact true; second made up.
        foreach (var p in Three) game.Write(p.Id, [$"{p.Id} true", $"{p.Id} made up"], 0b01);
        Assert.Equal(6, game.Items.Count);
        Assert.All(game.Items, item => Assert.Equal(item.Texts[0].EndsWith("true") ? 1 : 0, item.Marked));

        var current = game.Current!;
        Assert.Equal(current.AuthorId, game.ForPlayer("a", Lang.En).Item!.AuthorId);
        var voters = game.VotersFor(current);
        Assert.DoesNotContain(current.AuthorId, voters);
        Assert.Throws<FactRuleException>(() => game.Vote(voters[0], "maybe"));
        var answer = current.Answer(FactGameKind.TrueOrFalse);
        game.Vote(voters[0], answer);
        game.Vote(voters[1], answer == FactItem.True ? FactItem.False : FactItem.True);
        Assert.Equal(FactStage.Revealed, game.Stage);
        var scores = game.Scores().ToDictionary(s => s.PlayerId);
        Assert.Equal(1, scores[voters[0]].RightGuesses);
        Assert.Equal(1, scores[current.AuthorId].Fooled);
        Assert.NotEmpty(game.ForPlayer("a", Lang.En).Scores);
    }

    [Fact]
    public void True_or_false_picks_a_topic_for_each_fact()
    {
        var game = new FactGame(Three, new FactSettings(FactGameKind.TrueOrFalse, FactsEach: 2), Prompts(16), seed: 2);
        var view = game.ForPlayer("a", Lang.En);
        Assert.True(view.CanChooseTopic);
        Assert.Equal(FactGame.TopicChoices + 1, view.TopicMenu.Length);
        var first = game.PromptsFor("a")[0];
        game.ChoosePrompt("a", 1, view.TopicMenu[3].Id, isHost: false);
        Assert.Equal([first, view.TopicMenu[3].Id], game.PromptsFor("a").ToArray());

        game.Write("a", ["one", "two"], 0b01);
        Assert.Contains(game.PlayedCardIds, id => id == view.TopicMenu[3].Id); // counts as played, for freshness
    }
}

public class PlayerSlotTests
{
    [Theory]
    [InlineData("Ի՞նչ է {@ը} սովորաբար պատվիրում սրճարանում։", "Անի", "Ի՞նչ է Անին սովորաբար պատվիրում սրճարանում։")]
    [InlineData("Ի՞նչ է {@ը} սովորաբար պատվիրում սրճարանում։", "Արամ", "Ի՞նչ է Արամը սովորաբար պատվիրում սրճարանում։")]
    [InlineData("Ո՞րն է {@ի} պատկերասրահի վերջին լուսանկարը։", "Անի", "Ո՞րն է Անիի պատկերասրահի վերջին լուսանկարը։")]
    [InlineData("Ո՞րն է {@ի} պատկերասրահի վերջին լուսանկարը։", "Ani", "Ո՞րն է Ani-ի պատկերասրահի վերջին լուսանկարը։")]
    [InlineData("Ի՞նչ է {@ը} անում առաջինը։", "Գոռ", "Ի՞նչ է Գոռն անում առաջինը։")]
    public void Armenian_names_get_their_endings(string text, string name, string expected) =>
        Assert.Equal(expected, PlayerSlot.Fill(text, Lang.Hy, name));

    [Fact]
    public void Other_languages_just_take_the_name()
    {
        Assert.Equal("What does Ani usually order at a café?", PlayerSlot.Fill("What does {@} usually order at a café?", Lang.En, "Ani"));
        Assert.Equal("Что Аня обычно заказывает в кафе?", PlayerSlot.Fill("Что {@} обычно заказывает в кафе?", Lang.Ru, "Аня"));
    }
}
