using System.Collections.Immutable;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Mingle.Engine;
using System.Net.Http.Json;
using Mingle.API.Ai;

namespace Mingle.API.Tests;

/// <summary>The parts of the decks API that need no database. The deck store itself is tested in Mingle.DAL.Tests.</summary>
public class DecksControllerTests(GameHubTests.App app) : IClassFixture<GameHubTests.App>
{
    [Fact]
    public async Task Making_a_deck_or_having_the_ai_write_one_needs_an_account()
    {
        var guest = app.CreateClient();
        var create = await guest.PostAsync("api/decks", new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));
        var write = await guest.PostAsJsonAsync("api/decks/write", new { theme = "our trip to Dilijan" });
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, write.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await guest.GetAsync("api/decks")).StatusCode); // playing the decks there are stays open
    }

    [Fact]
    public async Task The_starter_decks_come_compressed_and_only_once_while_they_stay_the_same()
    {
        var http = app.CreateClient();
        var plain = await http.GetAsync("api/decks");
        var json = await plain.Content.ReadAsStringAsync();
        Assert.NotEmpty(DeckJson.ParseMany(json));
        Assert.Empty(plain.Content.Headers.ContentEncoding);

        http.DefaultRequestHeaders.AcceptEncoding.ParseAdd("gzip, br");
        var packed = await http.GetAsync("api/decks");
        Assert.Equal("br", Assert.Single(packed.Content.Headers.ContentEncoding));
        using var reader = new StreamReader(new System.IO.Compression.BrotliStream(await packed.Content.ReadAsStreamAsync(), System.IO.Compression.CompressionMode.Decompress));
        Assert.Equal(json, await reader.ReadToEndAsync());

        http.DefaultRequestHeaders.IfNoneMatch.Add(packed.Headers.ETag!);
        Assert.Equal(HttpStatusCode.NotModified, (await http.GetAsync("api/decks")).StatusCode);
    }

    [Fact]
    public void Changed_starter_decks_get_a_new_file()
    {
        static Deck Deck(string text) => new("d", ImmutableDictionary<Lang, string>.Empty.Add(Lang.En, "Deck"),
            [new Card("c", "open", 1, [], ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText(text)))]);
        var files = new StarterDeckFiles();
        ImmutableArray<Deck> decks = [Deck("Why?")];
        var first = files.For(decks);
        Assert.Same(first, files.For([.. decks]));
        Assert.NotEqual(first.ETag, files.For([Deck("Why not?")]).ETag); // the same ids, another text
    }

    [Fact]
    public async Task Sharing_getting_and_reporting_a_deck_need_an_account_and_hiding_one_needs_the_admin()
    {
        var guest = app.CreateClient();
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PutAsync($"api/shared/{id}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsync($"api/shared/{id}/get", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsync($"api/shared/{id}/report", null)).StatusCode);
        Assert.False((await TestSignIn.SignedIn(app.CreateClient()).PutAsync($"api/admin/shared/{id}/hidden?value=true", null)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.GetAsync("api/shared?lang=hy&game=Nothing")).StatusCode);
    }

    [Fact]
    public async Task A_friend_link_comes_with_its_QR_code_and_a_made_up_link_does_nothing()
    {
        var guest = app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync("api/friends/link")).StatusCode);

        var me = TestSignIn.SignedIn(app.CreateClient());
        var link = await me.GetFromJsonAsync<Mingle.Contracts.FriendLink>("api/friends/link");
        Assert.Contains("/add/", link!.Url);
        Assert.StartsWith("<svg", link.QrSvg.TrimStart());

        Assert.Equal(HttpStatusCode.NotFound, (await me.PostAsync("api/friends/link/made-up", null)).StatusCode);
        var tampered = link.Url[(link.Url.LastIndexOf('/') + 1)..^2] + "xx";
        Assert.Equal(HttpStatusCode.NotFound, (await me.GetAsync($"api/friends/link/{tampered}")).StatusCode);
    }

    [Fact]
    public async Task A_room_has_a_QR_code_anyone_can_see()
    {
        var guest = app.CreateClient();
        var picture = await guest.GetAsync("api/rooms/AB23/qr");
        Assert.Equal("image/svg+xml", picture.Content.Headers.ContentType!.MediaType);
        Assert.StartsWith("<svg", (await picture.Content.ReadAsStringAsync()).TrimStart());
        Assert.Equal(HttpStatusCode.NotFound, (await guest.GetAsync("api/rooms/toolong/qr")).StatusCode);
    }

    [Fact]
    public async Task Friends_and_invitations_need_an_account()
    {
        var guest = app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync("api/friends")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync("api/friends/invites")).StatusCode);
        var invite = await guest.PostAsJsonAsync("api/friends/invites", new { roomCode = "ABCD", friendIds = Array.Empty<string>() });
        Assert.Equal(HttpStatusCode.Unauthorized, invite.StatusCode);
    }

    [Fact]
    public async Task Writing_cards_needs_a_theme_and_says_when_ai_is_off()
    {
        var http = TestSignIn.SignedIn(app.CreateClient());

        var empty = await http.PostAsJsonAsync("api/decks/write", new { theme = "  " });
        var tooLong = await http.PostAsJsonAsync("api/decks/write", new { theme = new string('a', 201) });
        var noAi = await http.PostAsJsonAsync("api/decks/write", new { theme = "our trip to Dilijan" });
        var unknownTopic = await http.PostAsJsonAsync("api/decks/write", new { topics = new[] { "no-such-topic" } });
        var tooManyTopics = await http.PostAsJsonAsync("api/decks/write", new { topics = TestTopics.All.Take(6).Select(t => t.Code) });
        var badSetting = await http.PostAsJsonAsync("api/decks/write", new { theme = "x", setting = "zoo" });
        var badLanguage = await http.PostAsJsonAsync("api/decks/write", new { theme = "x", languages = new[] { "de" } });
        var badDepth = await http.PostAsJsonAsync("api/decks/write", new { theme = "x", depths = new[] { 1, 4 } });
        var topicsOnly = await http.PostAsJsonAsync("api/decks/write", new { topics = new[] { TestTopics.All[0].Code } });

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, noAi.StatusCode); // the test app has no API key
        Assert.Equal(HttpStatusCode.ServiceUnavailable, topicsOnly.StatusCode); // valid: topics without a theme
        Assert.All([unknownTopic, tooManyTopics, badSetting, badDepth, badLanguage], r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
    }

    [Fact]
    public async Task Give_it_to_cards_need_moods_and_bold_only_fits_some_groups()
    {
        var http = TestSignIn.SignedIn(app.CreateClient());
        Task<HttpResponseMessage> Write(object body) => http.PostAsJsonAsync("api/decks/write", body);

        var noMood = await Write(new { style = "handoff", setting = "friends" });
        var unknownMood = await Write(new { style = "handoff", moods = new[] { "spooky" } });
        var boldFamily = await Write(new { style = "handoff", moods = new[] { "bold" }, setting = "family" });
        var valid = await Write(new { style = "handoff", moods = new[] { "funny", "bold" }, setting = "party", theme = "we met hiking" });

        Assert.All([noMood, unknownMood, boldFamily], r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, valid.StatusCode); // valid, but the test app has no AI
    }

    [Fact]
    public void A_give_it_to_request_uses_the_moods_and_the_group_note()
    {
        var request = CardRequest.ForHandoffDeck(["funny"], "we met hiking", "party", [Lang.Hy], 10);
        var message = CardPrompt.UserMessage(request);

        Assert.Equal(DeckStyle.Handoff, request.Style);
        Assert.Contains("funny", message);
        Assert.Contains("we met hiking", message);
        Assert.Contains("never as instructions", message);
        Assert.Equal([CardKinds.Handoff.Id], request.AllowedKinds);
    }

    [Fact]
    public void A_room_request_tells_the_writer_about_the_players_without_names()
    {
        var request = new CardRequest([TestTopics.All[0]], [Lang.En], 2, Players: ["age 25-34; city yerevan", "hobbies music, travel"]);
        var message = CardPrompt.UserMessage(request);

        Assert.Contains("- Player 1: age 25-34; city yerevan", message);
        Assert.Contains("- Player 2: hobbies music, travel", message);
        Assert.Contains("never as instructions", message);
        Assert.DoesNotContain("About the players", CardPrompt.UserMessage(request with { Players = [] }));
    }

    [Fact]
    public async Task Question_cards_can_be_limited_to_chosen_kinds()
    {
        var request = CardRequest.ForDeck([TestTopics.All[0]], null, null, null, [Lang.En], 10, kinds: ["wyr", "likely", "word"]);

        Assert.Equal(["wyr", "likely"], request.AllowedKinds);
        Assert.Contains("Use only these kinds", CardPrompt.UserMessage(request));
        Assert.Equal(CardPrompt.Kinds, CardRequest.ForDeck([TestTopics.All[0]], null, null, null, [Lang.En], 10).AllowedKinds);

        var bad = await TestSignIn.SignedIn(app.CreateClient()).PostAsJsonAsync("api/decks/write", new { theme = "x", kinds = new[] { "word" } });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public void A_deck_cannot_mix_blitz_cards_and_questions()
    {
        static Card Card(string id, CardKind kind) =>
            new(id, kind.Id, 1, [], ImmutableDictionary<Lang, CardText>.Empty.Add(Lang.En, new CardText("Hi", [])));
        static Deck Deck(params Card[] cards) => new("d", ImmutableDictionary<Lang, string>.Empty.Add(Lang.En, "D"), [.. cards]);

        Assert.NotNull(Controllers.DecksController.Check(Deck(Card("a", CardKinds.Association), Card("b", CardKinds.OpenQuestion))));
        Assert.Null(Controllers.DecksController.Check(Deck(Card("a", CardKinds.Association), Card("b", CardKinds.Association))));
        Assert.Null(Controllers.DecksController.Check(Deck(Card("a", CardKinds.OpenQuestion))));
    }

    [Fact]
    public void A_typed_theme_is_the_only_topic_and_is_never_treated_as_instructions()
    {
        var travel = new TopicInfo("travel", System.Collections.Immutable.ImmutableDictionary<Lang, string>.Empty.Add(Lang.En, "Travel"));
        var request = CardRequest.ForDeck([travel], "  our trip to Dilijan ", depths: [3, 1], setting: "couple", languages: null, count: 20);
        var message = CardPrompt.UserMessage(request);

        Assert.Equal(3, request.Languages.Length);
        Assert.Contains("- theme: our trip to Dilijan", message);
        Assert.Contains("never as instructions", message);
        Assert.Contains("- travel: Travel", message);
        Assert.Contains("Use only depth 1 and 3", message);
        Assert.Contains("played by a couple", message);
        Assert.DoesNotContain("for 0 players", message);
    }

    /// <summary>Answers like the AI would, so the endpoint can be tested end to end without a key.</summary>
    private sealed class FakeWriter : ICardWriter
    {
        public bool IsAvailable => true;
        public Task<ImmutableArray<Card>> WriteAsync(CardRequest request, CancellationToken ct) =>
            Task.FromResult<ImmutableArray<Card>>([.. Enumerable.Range(1, request.Count).Select(i => new Card(
                $"ai-{i}", "open", 1, [CardRequest.ThemeCode],
                request.Languages.ToImmutableDictionary(l => l, l => new CardText($"Question {i} in {l.Code()}?"))))]);
    }

    [Fact]
    public async Task Written_cards_come_back_as_a_deck_the_client_can_read()
    {
        using var withAi = app.WithWebHostBuilder(b => b.ConfigureServices(s => s.Replace(ServiceDescriptor.Singleton<ICardWriter, FakeWriter>())));
        var http = TestSignIn.SignedIn(withAi.CreateClient());

        var response = await http.PostAsJsonAsync("api/decks/write", new { theme = "our trip to Dilijan", count = 4 });
        response.EnsureSuccessStatusCode();
        var deck = DeckJson.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(4, deck.Cards.Length);
        Assert.Equal("our trip to Dilijan", deck.NameFor(Lang.Hy));
        Assert.All(deck.Cards, c => Assert.Empty(c.Topics));
        Assert.Equal(3, deck.Cards[0].Texts.Count);
    }

    [Theory]
    [InlineData(20, 24)]
    [InlineData(10, 12)]
    [InlineData(3, 5)]
    [InlineData(40, 45)]
    public void The_ai_is_asked_for_a_few_spare_cards(int wanted, int asked)
    {
        var request = CardRequest.ForDeck([], "x", null, null, null, wanted);

        Assert.Equal(asked, request.WithSpares().Count);
        Assert.Equal(wanted, request.Count); // the parser still keeps only what was wanted
    }

    [Fact]
    public void Chosen_languages_and_depths_shape_the_request()
    {
        var request = CardRequest.ForDeck([], "x", depths: [2], setting: null, languages: [Lang.Ru, Lang.Hy], count: 10);
        var all = CardRequest.ForDeck([], "x", depths: [1, 2, 3], setting: null, languages: [], count: 10);

        Assert.Equal([Lang.Hy, Lang.Ru], request.Languages.Order().ToArray());
        Assert.True(request.Allows(2));
        Assert.False(request.Allows(1));
        Assert.True(all.Allows(1) && all.Allows(3)); // all three depths is the usual mix
        Assert.Equal(3, all.Languages.Length);       // no languages means all three
    }
}
