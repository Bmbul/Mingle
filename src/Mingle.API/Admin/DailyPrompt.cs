using System.Text.Json;
using Mingle.API.Ai;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.DAL.Entities;

namespace Mingle.API.Admin;

/// <summary>Asks the AI for new daily questions and reads them, and checks the ones the admin edits. The admin approves every question.</summary>
public static class DailyPrompt
{
    public const int PerRequest = 10;

    public const string System = """
        You write the daily question of Mingle, a party game app for friends and couples in Armenia. Everyone gets the
        same question that day, taps one answer, and then sees what their friends chose.

        A good daily question:
        - is answered in two seconds with one tap, with no right answer;
        - makes you curious what your friends chose and gives them something to tease each other about;
        - is about small everyday life: food, sleep, money, phones, habits, travel, family, work, friends, love in general;
        - is light: no politics, religion, war, illness, death, bodies, sex, or anything that shames whoever picks an answer;
        - has 2 to 4 answers that are all tempting, clearly different and short (four words at most), and that leave nobody out;
        - is one short sentence, not a copy of a question already used, and different from the others you write now.

        Write each one in three languages, the same question with the same answers in the same order. Each language must
        read as if a native speaker said it to a friend, not translated:
        - Armenian: modern spoken Eastern Armenian, informal «դու», «՞» on the stressed vowel of the question word and «։» at the end;
        - Russian: informal «ты», natural spoken Russian;
        - English: casual and short.
        Answers have no full stop at the end.
        """;

    public static string User(IEnumerable<string> used) =>
        $"Write {PerRequest} new daily questions.\n\nAlready used, do not repeat or rephrase:\n{string.Join('\n', used.Select(u => $"- {u}"))}";

    public static Dictionary<string, JsonElement> Schema()
    {
        var properties = new Dictionary<string, object>();
        foreach (var lang in new[] { "hy", "ru", "en" })
        {
            properties[lang] = new { type = "string" };
            properties[lang + "_options"] = new { type = "array", items = new { type = "string" } };
        }
        var question = new { type = "object", properties, required = properties.Keys.ToArray(), additionalProperties = false };
        return new Dictionary<string, JsonElement>
        {
            ["type"] = JsonSerializer.SerializeToElement("object"),
            ["properties"] = JsonSerializer.SerializeToElement(new { questions = new { type = "array", items = question } }),
            ["required"] = JsonSerializer.SerializeToElement(new[] { "questions" }),
            ["additionalProperties"] = JsonSerializer.SerializeToElement(false),
        };
    }

    /// <summary>The questions in the answer that can be used; a broken one is left out.</summary>
    public static List<DailyQuestion> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var questions = new List<DailyQuestion>();
        foreach (var q in doc.RootElement.GetProperty("questions").EnumerateArray())
        {
            var body = new AdminDailyQuestion(null,
                new() { ["hy"] = ArmenianQuestions.Fix(Text("hy")), ["ru"] = Text("ru"), ["en"] = Text("en") },
                new() { ["hy"] = List("hy"), ["ru"] = List("ru"), ["en"] = List("en") }, Approved: false);
            if (Problem(body) is null) questions.Add(ToEntity(body));

            string Text(string lang) => q.GetProperty(lang).GetString() ?? "";
            List<string> List(string lang) => [.. q.GetProperty(lang + "_options").EnumerateArray().Select(o => o.GetString() ?? "")];
        }
        return questions;
    }

    /// <summary>What is wrong with a question, for the admin; null when it can be saved.</summary>
    public static string? Problem(AdminDailyQuestion q)
    {
        foreach (var lang in new[] { "hy", "ru", "en" })
        {
            if (q.Text?.GetValueOrDefault(lang)?.Trim() is not { Length: > 0 and <= 200 }) return $"The question needs a text in {lang}, up to 200 characters.";
            if (q.Options?.GetValueOrDefault(lang) is not { Count: >= DailyRules.MinOptions and <= DailyRules.MaxOptions } options)
                return $"A question needs {DailyRules.MinOptions} to {DailyRules.MaxOptions} answers in {lang}.";
            if (options.Any(o => o?.Trim() is not { Length: > 0 and <= 60 })) return $"An answer in {lang} is empty or longer than 60 characters.";
            if (options.Count != q.Options["en"]?.Count) return "Every language needs the same number of answers.";
        }
        return null;
    }

    public static DailyQuestion ToEntity(AdminDailyQuestion q) => new()
    {
        Id = Guid.TryParse(q.Id, out var id) ? id : Guid.CreateVersion7(),
        Text = new() { Hy = q.Text["hy"].Trim(), Ru = q.Text["ru"].Trim(), En = q.Text["en"].Trim() },
        OptionsHy = [.. q.Options["hy"].Select(o => o.Trim())],
        OptionsRu = [.. q.Options["ru"].Select(o => o.Trim())],
        OptionsEn = [.. q.Options["en"].Select(o => o.Trim())],
        Approved = q.Approved,
    };

    public static AdminDailyQuestion ToAdmin(DailyQuestionRow row) =>
        new(row.Question.Id.ToString(), Controllers.SharedDecksController.Names(row.Question.Text), Controllers.DailyController.Options(row.Question),
            row.Question.Approved, row.Used, row.Answers);
}
