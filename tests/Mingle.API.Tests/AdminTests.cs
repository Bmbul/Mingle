using System.Collections.Immutable;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Mingle.API.Admin;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.DAL.Content;
using Mingle.Engine;

namespace Mingle.API.Tests;

/// <summary>The admin panel's parts that need no database: Excel, checks, the review parser and the password.</summary>
public class AdminTests(GameHubTests.App app) : IClassFixture<GameHubTests.App>
{
    private static readonly ImmutableHashSet<string> Topics = ["travel", "love", "childhood"];

    private static Card Open(string id, string en, string? hy = null, string? ru = null, params string[] topics)
    {
        var texts = ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText(en));
        if (hy is not null) texts = texts.Add(Lang.Hy, new CardText(hy));
        if (ru is not null) texts = texts.Add(Lang.Ru, new CardText(ru));
        return new Card(id, "open", 1, [.. topics], texts);
    }

    private static CheckContext Context(params KnownCard[] known) => new(Topics, [.. known], [], []);

    private static AdminCard Row(string kind, Dictionary<string, string> text, Dictionary<string, List<string>>? options = null) =>
        new() { Row = 7, Kind = kind, Text = text, Options = options ?? [] };

    private static AdminDeck DeckOf(params AdminCard[] cards) =>
        new() { Sheet = "Test", Names = new() { ["hy"] = "Թեստ", ["ru"] = "Тест", ["en"] = "Test" }, Cards = [.. cards] };

    [Fact]
    public void An_exported_workbook_imports_back_unchanged()
    {
        var wyr = new Card(Guid.NewGuid().ToString(), "wyr", 2, ["travel"], new Dictionary<Lang, CardText>
        {
            [Lang.En] = new("Would you rather…", ["Sea", "Mountains"]),
            [Lang.Hy] = new("Ո՞րն ես նախընտրում", ["Ծով", "Լեռներ"]),
            [Lang.Ru] = new("Что ты выберешь?", ["Море", "Горы"]),
        }.ToImmutableDictionary());
        var deck = new Deck(Guid.NewGuid().ToString(),
            new Dictionary<Lang, string> { [Lang.En] = "Trips", [Lang.Hy] = "Ճամփորդություն", [Lang.Ru] = "Поездки" }.ToImmutableDictionary(),
            [Open(Guid.NewGuid().ToString(), "Best trip ever?", "Ամենալավ ճամփորդությո՞ւնը։", "Лучшая поездка?", "travel", "love"), wyr]);

        var bytes = DeckExcel.Write([deck, deck with { Names = deck.Names.SetItem(Lang.En, "Trips") }], Topics);
        var import = DeckExcel.Read(new MemoryStream(bytes));

        Assert.Empty(import.Errors);
        Assert.Equal(2, import.Decks.Count); // the guide sheet is skipped; the same name gets its own sheet
        Assert.Equal(["Trips", "Trips (2)"], import.Decks.Select(d => d.Sheet));
        var back = DeckChecks.ToGame(import.Decks[0]);
        Assert.Equal(deck.Id, back.Id);
        Assert.Equal(deck.Names, back.Names);
        Assert.Equal(deck.Cards.Select(c => (c.Id, c.KindId, c.Depth, string.Join(",", c.Topics))),
            back.Cards.Select(c => (c.Id, c.KindId, c.Depth, string.Join(",", c.Topics))));
        Assert.Equal(["Ծով", "Լեռներ"], back.Cards[1].Texts[Lang.Hy].Options.ToArray());
        Assert.Equal("Ամենալավ ճամփորդությո՞ւնը։", back.Cards[0].Texts[Lang.Hy].Text);
    }

    [Fact]
    public void The_template_holds_a_deck_that_passes_the_checks_apart_from_the_untranslated_card()
    {
        var import = DeckExcel.Read(new MemoryStream(DeckExcel.Template(Topics)));

        var deck = Assert.Single(import.Decks);
        Assert.Null(deck.Id);
        Assert.All(deck.Cards, c => Assert.Null(c.Id));
        DeckChecks.Run(deck, Context());
        Assert.True(deck.CanPublish);
        Assert.Contains(deck.Cards[2].Issues, i => !i.IsError && i.Message.StartsWith("No ru, en text"));
        Assert.All(deck.Cards.Take(2), c => Assert.Empty(c.Issues));
        Assert.True(KindGuide.CoversAllKinds);
    }

    [Fact]
    public void Tags_and_notes_go_out_and_come_back_through_excel()
    {
        var card = Open(Guid.NewGuid().ToString(), "Best trip?", "Լավագույն ճամփորդությո՞ւնը։", "Лучшая поездка?");
        var other = Open(Guid.NewGuid().ToString(), "Worst trip?", "Ամենավատ ճամփորդությո՞ւնը։", "Худшая поездка?");
        var deck = new Deck(Guid.NewGuid().ToString(),
            new Dictionary<Lang, string> { [Lang.En] = "Trips", [Lang.Hy] = "Ճ", [Lang.Ru] = "П" }.ToImmutableDictionary(), [card, other]);

        var bytes = DeckExcel.Write([deck], Topics, new Dictionary<string, (string?, string?)> { [card.Id] = ("language", "ru sounds odd") });
        var back = DeckExcel.Read(new MemoryStream(bytes)).Decks.Single();
        DeckChecks.Run(back, Context());

        Assert.Equal(AdminTags.Language, back.Cards[0].Tag);
        Assert.Equal("ru sounds odd", back.Cards[0].Note);
        Assert.Null(back.Cards[1].Tag);
        var tags = DeckChecks.Tags(back);
        Assert.Equal([card.Id], tags.Keys); // only tagged cards are published with a tag
        Assert.Equal(Mingle.DAL.Entities.CardReview.Language, tags[card.Id].Review);
    }

    [Fact]
    public void Status_cells_accept_common_wordings_and_reject_others()
    {
        var deck = DeckOf(
            new AdminCard { Row = 7, Kind = "open", Tag = "Needs improvement", Text = new() { ["en"] = "A?" } },
            new AdminCard { Row = 8, Kind = "open", Tag = "Language issue", Text = new() { ["en"] = "B?" } },
            new AdminCard { Row = 9, Kind = "open", Tag = "maybe", Text = new() { ["en"] = "C?" } });

        DeckChecks.Run(deck, Context());

        Assert.Equal([AdminTags.Improve, AdminTags.Language], deck.Cards.Take(2).Select(c => c.Tag));
        Assert.Contains(deck.Cards[2].Issues, i => i.IsError && i.Message.Contains("Unknown status"));
    }

    [Fact]
    public void A_file_that_is_not_a_workbook_says_so()
    {
        var import = DeckExcel.Read(new MemoryStream("hello"u8.ToArray()));
        Assert.Empty(import.Decks);
        Assert.Contains("not an Excel", Assert.Single(import.Errors));
    }

    [Fact]
    public void Options_split_on_bars_or_line_breaks()
    {
        Assert.Equal(["A", "B"], DeckExcel.SplitOptions("A | B"));
        Assert.Equal(["A | 1", "B"], DeckExcel.SplitOptions("A | 1\nB"));
    }

    [Fact]
    public void Cards_the_game_cannot_play_are_errors()
    {
        var deck = DeckOf(
            Row("nope", new() { ["en"] = "Hi?" }),
            Row("wyr", new() { ["en"] = "Would you rather…" }, new() { ["en"] = ["Only one"] }),
            Row("open", new() { ["en"] = "Where would {@} go?" }),
            Row("guess", new() { ["en"] = "Where would they go?" }),
            Row("mirror", new() { ["en"] = "Morning person" }, new() { ["en"] = ["Night owl"] }),
            Row("open", new()),
            new AdminCard { Row = 12, Kind = "open", Depth = 5, Topics = ["space"], Text = new() { ["en"] = "Deep?" } },
            new AdminCard { Row = 13, Kind = "open", Id = Guid.NewGuid().ToString(), Text = new() { ["en"] = "Known?" } });

        DeckChecks.Run(deck, Context());

        string Errors(int i) => string.Join(" / ", deck.Cards[i].Issues.Where(x => x.IsError).Select(x => x.Message));
        Assert.Contains("Unknown kind", Errors(0));
        Assert.Contains("exactly 2 options", Errors(1));
        Assert.Contains("Only guess, rank and live", Errors(2));
        Assert.Contains("names the player", Errors(3));
        Assert.Empty(Errors(4)); // "How you see me" is about the player without naming them
        Assert.Contains("no text", Errors(5));
        Assert.Contains("Depth", Errors(6));
        Assert.Contains("Unknown topic \"space\"", Errors(6));
        Assert.Contains("not in the game", Errors(7));
        Assert.False(deck.CanPublish);
    }

    [Fact]
    public void A_deck_needs_a_name_one_game_and_a_known_id()
    {
        var deck = DeckOf(Row("open", new() { ["en"] = "Hi?" }), Row("word", new() { ["en"] = "Summer" }));
        deck.Names.Clear();
        deck.Id = Guid.NewGuid().ToString();

        DeckChecks.Run(deck, Context());

        var messages = deck.Issues.Where(i => i.IsError).Select(i => i.Message).ToList();
        Assert.Contains(messages, m => m.Contains("no name"));
        Assert.Contains(messages, m => m.Contains("mixes cards of different games"));
        Assert.Contains(messages, m => m.Contains("is not a deck in the game"));
    }

    [Fact]
    public void Warnings_point_at_weak_spots_without_blocking()
    {
        var known = new KnownCard(Guid.NewGuid(), Guid.NewGuid(), "Icebreakers", "open",
            ImmutableDictionary<Lang, string>.Empty.Add(Lang.En, "What small thing always makes your day better?"));
        var deck = DeckOf(
            Row("open", new() { ["hy"] = "Ինչ ես սիրում ուտել", ["en"] = "What do you like to eat" }),
            Row("open", new() { ["en"] = "What small thing always makes your DAY better??", ["ru"] = "Что?", ["hy"] = "Ի՞նչ։" }),
            Row("open", new() { ["en"] = new string('a', 170) + "?", ["ru"] = "Да?", ["hy"] = "Ո՞վ։" }));

        DeckChecks.Run(deck, Context(known));

        Assert.True(deck.CanPublish);
        var first = deck.Cards[0].Issues.Select(i => i.Message).ToList();
        Assert.Contains(first, m => m.Contains("No ru text"));
        Assert.Contains(first, m => m.Contains("No question mark") && m.Contains("«Ի՞նչ ես սիրում ուտել»"));
        Assert.Contains(first, m => m.Contains("should end with \"?\""));
        Assert.Contains(deck.Cards[1].Issues, i => i.Message.Contains("Already in the game, in \"Icebreakers\""));
        Assert.Contains(deck.Cards[2].Issues, i => i.Message.Contains("Long card"));
    }

    [Fact]
    public void The_review_keeps_an_armenian_question_mark_as_the_ai_wrote_it()
    {
        var cards = new List<AdminCard> { Row("open", new() { ["en"] = "Best trip?" }) };
        const string answer = """{"cards":[{"index":0,"verdict":"good","note":"","hy":"Ամենալավ ճամփորդությունը?","ru":"Лучшая поездка?","en":"Best trip?","hy_options":[],"ru_options":[],"en_options":[]}]}""";
        Assert.Equal("Ամենալավ ճամփորդությունը?", ReviewPrompt.Parse(answer, cards, 0)[0].Review.Text["hy"]);
    }

    [Fact]
    public void A_would_you_rather_card_with_its_own_opening_gets_a_warning()
    {
        var deck = DeckOf(Row("wyr", new() { ["hy"] = "Ո՞րն ես ընտրում։", ["en"] = "Would you rather…" },
            new() { ["hy"] = ["Ա", "Բ"], ["en"] = ["A", "B"] }));
        DeckChecks.Run(deck, Context());
        Assert.Contains(deck.Cards[0].Issues, i => i.Lang == "hy" && i.Message.Contains("«Ո՞րն ես նախընտրում»"));
        Assert.DoesNotContain(deck.Cards[0].Issues, i => i.Lang == "en" && i.Message.Contains("open with"));
    }

    [Fact]
    public void A_number_fact_needs_the_same_plain_number_answer_in_every_language()
    {
        var deck = DeckOf(
            Row("number", new() { ["en"] = "How many?", ["ru"] = "Сколько?", ["hy"] = "Քանի՞։" },
                new() { ["en"] = ["15", "Fun."], ["ru"] = ["15", "Весело."], ["hy"] = ["15", "Զվարճալի է։"] }),
            Row("number", new() { ["en"] = "How tall?", ["ru"] = "Какой высоты?", ["hy"] = "Ինչքա՞ն բարձր։" },
                new() { ["en"] = ["about 330", "Tall."], ["ru"] = ["330", "Высокая."], ["hy"] = ["320", "Բարձր է։"] }),
            Row("live", new() { ["en"] = "{@}, how many photos?", ["ru"] = "{@}, сколько фото?", ["hy"] = "{@}, քանի՞ լուսանկար։" }));

        DeckChecks.Run(deck, Context());

        Assert.DoesNotContain(deck.Cards[0].Issues, i => i.IsError);
        Assert.Contains(deck.Cards[1].Issues, i => i.IsError && i.Lang == "en" && i.Message.Contains("not a plain number"));
        Assert.Contains(deck.Cards[1].Issues, i => i.IsError && i.Message.Contains("differs between languages"));
        Assert.DoesNotContain(deck.Cards[2].Issues, i => i.IsError);
    }

    [Fact]
    public void An_armenian_question_may_end_with_a_latin_question_mark()
    {
        var deck = DeckOf(
            Row("open", new() { ["hy"] = "Ինչ ես սիրում ուտել?", ["en"] = "What do you like to eat?", ["ru"] = "Что ты любишь есть?" }),
            Row("open", new() { ["hy"] = "Ի՞նչ ես սիրում խմել։", ["en"] = "What do you like to drink?", ["ru"] = "Что ты любишь пить?" }));

        DeckChecks.Run(deck, Context());

        Assert.All(deck.Cards, c => Assert.Empty(c.Issues));
    }

    [Fact]
    public void The_same_text_twice_in_a_deck_is_an_error()
    {
        var deck = DeckOf(Row("open", new() { ["en"] = "Best day?" }), Row("open", new() { ["en"] = "best  DAY" }));
        DeckChecks.Run(deck, Context());
        Assert.Contains(deck.Cards[1].Issues, i => i.IsError && i.Message.Contains("Same text as row 7"));
    }

    [Fact]
    public void Would_you_rather_cards_differ_by_their_options()
    {
        var known = new KnownCard(Guid.NewGuid(), Guid.NewGuid(), "Icebreakers", "wyr",
            ImmutableDictionary<Lang, string>.Empty.Add(Lang.En, DeckChecks.Signature("Would you rather…", ["Tea", "Coffee"])));
        var deck = DeckOf(
            Row("wyr", new() { ["en"] = "Would you rather…" }, new() { ["en"] = ["Sea", "Mountains"] }),
            Row("wyr", new() { ["en"] = "Would you rather…" }, new() { ["en"] = ["Cats", "Dogs"] }),
            Row("wyr", new() { ["en"] = "Would you rather…" }, new() { ["en"] = ["Tea", "Coffee"] }));

        DeckChecks.Run(deck, Context(known));

        bool Duplicate(AdminIssue i) => i.Message.Contains("Same text") || i.Message.Contains("Already");
        Assert.DoesNotContain(deck.Cards[0].Issues, Duplicate);
        Assert.DoesNotContain(deck.Cards[1].Issues, Duplicate);
        Assert.Contains(deck.Cards[2].Issues, i => i.Message.Contains("Already in the game"));
    }

    [Fact]
    public void The_same_words_in_another_game_are_not_a_duplicate()
    {
        var known = new KnownCard(Guid.NewGuid(), Guid.NewGuid(), "Same wavelength", "match",
            ImmutableDictionary<Lang, string>.Empty.Add(Lang.En, "Dessert"));
        var deck = DeckOf(Row("letter", new() { ["en"] = "Dessert" }), Row("match", new() { ["en"] = "Dessert!" }));
        deck.Cards.RemoveAt(0);
        var blitz = DeckOf(Row("letter", new() { ["en"] = "Dessert" }));

        DeckChecks.Run(deck, Context(known));
        DeckChecks.Run(blitz, Context(known));

        Assert.Contains(deck.Cards[0].Issues, i => i.Message.Contains("Already in the game"));
        Assert.DoesNotContain(blitz.Cards[0].Issues, i => i.Message.Contains("Already"));
    }

    [Fact]
    public void The_review_answer_fills_missing_languages_and_keeps_what_does_not_fit()
    {
        var cards = new List<AdminCard>
        {
            Row("open", new() { ["en"] = "Best trip?" }),
            Row("wyr", new() { ["en"] = "Would you rather…" }, new() { ["en"] = ["Sea", "Mountains"] }),
        };
        const string answer = """
            {"cards":[
              {"index":10,"verdict":"good","note":"","hy":"Ա","ru":"Б","en":"C","hy_options":[],"ru_options":[],"en_options":[]},
              {"index":11,"verdict":"improve","note":"Shorter.","hy":"Ո՞րն ես նախընտրում?","ru":"Что выберешь?","en":"","hy_options":["Ծով"],"ru_options":["Море","Горы"],"en_options":["Beach","Peaks"]},
              {"index":99,"verdict":"drop","note":"?","hy":"","ru":"","en":"","hy_options":[],"ru_options":[],"en_options":[]}
            ]}
            """;

        var reviews = ReviewPrompt.Parse(answer, cards, first: 10);

        Assert.Equal([10, 11], reviews.Select(r => r.Index));
        var first = reviews[0].Review;
        Assert.Equal("good", first.Verdict);
        Assert.Equal(["hy", "ru"], first.Translated);
        var second = reviews[1].Review;
        Assert.Equal("improve", second.Verdict);
        Assert.Equal("Would you rather…", second.Text["en"]);
        Assert.Equal("Ո՞րն ես նախընտրում", second.Text["hy"]); // would-you-rather keeps the game's opening
        Assert.Equal("Что ты выберешь?", second.Text["ru"]);
        Assert.Empty(second.Options["hy"]); // one option for a two-option kind is not used
        Assert.Equal(["Beach", "Peaks"], second.Options["en"]);
    }

    [Fact]
    public void The_review_schema_asks_for_every_field()
    {
        var schema = ReviewPrompt.Schema();
        var card = schema["properties"].GetProperty("cards").GetProperty("items");
        Assert.Equal(9, card.GetProperty("required").GetArrayLength()); // index, verdict, note, three texts, three option lists
        Assert.Contains("Review all 1 cards, indexes 4 to 4", ReviewPrompt.UserMessage(DeckOf(), [Row("open", new() { ["en"] = "Hi?" })], 4));
    }

    [Fact]
    public async Task Without_a_password_the_admin_api_does_not_exist()
    {
        var http = app.CreateClient();
        var response = await http.GetAsync("api/admin/ping");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_admin_api_needs_the_right_password()
    {
        await using var withPassword = app.WithWebHostBuilder(b => b.UseSetting("Admin:Password", "correct horse battery"));
        var http = withPassword.CreateClient();

        var none = await http.GetAsync("api/admin/ping");
        http.DefaultRequestHeaders.Add(AdminController.KeyHeader, "wrong");
        var wrong = await http.GetAsync("api/admin/ping");
        http.DefaultRequestHeaders.Remove(AdminController.KeyHeader);
        http.DefaultRequestHeaders.Add(AdminController.KeyHeader, "correct horse battery");
        var right = await http.GetAsync("api/admin/ping");
        var review = await http.PostAsync("api/admin/review",
            new StringContent("""{"names":{"en":"x"},"cards":[{"kind":"open","text":{"en":"Hi?"}}]}""", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Unauthorized, none.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, right.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, review.StatusCode); // the test app has no AI key
    }

    [Fact]
    public void The_spy_pieces_and_top_decks_can_be_exported_and_imported_again()
    {
        var context = new CheckContext([], [], [], []);
        foreach (var deck in StarterContent.Current().Decks.Where(d => d.Style is DeckStyle.Spy or DeckStyle.Pieces or DeckStyle.Top))
        {
            var admin = DeckChecks.FromGame(deck, new Dictionary<Guid, CardTag>());
            admin.Id = null;
            foreach (var card in admin.Cards) card.Id = null;
            DeckChecks.Run(admin, context);
            Assert.Empty(admin.Issues.Concat(admin.Cards.SelectMany(c => c.Issues)).Where(i => i.IsError).Select(i => i.Message));
        }
    }
}
