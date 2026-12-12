using System.Collections.Immutable;

namespace Mingle.Engine;

/// <summary>
/// Makes up "who did it" puzzles for <see cref="PieceGame"/> from its clue cards. Each has a clue about whoever did it
/// ("wears glasses") and a fact that rules people out ("Ani has never worn glasses"). Only the two together rule anyone
/// out, so a puzzle that clears three of its four suspects this way has one answer and needs every piece.
/// </summary>
public static class WhoDidIt
{
    /// <summary>Three for the biggest puzzle and two that do not matter.</summary>
    public const int MinClues = 5;

    private static readonly ImmutableArray<(string Hy, string En, string Ru)> Names =
    [
        ("Անի", "Ani", "Ани"), ("Արամ", "Aram", "Арам"), ("Գոռ", "Gor", "Гор"), ("Լիլիթ", "Lilit", "Лилит"),
        ("Նարեկ", "Narek", "Нарек"), ("Մարիամ", "Mariam", "Мариам"), ("Տիգրան", "Tigran", "Тигран"), ("Սոնա", "Sona", "Сона"),
        ("Դավիթ", "Davit", "Давид"), ("Էլեն", "Elen", "Элен"), ("Հայկ", "Hayk", "Айк"), ("Մանե", "Mane", "Мане"),
    ];

    /// <summary>
    /// A new puzzle with <paramref name="traits"/> clues (2 or 3), so 4 or 6 pieces that are all needed, and two that
    /// are not: a fact about the one who did it with no clue to go with it, and a clue no fact goes with.
    /// </summary>
    public static PiecePuzzle Make(Random random, int traits, ImmutableArray<Card> clues, ImmutableArray<Card> cases)
    {
        var names = Names.OrderBy(_ => random.Next()).Take(4).ToList();
        var used = clues.OrderBy(_ => random.Next()).Take(traits + 2).ToList();
        var question = cases[random.Next(cases.Length)];
        // names[0] did it. Two clues clear two people and one; three clear one each.
        int[][] cleared = traits == 2 ? [[1, 2], [3]] : [[1], [2], [3]];

        PieceText In(Lang lang)
        {
            string Name(int i) => lang switch { Lang.Hy => names[i].Hy, Lang.Ru => names[i].Ru, _ => names[i].En };
            string Fact(Card clue, params int[] who)
            {
                var facts = clue.TextFor(lang).Options;
                return who.Length == 1
                    ? PlayerSlot.Fill(facts[0], lang, Name(who[0]))
                    : PlayerSlot.Fill(facts[1], lang, And(lang, Name(who[0]), Name(who[1])));
            }
            return new(
                question.TextFor(lang).Text,
                [.. names.Select((_, i) => Name(i))],
                [.. cleared.SelectMany((who, i) => new[] { used[i].TextFor(lang).Text, Fact(used[i], who) }),
                    Fact(used[traits], 0), used[traits + 1].TextFor(lang).Text]);
        }

        return new("who", PieceKind.WhoDidIt, traits * 2, Langs.All.ToImmutableDictionary(l => l, In));
    }

    /// <summary>Two people as the subject; the card's slot adds the second one's ending.</summary>
    private static string And(Lang lang, string a, string b) => lang switch
    {
        Lang.Hy => $"{ArmenianNames.WithEnding(a, "ը", "")} և {b}",
        Lang.Ru => $"{a} и {b}",
        _ => $"{a} and {b}",
    };
}
