using System.Collections.Immutable;

namespace Mingle.Engine;

/// <summary>One "about you" question: its answers are short ids that read as English for the AI (texts in the app's
/// languages come from the client's strings, <c>Profile_{Id}</c> and <c>Profile_{Id}_{option}</c>).</summary>
public sealed record ProfileQuestion(string Id, bool Multi, ImmutableArray<string> Options);

/// <summary>The questions, in the order they are asked: quick taps, every one skippable.</summary>
public static class ProfileQuestions
{
    public static readonly ImmutableArray<ProfileQuestion> All =
    [
        new("age", false, ["18-24", "25-34", "35-44", "45+"]),
        new("gender", false, ["woman", "man"]),
        new("city", false, ["yerevan", "gyumri", "vanadzor", "armenia", "abroad"]),
        new("relationship", false, ["single", "dating", "married"]),
        new("occupation", false, ["study", "work", "both", "neither"]),
        new("hobbies", true, ["music", "sport", "travel", "cooking", "games", "books", "films", "art", "nature", "dancing", "photography", "tech"]),
        new("music", true, ["pop", "rock", "armenian", "rap", "classical", "jazz", "electronic"]),
        new("food", true, ["armenian", "italian", "asian", "fast-food", "sweets", "healthy"]),
        new("weekend", false, ["home", "friends", "nature", "travel"]),
        new("time", false, ["morning", "night"]),
        new("pets", false, ["dog", "cat", "other", "none"]),
        new("travel", false, ["often", "sometimes", "rarely", "dream"]),
        new("sport", false, ["daily", "weekly", "sometimes", "never"]),
        new("social", false, ["introvert", "extrovert", "between"]),
        new("talk", true, ["life", "love", "work", "dreams", "funny-stories", "deep-topics"]),
    ];

    /// <summary>Only known questions and answers, one answer where only one is allowed; the rest is dropped.</summary>
    public static Dictionary<string, List<string>> Clean(IReadOnlyDictionary<string, List<string>>? answers)
    {
        var clean = new Dictionary<string, List<string>>();
        foreach (var q in All)
        {
            if (answers is null || !answers.TryGetValue(q.Id, out var picked) || picked is null) continue;
            var valid = picked.Where(q.Options.Contains).Distinct().Take(q.Multi ? q.Options.Length : 1).ToList();
            if (valid.Count > 0) clean[q.Id] = valid;
        }
        return clean;
    }

    /// <summary>How ready the profile is: the account itself is a quarter, the answers the rest.</summary>
    public static int Percent(IReadOnlyDictionary<string, List<string>> answers) =>
        25 + 75 * All.Count(q => answers.ContainsKey(q.Id)) / All.Length;

    /// <summary>"age 25-34; city yerevan; hobbies music, travel": what the AI reads about a player.</summary>
    public static string Describe(IReadOnlyDictionary<string, List<string>> answers) =>
        string.Join("; ", All.Where(q => answers.ContainsKey(q.Id)).Select(q => $"{q.Id} {string.Join(", ", answers[q.Id])}"));
}
