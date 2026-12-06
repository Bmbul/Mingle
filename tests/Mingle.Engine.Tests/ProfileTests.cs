namespace Mingle.Engine.Tests;

public class ProfileTests
{
    [Fact]
    public void Only_known_answers_are_kept_and_one_where_one_is_asked()
    {
        var clean = ProfileQuestions.Clean(new Dictionary<string, List<string>>
        {
            ["age"] = ["25-34", "35-44"],        // one only
            ["hobbies"] = ["music", "travel", "hacking"],
            ["shoe-size"] = ["42"],               // no such question
            ["city"] = ["mars"],                  // no such answer
        });
        Assert.Equal(["25-34"], clean["age"]);
        Assert.Equal(["music", "travel"], clean["hobbies"]);
        Assert.Equal(2, clean.Count);
        Assert.Equal("age 25-34; hobbies music, travel", ProfileQuestions.Describe(clean));
    }

    [Fact]
    public void The_account_is_a_quarter_and_every_answer_fills_the_rest()
    {
        Assert.Equal(25, ProfileQuestions.Percent(new Dictionary<string, List<string>>()));
        var all = ProfileQuestions.All.ToDictionary(q => q.Id, q => new List<string> { q.Options[0] });
        Assert.Equal(100, ProfileQuestions.Percent(all));
    }
}
