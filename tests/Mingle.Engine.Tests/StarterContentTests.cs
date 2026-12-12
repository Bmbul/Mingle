using Mingle.DAL.Content;

namespace Mingle.Engine.Tests;

/// <summary>Checks the built-in decks the content migrations add, so a content mistake fails the build, not a game night.</summary>
public class StarterContentTests
{
    private static readonly IReadOnlyList<Deck> Decks = StarterContent.Current().Decks;

    private static List<string> FileNames() => [.. Decks.Select(d => d.Id)];

    public static TheoryData<string> DeckFiles() => new(FileNames());

    private static Deck Load(string id) => Decks.Single(d => d.Id == id);

    [Theory]
    [MemberData(nameof(DeckFiles))]
    public void Every_card_topic_exists(string file)
    {
        // The database refuses a card whose topic it doesn't know, and the app can't start with a failed migration.
        var topics = StarterContent.Current().Topics.Select(t => t.Code).ToHashSet();
        Assert.All(Load(file).Cards, card => Assert.All(card.Topics, topic => Assert.True(topics.Contains(topic), $"{card.Id}: no topic \"{topic}\"")));
    }

    [Fact]
    public void Starter_decks_are_present()
    {
        Assert.True(FileNames().Count >= 2);
    }

    [Theory]
    [MemberData(nameof(DeckFiles))]
    public void Every_card_has_all_three_languages(string file)
    {
        var deck = Load(file);
        Assert.All(Langs.All, lang => Assert.False(string.IsNullOrWhiteSpace(deck.NameFor(lang))));
        foreach (var card in deck.Cards)
        {
            // Blitz word beginnings ("Արևա…") only work in their own language: "blz-hy-…" has Armenian only, and so on.
            // Alias words are picked for each language too ("als-easy-hy-…").
            var only = System.Text.RegularExpressions.Regex.Match(card.Id, "^(?:blz|als-[a-z]+)-(hy|ru|en)-");
            if (only.Success)
            {
                Langs.TryParse(only.Groups[1].Value, out var lang);
                Assert.True(card.Texts.Count == 1 && card.Supports(lang), $"{card.Id} should be in {lang.Code()} only");
                continue;
            }
            Assert.All(Langs.All, lang => Assert.True(card.Supports(lang), $"{card.Id} is missing {lang.Code()}"));
        }
    }

    [Theory]
    [MemberData(nameof(DeckFiles))]
    public void Only_guess_cards_name_the_player_and_every_slot_fills(string file)
    {
        // "Guess my answer", "Closest wins" live cards and «Կոդը» questions are about the player, with {@} (and an Armenian ending) for
        // the name; no other card uses a placeholder, and every slot must be one the game can fill.
        var deck = Load(file);
        Assert.All(deck.Cards, card =>
        {
            var guess = card.KindId == CardKinds.GuessMyAnswer.Id || card.KindId == CardKinds.RankIt.Id || card.KindId == CardKinds.LiveNumber.Id
                || card.Kind.Style == DeckStyle.Code;
            foreach (var (lang, text) in card.Texts)
            {
                Assert.Equal(guess, PlayerSlot.In(text.Text));
                Assert.DoesNotContain("{", card.TextFor(lang, "Անի").Text);
            }
        });
    }

    [Fact]
    public void Every_scale_has_two_different_ends_and_none_repeats()
    {
        // "How you see me": the text is one end (1), the single option the other (10).
        var scales = FileNames().Select(Load).SelectMany(d => d.Cards).Where(c => c.KindId == CardKinds.MirrorScale.Id).ToList();
        Assert.NotEmpty(scales);
        foreach (var card in scales)
            foreach (var (lang, text) in card.Texts)
            {
                Assert.True(text.Options.Length == 1, $"{card.Id} needs exactly one other end in {lang.Code()}");
                Assert.NotEqual(text.Text.Trim(), text.Options[0].Trim(), StringComparer.OrdinalIgnoreCase);
            }
        var pairs = scales.Select(c => (c.TextFor(Lang.En).Text.ToLowerInvariant(), c.TextFor(Lang.En).Options[0].ToLowerInvariant())).ToList();
        Assert.Equal(pairs.Count, pairs.Distinct().Count());
    }

    [Fact]
    public void Changed_cards_only_rewrite_cards_an_earlier_migration_added()
    {
        // Otherwise the SQL would add a card that no deck holds.
        var seen = new HashSet<string>();
        foreach (var change in StarterContent.Migrations().Select(m => m.Content()))
        {
            Assert.All(change.ChangedCards, c => Assert.True(seen.Contains(c.Id), $"{c.Id} is changed before any deck has it"));
            seen.UnionWith(change.Decks.SelectMany(d => d.Cards).Select(c => c.Id));
        }
    }

    [Fact]
    public void No_quiz_question_is_asked_twice()
    {
        var questions = Decks.SelectMany(d => d.Cards).Where(c => c.KindId == "quiz").DistinctBy(c => c.Id)
            .Select(c => c.Texts[Lang.En].Text.Trim().ToLowerInvariant()).ToList();
        Assert.Empty(questions.GroupBy(q => q).Where(g => g.Count() > 1).Select(g => g.Key));
    }

    [Fact]
    public void Alias_has_enough_words_in_every_language_and_none_twice()
    {
        var decks = Decks.Where(d => d.Style == DeckStyle.Alias).ToList();
        Assert.Equal(13, decks.Count);
        foreach (var lang in Langs.All)
        {
            Assert.All(decks, d => Assert.InRange(d.Cards.Count(c => c.Supports(lang)), 100, 200));
            var words = decks.SelectMany(d => d.Cards).Where(c => c.Supports(lang)).Select(c => c.Texts[lang].Text.ToLowerInvariant()).ToList();
            Assert.Empty(words.GroupBy(w => w).Where(g => g.Count() > 1).Select(g => g.Key));
        }
    }

    [Fact]
    public void Card_ids_are_unique_across_decks()
    {
        var ids = FileNames().SelectMany(f => Load(f).Cards).Select(c => c.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void Starter_decks_can_run_a_full_game_for_a_mixed_language_trio()
    {
        var decks = FileNames().Select(Load).ToList();
        var state = Game.Start(TestData.Trio, new GameSettings { CardCount = 20 }, decks, seed: 3);

        while (state.Phase != GamePhase.Ended)
        {
            state = state.Phase == GamePhase.Answering
                ? TestData.AnswerAll(state)
                : Game.Apply(state, new NextCard("ani"));
        }

        Assert.Equal(20, state.History.Count);
    }
}
