using System.Collections.Immutable;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Mingle.DAL.Content;
using Mingle.Engine;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <summary>
    /// Alias's three decks. The words are picked for each language, not translated, so every card has one language.
    /// A card's id holds its place in the list: to change a deck later, only add words at the end.
    /// </summary>
    [DbContext(typeof(MingleDbContext))]
    [Migration("20261212132920_AddAliasDecks")]
    public sealed class AddAliasDecks : ContentMigration
    {
        public override ContentChange Content() => new()
        {
            Decks =
            [
                Deck("alias-easy", en: "Alias: easy words", hy: "Ալիաս՝ հեշտ բառեր", ru: "Алиас: лёгкие слова",
                    [.. Words("easy", 1, Lang.Hy, EasyHy), .. Words("easy", 1, Lang.Ru, EasyRu), .. Words("easy", 1, Lang.En, EasyEn)]),
                Deck("alias-medium", en: "Alias: medium words", hy: "Ալիաս՝ միջին բառեր", ru: "Алиас: средние слова",
                    [.. Words("medium", 2, Lang.Hy, MediumHy), .. Words("medium", 2, Lang.Ru, MediumRu), .. Words("medium", 2, Lang.En, MediumEn)]),
                Deck("alias-hard", en: "Alias: hard words", hy: "Ալիաս՝ դժվար բառեր", ru: "Алиас: сложные слова",
                    [.. Words("hard", 3, Lang.Hy, HardHy), .. Words("hard", 3, Lang.Ru, HardRu), .. Words("hard", 3, Lang.En, HardEn)]),
            ],
        };

        private static IEnumerable<Engine.Card> Words(string deck, int depth, Lang lang, string words) =>
            words.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select((w, i) => new Engine.Card($"als-{deck}-{lang.Code()}-{i + 1:000}", "alias", depth, [],
                    ImmutableDictionary<Lang, CardText>.Empty.Add(lang, new CardText(w))));

        private const string EasyHy = """
            խնձոր, արև, տուն, կատու, շուն, ձյուն, գիրք, դպրոց, ուսուցիչ, բժիշկ, մեքենա, ինքնաթիռ, գնացք, հեծանիվ, նավ,
            ծով, լիճ, գետ, լեռ, անտառ, ծաղիկ, ծառ, թռչուն, ձի, կով, ոչխար, արջ, գայլ, աղվես, նապաստակ,
            փիղ, առյուծ, կապիկ, օձ, ձուկ, մեղու, թիթեռ, սարդ, հաց, պանիր, կաթ, մեղր, ձու, միս, աղ,
            շաքար, պաղպաղակ, տորթ, շոկոլադ, սուրճ, թեյ, ջուր, խաղող, ծիրան, նուռ, ձմերուկ, կարտոֆիլ, լոլիկ, վարունգ, սոխ,
            խորոված, լավաշ, սեղան, աթոռ, մահճակալ, պատուհան, դուռ, բանալի, հայելի, սառնարան, հեռուստացույց, հեռախոս, համակարգիչ, ժամացույց, լամպ,
            բարձ, վերմակ, օճառ, սանր, ատամ, քիթ, ականջ, մազ, սիրտ, գլխարկ, կոշիկ, շապիկ, ակնոց, անձրևանոց, պայուսակ,
            մատիտ, մկրատ, գնդակ, տիկնիկ, կիթառ, դաշնամուր, թագավոր, արքայադուստր, ձմեռ, ամառ, ծիածան, աստղ
            """;

        private const string EasyRu = """
            яблоко, солнце, дом, кошка, собака, снег, книга, школа, учитель, врач, машина, самолёт, поезд, велосипед, корабль,
            море, озеро, река, гора, лес, цветок, дерево, птица, лошадь, корова, медведь, волк, лиса, заяц, слон,
            лев, обезьяна, змея, рыба, пчела, бабочка, паук, хлеб, сыр, молоко, мёд, яйцо, мясо, соль, сахар,
            мороженое, торт, шоколад, кофе, чай, вода, виноград, арбуз, банан, картошка, помидор, огурец, лук, суп, пельмени,
            стол, стул, кровать, окно, дверь, ключ, зеркало, холодильник, телевизор, телефон, компьютер, часы, лампа, подушка, одеяло,
            мыло, расчёска, зуб, нос, ухо, волосы, сердце, шапка, ботинки, рубашка, очки, зонт, сумка, карандаш, ножницы,
            мяч, кукла, гитара, пианино, король, принцесса, зима, лето, радуга, звезда
            """;

        private const string EasyEn = """
            apple, sun, house, cat, dog, snow, book, school, teacher, doctor, car, plane, train, bicycle, ship,
            sea, lake, river, mountain, forest, flower, tree, bird, horse, cow, bear, wolf, fox, rabbit, elephant,
            lion, monkey, snake, fish, bee, butterfly, spider, bread, cheese, milk, honey, egg, meat, salt, sugar,
            ice cream, cake, chocolate, coffee, tea, water, grapes, watermelon, banana, potato, tomato, cucumber, onion, soup, pizza,
            table, chair, bed, window, door, key, mirror, fridge, television, phone, computer, clock, lamp, pillow, blanket,
            soap, comb, tooth, nose, ear, hair, heart, hat, shoe, shirt, glasses, umbrella, bag, pencil, scissors,
            ball, doll, guitar, piano, king, princess, winter, summer, rainbow, star
            """;

        private const string MediumHy = """
            հարսանիք, ծնունդ, փեսա, հարս, զոքանչ, հարևան, տաքսի, խցանում, օդանավակայան, անձնագիր, ճամպրուկ, վիզա, հյուրանոց, զբոսաշրջիկ, քարտեզ,
            տոմս, արձակուրդ, լողափ, արևայրուք, փրկարար, հրշեջ, ոստիկան, դատավոր, փաստաբան, լրագրող, դերասան, ռեժիսոր, երգիչ, նկարիչ, խոհարար,
            մատուցող, վարսավիր, ատամնաբույժ, վիրաբույժ, օդաչու, տիեզերագնաց, լուսանկար, սելֆի, գովազդ, գաղտնաբառ, լիցքավորիչ, ականջակալ, տեսախաղ, կինոթատրոն, թանգարան,
            գրադարան, կրկես, համերգ, պարահանդես, դիմակ, կախարդ, ուրվական, վամպիր, գանձ, ծովահեն, կղզի, հրաբուխ, երկրաշարժ, փոթորիկ, ջրվեժ,
            անապատ, սառցաբեկոր, քարանձավ, վրան, խարույկ, քնապարկ, կողմնացույց, շախմատ, նարդի, դարպասապահ, մրցավար, մարզիչ, մարաթոն, մեդալ, լողավազան,
            վերելակ, պատշգամբ, նկուղ, տանիք, ծխնելույզ, վարկ, աշխատավարձ, տնօրեն, հարցազրույց, ժողով, զարթուցիչ, անքնություն, երազ, գրիպ, դեղատուն,
            դիետա, բաղադրատոմս, համեմունք, տոլմա, խաշ, կենաց, թամադա, գինի, կոնյակ, դուդուկ, խաչքար, գաթա
            """;

        private const string MediumRu = """
            свадьба, день рождения, жених, невеста, тёща, сосед, такси, пробка, аэропорт, паспорт, чемодан, виза, гостиница, турист, карта,
            билет, отпуск, пляж, загар, спасатель, пожарный, полицейский, судья, адвокат, журналист, актёр, режиссёр, певец, художник, повар,
            официант, парикмахер, стоматолог, хирург, пилот, космонавт, фотография, селфи, реклама, пароль, зарядка, наушники, видеоигра, кинотеатр, музей,
            библиотека, цирк, концерт, карнавал, маска, волшебник, привидение, вампир, сокровище, пират, остров, вулкан, землетрясение, ураган, водопад,
            пустыня, айсберг, пещера, палатка, костёр, спальник, компас, шахматы, вратарь, тренер, марафон, медаль, бассейн, лифт, балкон,
            подвал, крыша, труба, кредит, зарплата, начальник, собеседование, совещание, будильник, бессонница, сон, грипп, аптека, диета, рецепт,
            специи, шашлык, баня, тост, самовар, матрёшка, дача, электричка, светофор, перекрёсток
            """;

        private const string MediumEn = """
            wedding, birthday, groom, bride, mother-in-law, neighbour, taxi, traffic jam, airport, passport, suitcase, visa, hotel, tourist, map,
            ticket, holiday, beach, suntan, lifeguard, firefighter, police officer, judge, lawyer, journalist, actor, director, singer, painter, chef,
            waiter, hairdresser, dentist, surgeon, pilot, astronaut, photograph, selfie, advert, password, charger, headphones, video game, cinema, museum,
            library, circus, concert, carnival, mask, wizard, ghost, vampire, treasure, pirate, island, volcano, earthquake, hurricane, waterfall,
            desert, iceberg, cave, tent, campfire, sleeping bag, compass, chess, goalkeeper, referee, coach, marathon, medal, swimming pool, lift,
            balcony, basement, roof, chimney, loan, salary, boss, job interview, meeting, alarm clock, insomnia, dream, flu, pharmacy, diet,
            recipe, spice, barbecue, toast, picnic, lighthouse, crossroads, traffic light, babysitter, magnet
            """;

        private const string HardHy = """
            խիղճ, համբերություն, նախանձ, հպարտություն, կարոտ, հիասթափություն, երախտագիտություն, վստահություն, դավաճանություն, ազատություն, արդարություն, ճակատագիր, պատահականություն, հավերժություն, լռություն,
            ներշնչանք, փոխզիջում, նախապաշարմունք, սնահավատություն, քաղաքավարություն, հեգնանք, բամբասանք, գաղտնիք, խոստում, սուտ, կեղծավոր, ժլատ, ծույլ, ինքնահավան, լավատես,
            հոռետես, ամաչկոտ, ձանձրույթ, հետաքրքրասիրություն, հմայք, կասկած, զղջում, ներում, ինտուիցիա, տրամաբանություն, փիլիսոփայություն, հոգեբանություն, տնտեսություն, գնաճ, ժողովրդավարություն,
            ընդդիմություն, հեղափոխություն, սահմանադրություն, դիվանագիտություն, ձգողականություն, արագացում, մոլեկուլ, էվոլյուցիա, կլիմա, խավարում, հորիզոն, անսահմանություն, հավասարում, ստվեր, արձագանք,
            հակասություն, պարադոքս, առակ, ասացվածք, հանգ, բարբառ, թարգմանություն, հիմն, սիմֆոնիա, իմպրովիզացիա, գլուխգործոց, ժառանգություն, ավանդույթ, նորաձևություն, կարիերա,
            սթրես, վերջնաժամկետ, բյուրոկրատիա, կաշառք, շահույթ, սնանկություն, ներդրում, երաշխիք, վկա, ալիբի, պատանդ, ծուղակ, դեժավյու, տելեպատիա, կարմա,
            գլուխ գովել, սիրտ շահել, ծաղրի առարկա, շրջադարձ, հաջողություն, տպավորություն, սովորություն, թուլություն, հեղինակություն, պատասխանատվություն
            """;

        private const string HardRu = """
            совесть, терпение, зависть, гордость, тоска, разочарование, благодарность, доверие, предательство, свобода, справедливость, судьба, случайность, вечность, тишина,
            вдохновение, компромисс, предрассудок, суеверие, вежливость, ирония, сплетня, тайна, обещание, ложь, лицемер, скряга, лентяй, выскочка, оптимист,
            пессимист, скромность, скука, любопытство, обаяние, сомнение, раскаяние, прощение, интуиция, логика, философия, психология, экономика, инфляция, демократия,
            оппозиция, революция, конституция, дипломатия, гравитация, ускорение, молекула, эволюция, климат, затмение, горизонт, бесконечность, уравнение, тень, эхо,
            противоречие, парадокс, басня, пословица, рифма, диалект, перевод, гимн, симфония, импровизация, шедевр, наследство, традиция, мода, карьера,
            стресс, дедлайн, бюрократия, взятка, прибыль, банкротство, инвестиция, гарантия, свидетель, алиби, заложник, ловушка, дежавю, телепатия, карма,
            медвежья услуга, белая ворона, золотая середина, вишенка на торте, привычка, слабость, репутация, ответственность, ностальгия, авантюра
            """;

        private const string HardEn = """
            conscience, patience, envy, pride, longing, disappointment, gratitude, trust, betrayal, freedom, justice, fate, coincidence, eternity, silence,
            inspiration, compromise, prejudice, superstition, politeness, irony, gossip, secret, promise, lie, hypocrite, miser, couch potato, show-off, optimist,
            pessimist, modesty, boredom, curiosity, charm, doubt, regret, forgiveness, intuition, logic, philosophy, psychology, economy, inflation, democracy,
            opposition, revolution, constitution, diplomacy, gravity, acceleration, molecule, evolution, climate, eclipse, horizon, infinity, equation, shadow, echo,
            contradiction, paradox, fable, proverb, rhyme, dialect, translation, anthem, symphony, improvisation, masterpiece, inheritance, tradition, fashion, career,
            stress, deadline, bureaucracy, bribe, profit, bankruptcy, investment, guarantee, witness, alibi, hostage, trap, déjà vu, telepathy, karma,
            black sheep, white lie, small talk, second chance, habit, weakness, reputation, responsibility, nostalgia, procrastination
            """;
    }
}
