using System.Collections.Immutable;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Mingle.DAL.Content;
using Mingle.DAL.Seeding;
using Mingle.Engine;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <summary>
    /// The first weekly prize, from 14 December 2026: New Year words for Alias and New Year «Ես երբեք…» cards. Ids follow
    /// the order: only add at the end.
    /// </summary>
    [DbContext(typeof(MingleDbContext))]
    [Migration("20261214175500_AddNewYearPrize")]
    public sealed class AddNewYearPrize : ContentMigration
    {
        public override ContentChange Content() => new()
        {
            Decks =
            [
                Deck("alias-newyear", en: "Alias: New Year", hy: "Ալիաս՝ Նոր տարի", ru: "Алиас: Новый год",
                    [.. Words(Lang.Hy, Hy), .. Words(Lang.Ru, Ru), .. Words(Lang.En, En)]),
                Deck("never-newyear", en: "Never have I ever: New Year", hy: "Ես երբեք…՝ Նոր տարի", ru: "Я никогда не…: Новый год",
                    [.. Never.ReplaceLineEndings("\n").Split('\n').Select((line, i) =>
                    {
                        var c = line.Split(" | ");
                        return Card($"never-newyear-{i + 1:00}", "never", int.Parse(c[0]), ["funny"], hy: c[1], ru: c[2], en: c[3]);
                    })]),
            ],
        };

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            base.Up(migrationBuilder);
            migrationBuilder.Sql($"""
                INSERT INTO prize_pairs (id, starts_on, first_deck_id, second_deck_id)
                VALUES ('{StableId.For("prize", "newyear")}', '2026-12-14', '{StableId.For("deck", "alias-newyear")}', '{StableId.For("deck", "never-newyear")}')
                ON CONFLICT DO NOTHING
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"DELETE FROM prize_choices WHERE pair_id = '{StableId.For("prize", "newyear")}'");
            migrationBuilder.Sql($"DELETE FROM prize_pairs WHERE id = '{StableId.For("prize", "newyear")}'");
            base.Down(migrationBuilder);
        }

        private static IEnumerable<Engine.Card> Words(Lang lang, string words) =>
            words.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select((w, i) => new Engine.Card($"als-newyear-{lang.Code()}-{i + 1:000}", "alias", 1, [],
                    ImmutableDictionary<Lang, CardText>.Empty.Add(lang, new CardText(w))));

        /// <summary>Depth | Armenian | Russian | English.</summary>
        private const string Never = """
            1 | Ես երբեք Նոր տարվա գիշերը տասներկուսից շուտ չեմ քնել | Мне ни разу не доводилось уснуть в новогоднюю ночь ещё до двенадцати | I have never fallen asleep before midnight on New Year's Eve
            1 | Ես երբեք տոնական խոզի բուդից նախօրոք թաքուն կտոր չեմ կտրել | Мне ни разу не доводилось тайком отрезать кусок праздничного окорока раньше времени | I have never secretly cut a piece of the holiday ham ahead of time
            1 | Ես երբեք չեմ խոստացել, որ հունվարից մարզասրահ եմ գնալու, ու մեկ շաբաթում մոռացել | Мне ни разу не доводилось пообещать с января ходить в зал и через неделю забыть | I have never promised to go to the gym from January and forgotten within a week
            1 | Ես երբեք ինձ համար թաքցրած նվերը նախօրոք չեմ գտել | Мне ни разу не доводилось заранее найти спрятанный для меня подарок | I have never found a hidden present before I was supposed to
            1 | Ես երբեք նվերը թաքուն չեմ բացել ու նորից փաթաթել | Мне ни разу не доводилось тайком открыть подарок и завернуть его обратно | I have never opened a present in secret and wrapped it up again
            1 | Ես երբեք Ձմեռ պապին ձայնից կամ կոշիկներից չեմ ճանաչել | Мне ни разу не доводилось узнать Деда Мороза по голосу или ботинкам | I have never recognised Santa by his voice or his shoes
            1 | Ես երբեք Ձմեռ պապի մորուքը չեմ քաշել | Мне ни разу не доводилось дёрнуть Деда Мороза за бороду | I have never pulled Santa's beard
            1 | Ես երբեք Ձմեռ պապի կամ Ձյունանուշի շորեր չեմ հագել | Мне ни разу не доводилось наряжаться Дедом Морозом или Снегурочкой | I have never dressed up as Santa or the Snow Maiden
            1 | Ես երբեք Ձմեռ պապին նամակ չեմ գրել | Мне ни разу не доводилось писать письмо Деду Морозу | I have never written a letter to Santa
            1 | Ես երբեք Ձմեռ պապի մոտ ոտանավորի բառերը չեմ մոռացել | Мне ни разу не доводилось забыть стишок прямо перед Дедом Морозом | I have never forgotten my poem in front of Santa
            1 | Ես երբեք տոնածառը չեմ գցել | Мне ни разу не доводилось уронить ёлку | I have never knocked over a Christmas tree
            1 | Ես երբեք տոնածառը մինչև մարտ չեմ պահել | Мне ни разу не доводилось держать ёлку дома до марта | I have never kept the Christmas tree up until March
            1 | Ես երբեք հունվարի մեկին երեկվա օլիվիեով չեմ նախաճաշել | Мне ни разу не доводилось завтракать первого января вчерашним оливье | I have never had last night's salad for breakfast on January 1st
            1 | Ես երբեք մի գիշերում հինգ տան սեղան չեմ նստել | Мне ни разу не доводилось посидеть за столом в пяти домах за одну ночь | I have never sat down to eat in five homes in one night
            1 | Ես երբեք հյուր գնալիս չեմ ասել «կուշտ եմ» ու երկու ափսե կերել | Мне ни разу не доводилось сказать в гостях «я не хочу есть» и съесть две тарелки | I have never said "I'm full" as a guest and then eaten two plates
            1 | Ես երբեք շամպայնի խցանով բան չեմ կոտրել | Мне ни разу не доводилось разбить что-нибудь пробкой от шампанского | I have never broken something with a champagne cork
            1 | Ես երբեք տասներկուսին չեմ մոռացել երազանք պահել | Мне ни разу не доводилось забыть загадать желание в полночь | I have never forgotten to make a wish at midnight
            2 | Ես երբեք մի քանի տարի անընդմեջ նույն երազանքը չեմ պահել | Мне ни разу не доводилось загадывать одно и то же желание несколько лет подряд | I have never made the same wish several years in a row
            3 | Ես երբեք Նոր տարվա գիշերը նախկինիս չեմ շնորհավորել | Мне ни разу не доводилось поздравить в новогоднюю ночь кого-то из бывших | I have never wished an ex a happy New Year on the night itself
            3 | Ես երբեք ուղիղ տասներկուսին ոչ մեկի չեմ համբուրել | Мне ни разу не доводилось целоваться ровно в полночь | I have never kissed someone right at midnight
            2 | Ես երբեք Նոր տարին լրիվ մենակ չեմ դիմավորել | Мне ни разу не доводилось встречать Новый год в полном одиночестве | I have never spent New Year's Eve completely alone
            1 | Ես երբեք Նոր տարին ուրիշ երկրում չեմ դիմավորել | Мне ни разу не доводилось встречать Новый год в другой стране | I have never spent New Year's Eve in another country
            2 | Ես երբեք Նոր տարվա գիշերը լաց չեմ եղել | Мне ни разу не доводилось плакать в новогоднюю ночь | I have never cried on New Year's night
            1 | Ես երբեք նույն շնորհավորանքը բոլորին չեմ ուղարկել | Мне ни разу не доводилось разослать всем одно и то же поздравление | I have never sent the same New Year message to everyone
            1 | Ես երբեք շնորհավորանքին չեմ պատասխանել՝ չիմանալով, թե ով է գրել | Мне ни разу не доводилось ответить на поздравление, не зная, кто его прислал | I have never replied to New Year wishes without knowing who had sent them
            1 | Ես երբեք նվերը չեմ գնել դեկտեմբերի 31-ին, խանութի փակվելուց առաջ | Мне ни разу не доводилось покупать подарок 31 декабря перед самым закрытием магазина | I have never bought a present on December 31st just before the shop closed
            1 | Ես երբեք ուրիշի համար նվեր չեմ գնել ու ինձ պահել | Мне ни разу не доводилось купить кому-то подарок и оставить его себе | I have never bought a present for someone and kept it
            1 | Ես երբեք մի տոնի երկու նույն նվերը չեմ ստացել | Мне ни разу не доводилось получить два одинаковых подарка на один праздник | I have never got two identical presents on the same holiday
            1 | Ես երբեք բենգալյան կրակով շոր կամ սփռոց չեմ վառել | Мне ни разу не доводилось прожечь бенгальским огнём одежду или скатерть | I have never burned my clothes or the tablecloth with a sparkler
            1 | Ես երբեք սառույցի վրա սայթաքելիս անծանոթից չեմ կառչել | Мне ни разу не доводилось поскользнуться на льду и схватиться за незнакомого человека | I have never slipped on the ice and grabbed a stranger
            1 | Ես երբեք լեզուս սառած երկաթին չեմ կպցրել | Мне ни разу не доводилось лизнуть железку на морозе | I have never put my tongue on frozen metal
            1 | Ես երբեք ձնագնդիով սխալ մարդու չեմ խփել | Мне ни разу не доводилось попасть снежком не в того человека | I have never hit the wrong person with a snowball
            2 | Ես երբեք մինչև հունվարի հինգը ամբողջ փողս չեմ ծախսել | Мне ни разу не доводилось потратить все деньги к пятому января | I have never spent all my money by January 5th
            1 | Ես երբեք տոներին չեմ մոռացել, թե շաբաթվա ինչ օր է | Мне ни разу не доводилось забыть на праздниках, какой сегодня день недели | I have never forgotten what day it was during the holidays
            1 | Ես երբեք չեմ ձևացրել, թե տանը չեմ, երբ հյուրեր են եկել | Мне ни разу не доводилось притвориться, что дома никого нет, когда пришли гости | I have never pretended nobody was home when guests came
            1 | Ես երբեք մամայիս եփածը որպես իմը չեմ ներկայացրել | Мне ни разу не доводилось выдать мамину еду за свою | I have never passed off my mum's cooking as my own
            3 | Ես երբեք կորպորատիվից հետո չեմ ամաչել գործի գնալ | Мне ни разу не доводилось стыдиться выйти на работу после корпоратива | I have never been embarrassed to go to work after the office party
            1 | Ես երբեք տոներից հետո կշեռքին կանգնելուց չեմ վախեցել | Мне ни разу не доводилось бояться встать на весы после праздников | I have never been afraid to step on the scales after the holidays
            1 | Ես երբեք առավոտվա հինգին խաշի չեմ գնացել | Мне ни разу не доводилось поехать на хаш в пять утра | I have never gone out for khash at five in the morning
            1 | Ես երբեք հունվարի մեկին մինչև երեկո չեմ քնել | Мне ни разу не доводилось проспать первого января до самого вечера | I have never slept until the evening on January 1st
            """;

        private const string Hy = """
            տոնածառ, նվերների պարկ, հրավառություն, բենգալյան կրակ, ճայթրուկ, ամանորյա սեղան, խոզի բուդ, պասուց տոլմա, օլիվիե, բլինչիկ,
            անուշապուր, տարեհաց, գոզինախ, շամպայնի խցան, կեսգիշեր, երազանք, տարվա խոստում, օրացույց, հունվար, դեկտեմբեր,
            տարեվերջ, ձնեմարդ, ձնագնդի, փաթիլ, սառնամանիք, սառցալեզվակ, մերկասառույց, ձնաբուք, սահադաշտ, ճոպանուղի,
            ձեռնոց, շարֆ, տաք գուլպա, տաք շոկոլադ, մեղրաբլիթ, մանդարինի կլեպ, լուսաշղթա, տոնածառի խաղալիք, եղևնի, զանգակ,
            թզուկ, մորուք, կարնավալ, Ձմեռ պապի նամակ, նվերի տուփ, ժապավեն, բացիկ, շնորհավորանք, հյուր, տատիկի տուն,
            տոնավաճառ, երեկվա ճաշ, պարգևավճար, գաղտնի Սանտա, հեքիաթ, կախարդանք, հրաշք, բախտ, գուշակություն, Սուրբ Ծնունդ,
            տոնական զգեստ, կոնֆետի, փուչիկ, ձյուն մաքրել, ձմեռային անվադող, կորպորատիվ, վերջին րոպեի նվեր, զեղչ, պահարանում թաքցնել, երկար քուն,
            հետհաշվարկ, հյուրասիրություն, ձնահյուս, բևեռ, իգլու, սառած քիթ, վերարկու, մուշտակ, տաք թեյ, սառույց,
            ոտանավոր, շուրջպար, կատակերգություն, մաղթանք, չրեղեն, պայթուցիկ, լույսերի փառատոն, ձմեռային քուն, մոմերի լույս, տոնական տրամադրություն,
            նոր օրագիր, նվեր փաթաթել, ձյունե ամրոց, Ծաղկաձոր, առաջին ձյուն, ծիծաղելի սվիտեր, տոնածառի աստղ, ամանների սար, հունվարի մեկ, ձյունե հրեշտակ,
            ամանորյա ֆիլմ, ձեռագործ նվեր
            """;

        private const string Ru = """
            ёлка, мешок подарков, фейерверк, бенгальский огонь, хлопушка, новогодний стол, селёдка под шубой, мандариновая кожура, пробка от шампанского, бой курантов,
            полночь, желание, новогоднее обещание, календарь, январь, декабрь, конец года, снеговик, снежок, снежинка,
            мороз, сосулька, гололёд, метель, каток, канатная дорога, варежка, шарф, тёплые носки, камин,
            горячий шоколад, глинтвейн, гирлянда, ёлочная игрушка, ель, колокольчик, гном, дымоход, борода, письмо Деду Морозу,
            подарочная коробка, лента, открытка, поздравление, гость, бабушкин дом, ярмарка, каникулы, вчерашний салат, премия,
            тайный Санта, сказка, волшебство, чудо, удача, гадание, Рождество, праздничное платье, конфетти, воздушный шарик,
            чистить снег, зимняя резина, пробка на дороге, корпоратив, скидка, долгий сон, обратный отсчёт, угощение, лавина, полюс,
            иглу, красный нос, пальто, шуба, горячий чай, лёд, стишок, хоровод, комедия, серпантин,
            сугроб, валенки, снежная королева, зимняя спячка, прорубь, Ирония судьбы, Щелкунчик, утренник, новый ежедневник, сухофрукты,
            первое января, оленья упряжка, мишура, упаковать подарок, праздничное настроение, первый снег, снежная крепость, гора посуды, смешной свитер, новогодний фильм,
            звезда на ёлке, снежный ангел, подарок своими руками, термометр
            """;

        private const string En = """
            Christmas tree, snow maiden, sack of presents, fireworks, sparkler, party popper, New Year dinner, roast ham, mulled wine, champagne cork,
            midnight, wish, resolution, calendar, January, December, end of the year, snowman, snowball, snowflake,
            frost, icicle, black ice, blizzard, ice rink, ice skates, ski lift, mitten, scarf, woolly hat,
            warm socks, fireplace, hot chocolate, fairy lights, bauble, fir tree, jingle bell, reindeer, elf, beard,
            letter to Santa, gift box, ribbon, greeting card, good wishes, guest, grandma's house, Christmas market, holidays, leftovers,
            bonus, secret Santa, fairy tale, magic, miracle, luck, fortune telling, Christmas, party dress, confetti,
            balloon, shovelling snow, winter tyres, office party, sale, long sleep, countdown, avalanche, igloo, red nose,
            overcoat, fur coat, hot tea, ice, poem, comedy, snowdrift, Snow Queen, hibernation, Nutcracker,
            new diary, dried fruit, tinsel, wrapping paper, mistletoe, stocking, sleigh, turkey, hangover, snow angel,
            ugly sweater, carol, eggnog, gift receipt, star on the tree, wreath, hide a present, snow fort, first snow, pile of dishes,
            New Year film, handmade present, ski resort, party hat, first of January
            """;
    }
}
