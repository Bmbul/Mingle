using System.Collections.Immutable;

namespace Mingle.Engine;

/// <summary>
/// Makes up "who did it" puzzles for <see cref="PieceGame"/>. Each trait has a clue about whoever did it ("wears
/// glasses") and a fact that rules people out ("Ani has never worn glasses"). Only the two together rule anyone out, so
/// a puzzle that clears three of its four suspects this way has one answer and needs every piece.
/// </summary>
public static class WhoDidIt
{
    /// <param name="Clue">About whoever did it.</param>
    /// <param name="One">The fact that rules out one person, <c>{0}</c>.</param>
    /// <param name="Two">The same about two people.</param>
    private sealed record Line(string Clue, string One, string Two);

    private sealed record Trait(Line Hy, Line En, Line Ru)
    {
        public Line In(Lang lang) => lang switch { Lang.Hy => Hy, Lang.Ru => Ru, _ => En };
    }

    /// <param name="HyThe">Armenian with the article, as the subject of a sentence.</param>
    private sealed record Name(string Hy, string HyThe, string En, string Ru)
    {
        public string In(Lang lang) => lang switch { Lang.Hy => Hy, Lang.Ru => Ru, _ => En };
        public string Subject(Lang lang) => lang == Lang.Hy ? HyThe : In(lang);
    }

    // Russian facts stay in the present tense or go without a verb, so they fit a man and a woman alike.
    private static readonly ImmutableArray<Trait> Traits =
    [
        new(new("Դա անողը կարմիր հագուստով չէր։", "{0} ամբողջ երեկո կարմիր սվիտերով էր։", "{0} ամբողջ երեկո կարմիր սվիտերներով էին։"),
            new("Whoever did it wasn't wearing red.", "{0} was in a red sweater all evening.", "{0} were both in red sweaters all evening."),
            new("На том, кто это сделал, не было ничего красного.", "{0} — весь вечер в красном свитере.", "{0} — весь вечер в красных свитерах.")),
        new(new("Ժամը ութին դեռ ամեն ինչ կարգին էր։", "{0} յոթին գնաց տուն և այլևս չվերադարձավ։", "{0} յոթին գնացին տուն և այլևս չվերադարձան։"),
            new("At eight o'clock everything was still fine.", "{0} went home at seven and didn't come back.", "{0} went home at seven and didn't come back."),
            new("В восемь часов всё ещё было в порядке.", "{0} в семь уходит домой и больше не возвращается.", "{0} в семь уходят домой и больше не возвращаются.")),
        new(new("Դա անողն առանց աթոռի հասնում է վերևի դարակին։", "{0} չի հասնում վերևի դարակին, նույնիսկ ոտնաթաթերի վրա։", "{0} չեն հասնում վերևի դարակին, նույնիսկ ոտնաթաթերի վրա։"),
            new("Whoever did it can reach the top shelf without a chair.", "{0} can't reach the top shelf, even on tiptoe.", "{0} can't reach the top shelf, even on tiptoe."),
            new("Тот, кто это сделал, достаёт до верхней полки без стула.", "{0} не достаёт до верхней полки даже на цыпочках.", "{0} не достают до верхней полки даже на цыпочках.")),
        new(new("Շունը ձայն չհանեց. դա անողին նա լավ է ճանաչում։", "{0} այստեղ առաջին անգամ է, շունը նրան չի ճանաչում։", "{0} այստեղ առաջին անգամ են, շունը նրանց չի ճանաչում։"),
            new("The dog didn't make a sound: it knows whoever did it well.", "{0} is here for the first time and is a stranger to the dog.", "{0} are here for the first time and are strangers to the dog."),
            new("Собака даже не залаяла: того, кто это сделал, она хорошо знает.", "{0} здесь впервые, для собаки это чужой человек.", "{0} здесь впервые, для собаки это чужие люди.")),
        new(new("Դա անողը պահարանի բանալի ունի։", "{0} պահարանի բանալի չունի։", "{0} պահարանի բանալի չունեն։"),
            new("Whoever did it has a key to the cupboard.", "{0} has no key to the cupboard.", "{0} have no key to the cupboard."),
            new("У того, кто это сделал, есть ключ от шкафа.", "{0} не имеет ключа от шкафа.", "{0} не имеют ключа от шкафа.")),
        new(new("Դա անողը ձախլիկ է։", "{0} աջլիկ է։", "{0} աջլիկ են։"),
            new("Whoever did it is left-handed.", "{0} is right-handed.", "{0} are both right-handed."),
            new("Тот, кто это сделал, — левша.", "{0} — правша.", "{0} — правши.")),
        new(new("Դա անողը հենց նոր էր դրսից եկել՝ թաց կոշիկներով։", "{0} ամբողջ օրը տնից դուրս չի եկել։", "{0} ամբողջ օրը տնից դուրս չեն եկել։"),
            new("Whoever did it had just come in from the rain, in wet shoes.", "{0} hadn't been outside all day.", "{0} hadn't been outside all day."),
            new("Тот, кто это сделал, только что пришёл с улицы в мокрой обуви.", "{0} весь день сидит дома и на улицу не выходит.", "{0} весь день сидят дома и на улицу не выходят.")),
        new(new("Դա անողն ակնոց է կրում։", "{0} երբեք ակնոց չի կրել։", "{0} երբեք ակնոց չեն կրել։"),
            new("Whoever did it wears glasses.", "{0} has never worn glasses.", "{0} have never worn glasses."),
            new("Тот, кто это сделал, носит очки.", "{0} не носит очки.", "{0} не носят очки.")),
        new(new("Դա անողը ֆրանսերեն երկտող է թողել։", "{0} ֆրանսերեն ոչ մի բառ չգիտի։", "{0} ֆրանսերեն ոչ մի բառ չգիտեն։"),
            new("Whoever did it left a note in French.", "{0} doesn't know a word of French.", "{0} don't know a word of French."),
            new("Тот, кто это сделал, оставил записку на французском.", "{0} не знает по-французски ни слова.", "{0} не знают по-французски ни слова.")),
        new(new("Դա անողը կատվին գրկել էր. թևքին մազեր էին մնացել։", "{0} կատվից ալերգիա ունի և երբեք չի գրկում նրան։", "{0} կատվից ալերգիա ունեն և երբեք չեն գրկում նրան։"),
            new("Whoever did it had been holding the cat: there was hair on their sleeve.", "{0} is allergic to the cat and never picks it up.", "{0} are allergic to the cat and never pick it up."),
            new("Тот, кто это сделал, держал кошку на руках: на рукаве осталась шерсть.", "{0} не берёт кошку на руки из-за аллергии.", "{0} не берут кошку на руки из-за аллергии.")),
        new(new("Դա անողն իր ճանապարհը հեռախոսով էր լուսավորել։", "{0} հեռախոսը մոռացել էր տանը։", "{0} հեռախոսները մոռացել էին տանը։"),
            new("Whoever did it lit the way with their phone.", "{0} had left their phone at home.", "{0} had both left their phones at home."),
            new("Тот, кто это сделал, светил себе телефоном.", "{0} сегодня без телефона.", "{0} сегодня без телефонов.")),
    ];

    private static readonly ImmutableArray<(string Hy, string En, string Ru)> Cases =
    [
        ("Ո՞վ կերավ տորթի վերջին կտորը։", "Who ate the last piece of cake?", "Кто съел последний кусок торта?"),
        ("Ո՞վ կոտրեց ծաղկամանը։", "Who broke the vase?", "Кто разбил вазу?"),
        ("Ո՞վ թաքցրեց հեռուստացույցի վահանակը։", "Who hid the TV remote?", "Кто спрятал пульт от телевизора?"),
        ("Ո՞վ բաց թողեց թութակին։", "Who let the parrot out?", "Кто выпустил попугая?"),
        ("Ո՞վ խմեց տատիկի սուրճը։", "Who drank Grandma's coffee?", "Кто выпил бабушкин кофе?"),
        ("Ո՞վ դիմանկարին բեղեր նկարեց։", "Who drew a moustache on the portrait?", "Кто пририсовал портрету усы?"),
        ("Ո՞վ վերցրեց մեքենայի բանալիները։", "Who took the car keys?", "Кто взял ключи от машины?"),
        ("Ո՞վ բացեց նվերը ժամանակից շուտ։", "Who opened the present early?", "Кто раньше времени открыл подарок?"),
        ("Ո՞վ կերավ ամբողջ մուրաբան։", "Who finished all the jam?", "Кто съел всё варенье?"),
        ("Ո՞վ քանդեց փազլը։", "Who broke up the jigsaw puzzle?", "Кто разобрал пазл?"),
    ];

    private static readonly ImmutableArray<Name> Names =
    [
        new("Անի", "Անին", "Ani", "Ани"), new("Արամ", "Արամը", "Aram", "Арам"), new("Գոռ", "Գոռը", "Gor", "Гор"),
        new("Լիլիթ", "Լիլիթը", "Lilit", "Лилит"), new("Նարեկ", "Նարեկը", "Narek", "Нарек"), new("Մարիամ", "Մարիամը", "Mariam", "Мариам"),
        new("Տիգրան", "Տիգրանը", "Tigran", "Тигран"), new("Սոնա", "Սոնան", "Sona", "Сона"), new("Դավիթ", "Դավիթը", "Davit", "Давид"),
        new("Էլեն", "Էլենը", "Elen", "Элен"), new("Հայկ", "Հայկը", "Hayk", "Айк"), new("Մանե", "Մանեն", "Mane", "Мане"),
    ];

    /// <summary>
    /// A new puzzle with <paramref name="traits"/> traits (2 or 3), so 4 or 6 pieces that are all needed, and two that
    /// are not: a fact about the one who did it with no clue to go with it, and a clue no fact goes with.
    /// </summary>
    public static PiecePuzzle Make(Random random, int traits)
    {
        var names = Names.OrderBy(_ => random.Next()).Take(4).ToList();
        var used = Traits.OrderBy(_ => random.Next()).Take(traits + 2).ToList();
        var question = Cases[random.Next(Cases.Length)];
        // names[0] did it. Two traits clear two people and one; three clear one each.
        int[][] cleared = traits == 2 ? [[1, 2], [3]] : [[1], [2], [3]];

        PieceText In(Lang lang)
        {
            string Fact(Trait trait, params int[] who) => who.Length == 1
                ? string.Format(trait.In(lang).One, names[who[0]].Subject(lang))
                : string.Format(trait.In(lang).Two, $"{names[who[0]].Subject(lang)}{And(lang)}{names[who[1]].Subject(lang)}");
            return new(
                lang switch { Lang.Hy => question.Hy, Lang.Ru => question.Ru, _ => question.En },
                [.. names.Select(n => n.In(lang))],
                [.. cleared.SelectMany((who, i) => new[] { used[i].In(lang).Clue, Fact(used[i], who) }),
                    Fact(used[traits], 0), used[traits + 1].In(lang).Clue]);
        }

        return new("who", PieceKind.WhoDidIt, traits * 2, Langs.All.ToImmutableDictionary(l => l, In));
    }

    private static string And(Lang lang) => lang switch { Lang.Hy => " և ", Lang.Ru => " и ", _ => " and " };
}
