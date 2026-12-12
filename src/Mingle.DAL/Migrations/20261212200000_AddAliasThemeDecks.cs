using System.Collections.Immutable;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Mingle.DAL.Content;
using Mingle.Engine;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <summary>
    /// Ten more Alias decks by theme, 100 words in each language. No word is in two Alias decks.
    /// A card's id holds its place in the list: to change a deck later, only add words at the end.
    /// </summary>
    [DbContext(typeof(MingleDbContext))]
    [Migration("20261212200000_AddAliasThemeDecks")]
    public sealed class AddAliasThemeDecks : ContentMigration
    {
        public override ContentChange Content() => new()
        {
            Decks =
            [
                Deck("alias-food", en: "Alias: food", hy: "Ալիաս՝ ուտելիք", ru: "Алиас: еда",
                    [.. Words("food", 1, Lang.Hy, FoodHy), .. Words("food", 1, Lang.Ru, FoodRu), .. Words("food", 1, Lang.En, FoodEn)]),
                Deck("alias-animals", en: "Alias: animals", hy: "Ալիաս՝ կենդանիներ", ru: "Алиас: животные",
                    [.. Words("animals", 1, Lang.Hy, AnimalsHy), .. Words("animals", 1, Lang.Ru, AnimalsRu), .. Words("animals", 1, Lang.En, AnimalsEn)]),
                Deck("alias-home", en: "Alias: things at home", hy: "Ալիաս՝ տան իրեր", ru: "Алиас: вещи в доме",
                    [.. Words("home", 1, Lang.Hy, HomeHy), .. Words("home", 1, Lang.Ru, HomeRu), .. Words("home", 1, Lang.En, HomeEn)]),
                Deck("alias-actions", en: "Alias: actions", hy: "Ալիաս՝ բայեր", ru: "Алиас: действия",
                    [.. Words("actions", 1, Lang.Hy, ActionsHy), .. Words("actions", 1, Lang.Ru, ActionsRu), .. Words("actions", 1, Lang.En, ActionsEn)]),
                Deck("alias-jobs", en: "Alias: jobs", hy: "Ալիաս՝ աշխատանք", ru: "Алиас: профессии",
                    [.. Words("jobs", 2, Lang.Hy, JobsHy), .. Words("jobs", 2, Lang.Ru, JobsRu), .. Words("jobs", 2, Lang.En, JobsEn)]),
                Deck("alias-sport", en: "Alias: sport and hobbies", hy: "Ալիաս՝ սպորտ և ժամանց", ru: "Алиас: спорт и хобби",
                    [.. Words("sport", 2, Lang.Hy, SportHy), .. Words("sport", 2, Lang.Ru, SportRu), .. Words("sport", 2, Lang.En, SportEn)]),
                Deck("alias-places", en: "Alias: around the world", hy: "Ալիաս՝ աշխարհով մեկ", ru: "Алиас: вокруг света",
                    [.. Words("places", 2, Lang.Hy, PlacesHy), .. Words("places", 2, Lang.Ru, PlacesRu), .. Words("places", 2, Lang.En, PlacesEn)]),
                Deck("alias-heroes", en: "Alias: heroes and stars", hy: "Ալիաս՝ հերոսներ և աստղեր", ru: "Алиас: герои и звёзды",
                    [.. Words("heroes", 2, Lang.Hy, HeroesHy), .. Words("heroes", 2, Lang.Ru, HeroesRu), .. Words("heroes", 2, Lang.En, HeroesEn)]),
                Deck("alias-love", en: "Alias: love and family", hy: "Ալիաս՝ սեր և ընտանիք", ru: "Алиас: любовь и семья",
                    [.. Words("love", 2, Lang.Hy, LoveHy), .. Words("love", 2, Lang.Ru, LoveRu), .. Words("love", 2, Lang.En, LoveEn)]),
                Deck("alias-internet", en: "Alias: internet and gadgets", hy: "Ալիաս՝ ինտերնետ և տեխնիկա", ru: "Алиас: интернет и техника",
                    [.. Words("internet", 2, Lang.Hy, InternetHy), .. Words("internet", 2, Lang.Ru, InternetRu), .. Words("internet", 2, Lang.En, InternetEn)]),
            ],
        };

        private static IEnumerable<Engine.Card> Words(string deck, int depth, Lang lang, string words) =>
            words.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select((w, i) => new Engine.Card($"als-{deck}-{lang.Code()}-{i + 1:000}", "alias", depth, [],
                    ImmutableDictionary<Lang, CardText>.Empty.Add(lang, new CardText(w))));

        private const string FoodHy = """
            բանան, նարինջ, մանդարին, կիտրոն, դեղձ, տանձ, սալոր, բալ, կեռաս, ելակ,
            ազնվամորի, սեխ, թուզ, արմավ, անանաս, կիվի, մանգո, ավոկադո, հոն, թութ,
            սերկևիլ, սխտոր, գազար, կաղամբ, բազուկ, սմբուկ, բիբար, դդում, եգիպտացորեն, սունկ,
            բողկ, սպանախ, ոլոռ, լոբի, ոսպ, բրինձ, հնդկաձավար, մակարոն, պիցցա, բուրգեր,
            շաուրմա, սուշի, հոթ դոգ, լահմաջո, խինկալի, խաչապուրի, պելմեն, բորշչ, սպաս, հարիսա,
            ղափամա, խաշլամա, քյուֆթա, բաստուրմա, սուջուխ, երշիկ, խավիար, իշխան, ձվածեղ, աղցան,
            ապուր, շիլա, կարագ, թթվասեր, մածուն, կաթնաշոռ, թան, մայոնեզ, կետչուպ, մանանեխ,
            քացախ, ձեթ, պղպեղ, դարչին, մուրաբա, փախլավա, թխվածքաբլիթ, նրբաբլիթ, պոնչիկ, կրուասան,
            հալվա, կոնֆետ, մարմելադ, մաստակ, չիպս, ադիբուդի, ընկույզ, պնդուկ, նուշ, պիստակ,
            չամիչ, չիր, հյութ, կոմպոտ, լիմոնադ, կոլա, կակաո, գարեջուր, օղի, շամպայն
            """;

        private const string FoodRu = """
            апельсин, мандарин, лимон, персик, груша, слива, вишня, черешня, клубника, малина,
            черника, дыня, инжир, ананас, киви, манго, авокадо, гранат, абрикос, чеснок,
            морковь, капуста, свёкла, баклажан, перец, тыква, кукуруза, гриб, редиска, кабачок,
            горох, фасоль, рис, гречка, овсянка, макароны, пицца, бургер, шаурма, суши,
            хот-дог, картошка фри, хинкали, хачапури, борщ, окрошка, солянка, плов, котлета, голубцы,
            оливье, винегрет, селёдка, холодец, колбаса, сосиска, икра, креветка, омлет, пюре,
            каша, масло, сметана, кефир, творог, йогурт, майонез, кетчуп, горчица, уксус,
            хрен, корица, варенье, печенье, блины, сырники, пончик, круассан, пирожок, эклер,
            пряник, халва, зефир, конфета, мармелад, жвачка, чипсы, попкорн, семечки, миндаль,
            фисташки, арахис, изюм, сок, компот, квас, лимонад, кола, какао, пиво
            """;

        private const string FoodEn = """
            orange, lemon, peach, pear, plum, cherry, strawberry, raspberry, blueberry, melon,
            fig, pineapple, kiwi, mango, avocado, pomegranate, apricot, coconut, garlic, carrot,
            cabbage, beetroot, aubergine, pepper, pumpkin, corn, mushroom, broccoli, spinach, lettuce,
            peas, beans, rice, porridge, pasta, noodles, burger, kebab, sushi, hot dog,
            chips, taco, sandwich, lasagne, curry, steak, meatball, sausage, bacon, ham,
            salmon, shrimp, caviar, omelette, pancake, waffle, cereal, butter, cream, yoghurt,
            mayonnaise, ketchup, mustard, vinegar, olive oil, cinnamon, vanilla, ginger, jam, peanut butter,
            biscuit, doughnut, croissant, muffin, brownie, cheesecake, apple pie, gingerbread, marshmallow, candy floss,
            lollipop, chewing gum, popcorn, nuts, pistachio, raisin, olive, pickle, salad, mashed potatoes,
            juice, lemonade, cola, cocoa, beer, vodka, champagne, cocktail, milkshake, smoothie
            """;

        private const string AnimalsHy = """
            վագր, ընձառյուծ, հովազ, լուսան, ընձուղտ, զեբր, ռնգեղջյուր, գետաձի, ուղտ, կենգուրու,
            կոալա, պանդա, գորիլա, շիմպանզե, եղջերու, այծյամ, այծ, գառ, հորթ, ցուլ,
            գոմեշ, խոզ, վարազ, էշ, ջորի, պոնի, ոզնի, սկյուռ, մուկ, առնետ,
            համստեր, ծովախոզուկ, խլուրդ, կուղբ, փորսուղ, բորենի, շնագայլ, սկունս, ջրարջ, չղջիկ,
            սպիտակ արջ, պինգվին, փոկ, դելֆին, կետ, շնաձուկ, ութոտնուկ, մեդուզա, ծովաստղ, ծովաձի,
            խեցգետին, խխունջ, կրիա, կոկորդիլոս, մողես, քամելեոն, գորտ, դոդոշ, կոբրա, պիթոն,
            դինոզավր, մամոնտ, միաեղջյուր, վիշապ, արծիվ, բազե, անգղ, բու, ագռավ, կաչաղակ,
            ճնճղուկ, ծիծեռնակ, արագիլ, կռունկ, կարապ, սագ, բադ, հնդկահավ, հավ, աքլոր,
            ճուտ, աղավնի, թութակ, սիրամարգ, ջայլամ, ֆլամինգո, փայտփոր, սոխակ, կկու, ճայ,
            կաքավ, մրջյուն, մոծակ, ճանճ, իշամեղու, զատիկ, ծղրիդ, մորեխ, լու, որդ
            """;

        private const string AnimalsRu = """
            тигр, леопард, гепард, рысь, пантера, жираф, зебра, носорог, бегемот, верблюд,
            кенгуру, коала, панда, горилла, шимпанзе, ленивец, енот, скунс, барсук, бобр,
            выдра, ёж, белка, мышь, крыса, хомяк, морская свинка, крот, летучая мышь, олень,
            лось, коза, баран, бык, телёнок, свинья, кабан, осёл, пони, шакал,
            гиена, белый медведь, пингвин, тюлень, морж, дельфин, кит, акула, осьминог, медуза,
            морская звезда, морской конёк, краб, улитка, черепаха, крокодил, ящерица, хамелеон, лягушка, жаба,
            кобра, удав, динозавр, мамонт, единорог, дракон, орёл, сокол, сова, ворона,
            сорока, воробей, ласточка, аист, журавль, лебедь, гусь, утка, индюк, курица,
            петух, цыплёнок, голубь, попугай, павлин, страус, фламинго, дятел, соловей, кукушка,
            чайка, снегирь, муравей, комар, муха, оса, божья коровка, кузнечик, таракан, червяк
            """;

        private const string AnimalsEn = """
            tiger, leopard, cheetah, lynx, panther, giraffe, zebra, rhino, hippo, camel,
            kangaroo, koala, panda, gorilla, chimpanzee, sloth, raccoon, skunk, badger, beaver,
            otter, hedgehog, squirrel, mouse, rat, hamster, guinea pig, mole, bat, deer,
            moose, goat, sheep, lamb, bull, calf, pig, wild boar, donkey, pony,
            llama, hyena, polar bear, penguin, seal, walrus, dolphin, whale, shark, octopus,
            jellyfish, starfish, seahorse, crab, lobster, snail, turtle, crocodile, lizard, chameleon,
            frog, toad, cobra, python, dinosaur, mammoth, unicorn, dragon, eagle, falcon,
            owl, crow, magpie, sparrow, stork, swan, goose, duck, chicken, rooster,
            pigeon, parrot, peacock, ostrich, flamingo, woodpecker, nightingale, cuckoo, seagull, robin,
            ant, mosquito, wasp, ladybird, grasshopper, cockroach, worm, caterpillar, scorpion, beetle
            """;

        private const string HomeHy = """
            բազմոց, բազկաթոռ, պահարան, դարակ, գորգ, վարագույր, ներքնակ, սավան, ջահ, մոմ,
            վարդակ, անջատիչ, մարտկոց, լապտեր, հեռակառավարման վահանակ, օդորակիչ, տաքացուցիչ, օդափոխիչ, լվացքի մեքենա, սպասք լվացող մեքենա,
            փոշեկուլ, արդուկ, միկրոալիքային վառարան, գազօջախ, ջեռոց, թեյնիկ, սրճեփ, բլենդեր, մսաղաց, տոստեր,
            կշեռք, կաթսա, թավա, շերեփ, ափսե, բաժակ, գդալ, պատառաքաղ, դանակ, քերիչ,
            մաղ, քամիչ, գրտնակ, խցանահան, սփռոց, անձեռոցիկ, սկուտեղ, շաքարաման, ծաղկաման, աղբաման,
            ավել, գոգաթիակ, դույլ, սպունգ, լվացքի փոշի, լվացքի պարան, կախիչ, սրբիչ, խալաթ, հողաթափ,
            լոգարան, ցնցուղ, լվացարան, ծորակ, զուգարանի թուղթ, ատամի խոզանակ, ատամի մածուկ, շամպուն, ֆեն, ածելի,
            օծանելիք, մուրճ, մեխ, պտուտակահան, սղոց, աստիճան, ներկ, վրձին, սոսինձ, սկոչ,
            ասեղ, թել, կոճակ, կարի մեքենա, քանոն, ջերմաչափ, նկարի շրջանակ, պաստառ, դռան զանգ, կողպեք,
            առաստաղ, հատակ, միջանցք, խոհանոց, ննջասենյակ, մառան, ավտոտնակ, բուխարի, ճոճաթոռ, սեյֆ
            """;

        private const string HomeRu = """
            диван, кресло, шкаф, полка, ковёр, штора, жалюзи, матрас, простыня, плед,
            люстра, свеча, розетка, удлинитель, выключатель, батарейка, фонарик, пульт, кондиционер, обогреватель,
            вентилятор, стиральная машина, посудомойка, пылесос, утюг, гладильная доска, микроволновка, плита, духовка, чайник,
            кофеварка, блендер, мясорубка, тостер, весы, кастрюля, сковорода, половник, тарелка, стакан,
            чашка, ложка, вилка, нож, разделочная доска, тёрка, сито, скалка, штопор, скатерть,
            салфетка, поднос, ваза, цветочный горшок, мусорное ведро, веник, совок, швабра, губка, стиральный порошок,
            прищепка, вешалка, полотенце, халат, тапочки, ванна, душ, раковина, кран, туалетная бумага,
            зубная щётка, зубная паста, шампунь, фен, бритва, духи, молоток, гвоздь, отвёртка, дрель,
            пила, лестница, краска, кисточка, клей, скотч, иголка, нитка, пуговица, швейная машинка,
            линейка, градусник, аптечка, обои, дверной звонок, замок, потолок, коридор, кухня, спальня
            """;

        private const string HomeEn = """
            sofa, armchair, wardrobe, shelf, carpet, curtain, blinds, mattress, bed sheet, duvet,
            chandelier, candle, socket, extension lead, light switch, battery, torch, remote control, air conditioner, heater,
            fan, washing machine, dishwasher, vacuum cleaner, iron, ironing board, microwave, oven, kettle, coffee maker,
            blender, toaster, scales, saucepan, frying pan, ladle, plate, glass, mug, spoon,
            fork, knife, chopping board, grater, sieve, rolling pin, tin opener, corkscrew, tablecloth, napkin,
            tray, vase, flowerpot, rubbish bin, broom, dustpan, mop, bucket, sponge, washing powder,
            clothes peg, coat hanger, towel, dressing gown, slippers, bathtub, shower, sink, tap, toilet paper,
            toothbrush, toothpaste, shampoo, hairdryer, razor, perfume, hammer, nail, screwdriver, drill,
            saw, ladder, paintbrush, glue, sticky tape, needle, thread, button, sewing machine, ruler,
            thermometer, first-aid kit, picture frame, wallpaper, doorbell, padlock, ceiling, corridor, kitchen, bedroom
            """;

        private const string ActionsHy = """
            վազել, ցատկել, պարել, երգել, լողալ, թռչել, սողալ, մագլցել, ընկնել, սայթաքել,
            քայլել, նստել, պառկել, քնել, խռմփացնել, արթնանալ, հորանջել, փռշտալ, հազալ, լաց լինել,
            ծիծաղել, ժպտալ, բղավել, շշնջալ, սուլել, ծափահարել, գրկել, համբուրել, թակել, հրել,
            քաշել, բարձրացնել, նետել, բռնել, թաքնվել, փնտրել, գտնել, կորցնել, գողանալ, նվիրել,
            գնել, վաճառել, վճարել, խնայել, վիճել, կռվել, հաշտվել, ներողություն խնդրել, շնորհավորել, հրավիրել,
            հյուրասիրել, ճաշ եփել, թխել, տապակել, կտրատել, խառնել, համտեսել, ծամել, կուլ տալ, խմել,
            լվանալ, ավլել, արդուկել, կարել, սանրվել, սափրվել, լողանալ, շպարվել, հագնվել, գրել,
            կարդալ, նկարել, ջնջել, հաշվել, սովորել, մոռանալ, հիշել, մտածել, ընտրել, սպասել,
            շտապել, ուշանալ, մոլորվել, ճամփորդել, արգելակել, զանգահարել, բամբասել, կատակել, խաբել, երդվել,
            խոստովանել, ամաչել, կարմրել, վախենալ, դողալ, քրտնել, մրսել, հոգնել, հանգստանալ, ձանձրանալ
            """;

        private const string ActionsRu = """
            бежать, прыгать, танцевать, петь, плавать, летать, ползти, карабкаться, падать, поскользнуться,
            сидеть, лежать, спать, храпеть, просыпаться, зевать, чихать, кашлять, плакать, смеяться,
            улыбаться, кричать, шептать, свистеть, хлопать, обнимать, целовать, стучать, толкать, тянуть,
            поднимать, бросать, ловить, прятаться, искать, терять, красть, дарить, покупать, продавать,
            платить, экономить, спорить, драться, мириться, извиняться, поздравлять, приглашать, угощать, готовить,
            печь, жарить, резать, мешать, пробовать, жевать, глотать, пить, мыть, подметать,
            гладить, шить, причёсываться, бриться, купаться, краситься, одеваться, писать письмо, читать, рисовать,
            стирать, считать, учиться, забывать, вспоминать, думать, выбирать, ждать, спешить, опаздывать,
            заблудиться, путешествовать, парковаться, тормозить, звонить, фотографировать, сплетничать, шутить, обманывать, клясться,
            признаваться, краснеть, бояться, дрожать, потеть, мёрзнуть, уставать, отдыхать, скучать, подмигивать
            """;

        private const string ActionsEn = """
            jump, dance, sing, crawl, climb, fall, slip, walk, sit down, lie down,
            snore, wake up, yawn, sneeze, cough, cry, laugh, smile, shout, whisper,
            clap, hug, kiss, knock, push, pull, lift up, throw, catch, hide,
            search, lose, steal, give a present, buy, sell, pay, save money, argue, fight,
            make up, apologise, congratulate, invite, cook, bake, fry, chop, stir, taste,
            chew, swallow, drink, wash, sweep, sew, comb your hair, shave, take a bath, get dressed,
            write, read, erase, count, learn, forget, remember, think, choose, wait,
            hurry, be late, get lost, travel, park, brake, take a photo, tell a joke, cheat, swear,
            confess, blush, be scared, shiver, sweat, freeze, get tired, relax, get married, wink,
            tickle, scratch, nod, point, wave, dive, dig, pour, spill, break
            """;

        private const string JobsHy = """
            լուսանկարիչ, ծրագրավորող, դիզայներ, ճարտարապետ, շինարար, ինժեներ, էլեկտրիկ, սանտեխնիկ, ատաղձագործ, դարբին,
            հացթուխ, հրուշակագործ, բարմեն, բարիստա, գանձապահ, վաճառող, դերձակ, կոշկակար, ոսկերիչ, ժամագործ,
            գրող, բանաստեղծ, կոմպոզիտոր, դիրիժոր, ջութակահար, թմբկահար, պարող, մոդել, դիմահարդար, մերսող,
            հոգեբան, հոգեբույժ, մանկաբույժ, բուժքույր, դեղագործ, անասնաբույժ, ակնաբույժ, մանկաբարձ, դայակ, դաստիարակ,
            դասախոս, գիտնական, քիմիկոս, ֆիզիկոս, մաթեմատիկոս, պատմաբան, հնագետ, աստղագետ, աստղագուշակ, կենսաբան,
            թարգմանիչ, գրադարանավար, էքսկուրսավար, բորտուղեկցորդուհի, նավապետ, նավաստի, ձկնորս, որսորդ, ֆերմեր, հովիվ,
            այգեպան, անտառապահ, մեղվաբույծ, վարորդ, մեքենավար, ավտովարպետ, առաքիչ, փոստատար, հավաքարար, պահակ,
            թիկնապահ, զինվոր, գեներալ, հետախույզ, քննիչ, դատախազ, նոտար, հաշվապահ, տնտեսագետ, բանկիր,
            գործարար, նախագահ, վարչապետ, պատգամավոր, դեսպան, քահանա, հաղորդավար, ռեփեր, դիջեյ, ծաղրածու,
            աճպարար, կասկադյոր, ակրոբատ, բլոգեր, քարտուղարուհի, հաքեր, լրտես, քանդակագործ, մսագործ, ծաղկավաճառ
            """;

        private const string JobsRu = """
            фотограф, программист, дизайнер, архитектор, строитель, инженер, электрик, сантехник, плотник, кузнец,
            маляр, пекарь, кондитер, бармен, бариста, кассир, продавец, портной, сапожник, ювелир,
            часовщик, писатель, поэт, композитор, дирижёр, скрипач, барабанщик, танцор, балерина, модель,
            визажист, массажист, психолог, психиатр, педиатр, медсестра, ветеринар, окулист, акушерка, няня,
            воспитатель, профессор, учёный, химик, физик, математик, историк, археолог, астроном, астролог,
            биолог, переводчик, библиотекарь, экскурсовод, стюардесса, капитан, матрос, рыбак, охотник, фермер,
            пастух, садовник, лесник, пчеловод, водитель, машинист, автомеханик, курьер, почтальон, уборщица,
            дворник, охранник, телохранитель, солдат, генерал, разведчик, следователь, прокурор, нотариус, бухгалтер,
            экономист, банкир, бизнесмен, президент, министр, депутат, посол, священник, телеведущий, рэпер,
            диджей, клоун, фокусник, каскадёр, акробат, блогер, секретарша, риелтор, хакер, шахтёр
            """;

        private const string JobsEn = """
            photographer, programmer, designer, architect, builder, engineer, electrician, plumber, carpenter, blacksmith,
            baker, pastry chef, bartender, barista, cashier, shop assistant, tailor, shoemaker, jeweller, watchmaker,
            writer, poet, composer, conductor, violinist, drummer, dancer, ballerina, model, make-up artist,
            masseur, psychologist, psychiatrist, nurse, pharmacist, vet, optician, midwife, nanny, professor,
            scientist, chemist, physicist, mathematician, historian, archaeologist, astronomer, astrologer, biologist, translator,
            librarian, tour guide, flight attendant, captain, sailor, fisherman, hunter, farmer, shepherd, gardener,
            forest ranger, beekeeper, lorry driver, train driver, mechanic, courier, postman, cleaner, security guard, bodyguard,
            soldier, general, spy, detective, prosecutor, accountant, economist, banker, businessman, president,
            prime minister, politician, ambassador, priest, TV presenter, rapper, DJ, clown, magician, stuntman,
            acrobat, blogger, secretary, estate agent, hacker, miner, welder, tattoo artist, butcher, florist
            """;

        private const string SportHy = """
            ֆուտբոլ, բասկետբոլ, վոլեյբոլ, թենիս, սեղանի թենիս, բադմինտոն, գոլֆ, հոկեյ, ռեգբի, բեյսբոլ,
            ջրագնդակ, լող, սերֆինգ, թիավարություն, բռնցքամարտ, ըմբշամարտ, սամբո, կարատե, ձյուդո, սուսերամարտ,
            նետաձգություն, հրաձգություն, ծանրամարտ, մարմնամարզություն, յոգա, վազք, բարձրացատկ, հեռացատկ, ձիասպորտ, դահուկ,
            սնոուբորդ, չմուշկ, գեղասահք, սահնակ, ալպինիզմ, պարաշյուտ, սքեյթբորդ, անվաչմուշկ, ինքնագլոր, մոտոցիկլետ,
            Ֆորմուլա 1, բիլիարդ, բոուլինգ, դարթս, շաշկի, դոմինո, խաղաթղթեր, պոկեր, լոտո, խաչբառ,
            սուդոկու, փազլ, լեգո, Ռուբիկի խորանարդ, պահմտոցի, բռնոցի, պարանաձգություն, ցատկապարան, ճոճանակ, ձկնորսություն,
            արշավ, ճամբար, նկարչություն, քանդակագործություն, խեցեգործություն, ասեղնագործություն, այգեգործություն, տանգո, վալս, քոչարի,
            երգչախումբ, կարաոկե, ջութակ, դհոլ, ֆլեյտա, սաքսոֆոն, օլիմպիական խաղեր, աշխարհի առաջնություն, չեմպիոն, մարզադաշտ,
            մարզասրահ, հանտել, վազքուղի, տասնմեկմետրանոց, դեղին քարտ, գոլ, խաղակես, ոչ-ոքի, հաղթանակ, պարտություն,
            երկրպագու, նոկաուտ, դոպինգ, ռեկորդ, սուլիչ, թիմի ավագ, հարձակվող, պաշտպան, դարպաս, տրիբունա
            """;

        private const string SportRu = """
            футбол, баскетбол, волейбол, теннис, настольный теннис, бадминтон, гольф, хоккей, регби, бейсбол,
            водное поло, плавание, дайвинг, сёрфинг, гребля, бокс, борьба, карате, дзюдо, фехтование,
            стрельба из лука, тяжёлая атлетика, гимнастика, йога, бег, прыжки в высоту, прыжки в длину, лыжи, сноуборд, коньки,
            фигурное катание, санки, биатлон, кёрлинг, альпинизм, парашют, дельтаплан, скейтборд, ролики, самокат,
            мотоцикл, Формула-1, бильярд, боулинг, дартс, шашки, нарды, домино, покер, лото,
            кроссворд, судоку, пазл, лего, кубик Рубика, прятки, догонялки, перетягивание каната, скакалка, качели,
            рыбалка, поход, рисование, скульптура, гончарный круг, вышивка, вязание, танго, вальс, хор,
            караоке, скрипка, барабан, флейта, саксофон, Олимпийские игры, чемпионат мира, чемпион, стадион, спортзал,
            гантели, беговая дорожка, пенальти, жёлтая карточка, гол, тайм, ничья, победа, поражение, болельщик,
            нокаут, допинг, рекорд, свисток, нападающий, защитник, ворота, трибуна, батут, эстафета
            """;

        private const string SportEn = """
            football, basketball, volleyball, tennis, table tennis, badminton, golf, ice hockey, rugby, baseball,
            cricket, water polo, swimming, scuba diving, surfing, rowing, boxing, wrestling, karate, judo,
            fencing, archery, weightlifting, gymnastics, yoga, running, high jump, long jump, horse riding, skiing,
            snowboard, ice skating, figure skating, sledge, bobsleigh, curling, mountain climbing, parachute, hang-gliding, skateboard,
            roller skates, scooter, motorbike, Formula 1, billiards, bowling, darts, draughts, backgammon, dominoes,
            card trick, poker, bingo, crossword, sudoku, jigsaw puzzle, Lego, Rubik's Cube, hide-and-seek, tug of war,
            skipping rope, swing, fishing, hiking, drawing, sculpture, pottery, embroidery, knitting, gardening,
            tango, waltz, choir, karaoke, violin, drum, flute, saxophone, Olympic Games, World Cup,
            champion, stadium, gym, dumbbell, treadmill, penalty, yellow card, goal, half-time, victory,
            defeat, supporter, knockout, doping, world record, whistle, striker, defender, trampoline, relay race
            """;

        private const string PlacesHy = """
            Հայաստան, Ֆրանսիա, Իտալիա, Իսպանիա, Գերմանիա, Անգլիա, Հունաստան, Ռուսաստան, Վրաստան, Իրան,
            Եգիպտոս, Հնդկաստան, Չինաստան, Ճապոնիա, Հարավային Կորեա, Թաիլանդ, Ավստրալիա, Կանադա, Մեքսիկա, Բրազիլիա,
            Արգենտինա, Կուբա, Շվեյցարիա, Շվեդիա, Նորվեգիա, Իսլանդիա, Նիդերլանդներ, Լեհաստան, Մարոկկո, Վատիկան,
            Երևան, Գյումրի, Դիլիջան, Ջերմուկ, Փարիզ, Հռոմ, Վենետիկ, Բարսելոնա, Լոնդոն, Բեռլին,
            Աթենք, Մոսկվա, Թբիլիսի, Բաթումի, Դուբայ, Տոկիո, Պեկին, Նյու Յորք, Լոս Անջելես, Լաս Վեգաս,
            Հոլիվուդ, Ռիո դե Ժանեյրո, Սիդնեյ, Երուսաղեմ, Արարատ, Արագած, Սևանա լիճ, Տաթև, Գառնի, Էջմիածին,
            Կասկադ, Հյուսիսային պողոտա, Էյֆելյան աշտարակ, Կոլիզեում, Պիզայի աշտարակ, Բիգ Բեն, եգիպտական բուրգեր, Չինական մեծ պարիսպ, Թաջ Մահալ, Ազատության արձան,
            Սպիտակ տուն, Կրեմլ, Նիագարայի ջրվեժ, Մեծ կիրճ, Էվերեստ, Ալպեր, Սահարա, Ամազոն, Նեղոս, Հյուսիսային բևեռ,
            Անտարկտիդա, Աֆրիկա, Եվրոպա, Ասիա, Սև ծով, Միջերկրական ծով, Խաղաղ օվկիանոս, Բերմուդյան եռանկյունի, Հավայան կղզիներ, Մալդիվներ,
            Դիսնեյլենդ, Լուվր, մետրո, եկեղեցի, շուկա, սահման, մայրաքաղաք, դրոշ, կամուրջ, ամրոց
            """;

        private const string PlacesRu = """
            Армения, Франция, Италия, Испания, Германия, Англия, Греция, Россия, Грузия, Иран,
            Египет, Индия, Китай, Япония, Южная Корея, Таиланд, Австралия, Канада, Мексика, Бразилия,
            Аргентина, Куба, Швейцария, Швеция, Норвегия, Исландия, Нидерланды, Польша, Марокко, Ватикан,
            Ереван, Москва, Санкт-Петербург, Сочи, Париж, Рим, Венеция, Барселона, Лондон, Берлин,
            Афины, Тбилиси, Батуми, Дубай, Токио, Пекин, Нью-Йорк, Лос-Анджелес, Лас-Вегас, Голливуд,
            Рио-де-Жанейро, Сидней, Иерусалим, Арарат, Севан, Байкал, Сибирь, Волга, Эйфелева башня, Колизей,
            Пизанская башня, Биг-Бен, египетские пирамиды, Великая Китайская стена, Тадж-Махал, статуя Свободы, Белый дом, Кремль, Красная площадь, Ниагарский водопад,
            Большой каньон, Эверест, Альпы, Сахара, Амазонка, Нил, Северный полюс, Антарктида, Африка, Европа,
            Азия, Чёрное море, Средиземное море, Тихий океан, Бермудский треугольник, Гавайи, Мальдивы, Диснейленд, Лувр, Эрмитаж,
            метро, церковь, рынок, граница, столица, флаг, мост, небоскрёб, экватор, деревня
            """;

        private const string PlacesEn = """
            Armenia, France, Italy, Spain, Germany, England, Scotland, Ireland, Greece, Russia,
            Georgia, Iran, Egypt, India, China, Japan, South Korea, Thailand, Australia, Canada,
            Mexico, Brazil, Argentina, Cuba, Switzerland, Sweden, Norway, Iceland, Netherlands, Poland,
            Morocco, Vatican, Yerevan, Paris, Rome, Venice, Barcelona, London, Berlin, Athens,
            Moscow, Dubai, Tokyo, Beijing, New York, Los Angeles, Las Vegas, Hollywood, Rio de Janeiro, Sydney,
            Jerusalem, Mount Ararat, Eiffel Tower, Colosseum, Leaning Tower of Pisa, Big Ben, Buckingham Palace, Stonehenge, Egyptian pyramids, Great Wall of China,
            Taj Mahal, Statue of Liberty, White House, Kremlin, Niagara Falls, Grand Canyon, Everest, Alps, Sahara, Amazon,
            Nile, North Pole, Antarctica, Africa, Europe, Asia, Black Sea, Mediterranean Sea, Pacific Ocean, Bermuda Triangle,
            Hawaii, Maldives, Bali, Disneyland, Louvre, underground, church, market, border, capital city,
            flag, bridge, castle, equator, village, skyscraper, harbour, petrol station, prison, farm
            """;

        private const string HeroesHy = """
            Հարրի Փոթեր, Սարդ-մարդ, Բեթմեն, Սուպերմեն, Երկաթե մարդ, Հալկ, Թոր, Ջոկեր, Շերլոկ Հոլմս, Ջեյմս Բոնդ,
            Տերմինատոր, Ռեմբո, Ինդիանա Ջոնս, Ջեք Ճնճղուկ, Դարթ Վեյդեր, Յոդա, Գենդալֆ, Ֆրոդո, Գոլում, Կինգ Կոնգ,
            Գոձիլա, Դրակուլա, Ֆրանկենշտեյն, Տարզան, Ռոբին Հուդ, Զորրո, Դոն Կիխոտ, Ռոմեո, Ջուլիետ, Համլետ,
            Մոխրոտիկ, Սպիտակաձյունիկ, Քնած գեղեցկուհին, Ռապունցել, Կարմիր գլխարկ, Պինոքիո, Պիտեր Պեն, Կոշկավոր կատուն, Երեք խոզուկները, Ալադին,
            Ջին, Շրեկ, Սիմբա, Նեմո, Միկի Մաուս, Դոնալդ Դաք, Թոմ և Ջերի, Սպունգ Բոբ, Վինի Թուխ, Չեբուրաշկա,
            Մաշան և արջը, Փոքրիկ իշխանը, Կարլսոն, Էլզա, Մինիոններ, Կունգ ֆու պանդա, Բարբի, Տիտանիկ, Ավատար, Մատրիցա,
            Մենակ տանը, Գահերի խաղը, Աստղային պատերազմներ, Մատանիների տիրակալը, Սասունցի Դավիթ, Քաջ Նազար, Շունն ու կատուն, Նապոլեոն, Կլեոպատրա, Հուլիոս Կեսար,
            Ալեքսանդր Մակեդոնացի, Տիգրան Մեծ, Մեսրոպ Մաշտոց, Կոմիտաս, Արամ Խաչատրյան, Շառլ Ազնավուր, Հովհաննես Թումանյան, Չարլի Չապլին, Մերիլին Մոնրո, Մայքլ Ջեքսոն,
            Էլվիս Փրեսլի, Մոցարտ, Բեթհովեն, Լեոնարդո դա Վինչի, Մոնա Լիզա, Վան Գոգ, Պիկասո, Էյնշտեյն, Նյուտոն, Շեքսպիր,
            Կոլումբոս, Գագարին, Մեսսի, Ռոնալդու, Հենրիխ Մխիթարյան, Մայք Թայսոն, Իլոն Մասկ, Սթիվ Ջոբս, Ձմեռ պապ, Ձյունանուշ
            """;

        private const string HeroesRu = """
            Гарри Поттер, Человек-паук, Бэтмен, Супермен, Железный человек, Халк, Тор, Джокер, Шерлок Холмс, Джеймс Бонд,
            Терминатор, Рэмбо, Индиана Джонс, Джек Воробей, Дарт Вейдер, Йода, Гэндальф, Фродо, Кинг-Конг, Годзилла,
            Дракула, Франкенштейн, Тарзан, Робин Гуд, Зорро, Дон Кихот, Ромео, Джульетта, Гамлет, Золушка,
            Белоснежка, Спящая красавица, Рапунцель, Красная Шапочка, Буратино, Питер Пэн, Кот в сапогах, Бременские музыканты, Три поросёнка, Колобок,
            Баба-яга, Кощей Бессмертный, Змей Горыныч, Царевна-лягушка, Иван-дурак, Аладдин, Шрек, Симба, Немо, Микки Маус,
            Том и Джерри, Губка Боб, Винни-Пух, Пятачок, Чебурашка, Крокодил Гена, Маша и Медведь, Маленький принц, Карлсон, Кот Матроскин,
            Эльза, Миньоны, Барби, Титаник, Аватар, Матрица, Один дома, Игра престолов, Звёздные войны, Властелин колец,
            Наполеон, Клеопатра, Юлий Цезарь, Пётр Первый, Чарли Чаплин, Мэрилин Монро, Майкл Джексон, Элвис Пресли, Моцарт, Бетховен,
            Чайковский, Йети, Леонардо да Винчи, Мона Лиза, Ван Гог, Пикассо, Эйнштейн, Ньютон, Шекспир, Пушкин,
            Лев Толстой, Колумб, Гагарин, Месси, Роналду, Майк Тайсон, Илон Маск, Стив Джобс, Дед Мороз, Снегурочка
            """;

        private const string HeroesEn = """
            Harry Potter, Spider-Man, Batman, Superman, Iron Man, Hulk, Thor, Joker, Sherlock Holmes, James Bond,
            Terminator, Rambo, Indiana Jones, Jack Sparrow, Darth Vader, Yoda, Gandalf, Frodo, Gollum, King Kong,
            Godzilla, Dracula, Frankenstein, Tarzan, Robin Hood, Zorro, Don Quixote, Romeo, Juliet, Hamlet,
            Cinderella, Snow White, Sleeping Beauty, Rapunzel, Little Red Riding Hood, Pinocchio, Peter Pan, Alice in Wonderland, Puss in Boots, Three Little Pigs,
            Goldilocks, Aladdin, Genie, Shrek, Simba, Nemo, Mickey Mouse, Donald Duck, Tom and Jerry, SpongeBob,
            Winnie-the-Pooh, Scooby-Doo, Pikachu, Super Mario, Mary Poppins, Homer Simpson, Wednesday Addams, The Little Prince, Elsa, Minions,
            Barbie, Titanic, Avatar, The Matrix, Home Alone, Game of Thrones, Star Wars, The Lord of the Rings, Friends, Napoleon,
            Cleopatra, Julius Caesar, Alexander the Great, Charlie Chaplin, Marilyn Monroe, Michael Jackson, Elvis Presley, The Beatles, Freddie Mercury, Mozart,
            Beethoven, Leonardo da Vinci, Mona Lisa, Van Gogh, Picasso, Einstein, Newton, Shakespeare, Columbus, Neil Armstrong,
            Messi, Ronaldo, Muhammad Ali, Mike Tyson, Elon Musk, Steve Jobs, Santa Claus, Tooth Fairy, Wonder Woman, Captain America
            """;

        private const string LoveHy = """
            մայր, հայր, եղբայր, քույր, տատիկ, պապիկ, հորեղբայր, մորաքույր, հորաքույր, քեռի,
            թոռ, երկվորյակներ, ամուսին, կին, սկեսուր, սկեսրայր, աներ, խնամի, քավոր, սանիկ,
            նորապսակներ, հարսնաքույր, հարսանեկան զգեստ, քող, ամուսնական մատանի, նշանադրություն, ամուսնության առաջարկ, մեղրամիս, պսակադրություն, առաջին պար,
            հարսանեկան տորթ, ամուսնալուծություն, տարեդարձ, առաջին ժամադրություն, առաջին սեր, սեր առաջին հայացքից, առաջին համբույր, գրկախառնություն, հաճոյախոսություն, ֆլիրտ,
            սիրային նամակ, սիրային երգ, սիրեկան, սիրային եռանկյունի, խանդ, նախկին, անպատասխան սեր, բաժանում, վեճ, հաշտություն,
            կոտրված սիրտ, միայնություն, ամուրի, ընտանիք, ընկերություն, լավագույն ընկեր, մանկության ընկեր, դասընկեր, գործընկեր, հավատարմություն,
            կիրք, քնքշություն, հոգատարություն, զույգ, երկրորդ կես, հորոսկոպ, վարդ, ծաղկեփունջ, փափուկ խաղալիք, նվեր,
            անակնկալ, ռոմանտիկ ընթրիք, զբոսանք, աստղալից երկինք, մայրամուտ, Սուրբ Վալենտինի օր, Տրնդեզ, Կուպիդոն, մերսում, մականուն,
            գաղտնի երկրպագու, ծանոթությունների կայք, հղիություն, նորածին, մանկասայլակ, տակդիր, ծծակ, օրորոցային, օրորոց, կնունք,
            ատամհատիկ, դեռահաս, որդեգրում, ընտանեկան ալբոմ, կիրակնօրյա ճաշ, ժառանգ, սերունդ, ազգանուն, տոհմածառ, խորթ մայր
            """;

        private const string LoveRu = """
            мама, папа, брат, сестра, бабушка, дедушка, дядя, тётя, внук, близнецы,
            муж, жена, свекровь, тесть, сват, крёстный, крестница, молодожёны, подружка невесты, свадебное платье,
            фата, обручальное кольцо, помолвка, предложение руки и сердца, медовый месяц, загс, первый танец, свадебный торт, букет невесты, развод,
            годовщина, первое свидание, свидание вслепую, первая любовь, любовь с первого взгляда, первый поцелуй, объятия, комплимент, флирт, любовное письмо,
            серенада, любовник, любовный треугольник, ревность, бывшая, безответная любовь, расставание, ссора, примирение, разбитое сердце,
            одиночество, холостяк, семья, дружба, лучший друг, одноклассник, коллега, верность, страсть, нежность,
            забота, пара, вторая половинка, гороскоп, роза, букет, плюшевый мишка, подарок, сюрприз, романтический ужин,
            прогулка, звёздное небо, закат, День святого Валентина, 8 Марта, Купидон, массаж, прозвище, тайный поклонник, сайт знакомств,
            беременность, новорождённый, коляска, подгузник, соска, колыбельная, колыбель, крестины, первый зуб, подросток,
            усыновление, семейный альбом, семейный ужин, наследник, поколение, фамилия, родословная, мачеха, золотая свадьба, зять
            """;

        private const string LoveEn = """
            mother, father, brother, sister, grandmother, grandfather, uncle, aunt, cousin, grandson,
            twins, husband, wife, father-in-law, sister-in-law, godfather, newlyweds, bridesmaid, best man, wedding dress,
            veil, wedding ring, engagement, marriage proposal, honeymoon, first dance, wedding cake, bouquet, divorce, anniversary,
            first date, blind date, first love, love at first sight, first kiss, cuddle, compliment, flirting, love letter, love song,
            serenade, lover, love triangle, jealousy, ex-boyfriend, unrequited love, break-up, quarrel, reconciliation, broken heart,
            loneliness, bachelor, family, friendship, best friend, classmate, colleague, loyalty, passion, tenderness,
            care, couple, soulmate, horoscope, rose, teddy bear, gift, surprise, romantic dinner, candlelight,
            stroll, starry sky, sunset, Valentine's Day, Cupid, massage, nickname, secret admirer, dating app, pregnancy,
            newborn, pushchair, nappy, dummy, lullaby, cradle, christening, first tooth, teenager, adoption,
            family album, Sunday lunch, heir, generation, surname, family tree, stepmother, crush, wedding speech, hen party
            """;

        private const string InternetHy = """
            ինտերնետ, Wi-Fi, սմարթֆոն, պլանշետ, նոութբուք, մկնիկ, ստեղնաշար, էկրան, տպիչ, սկաներ,
            տեսախցիկ, միկրոֆոն, խելացի ժամացույց, ռոբոտ, դրոն, արհեստական բանականություն, չաթբոտ, հավելված, կայք, բրաուզեր,
            Google, YouTube, Instagram, TikTok, Facebook, Telegram, WhatsApp, Netflix, Spotify, Վիքիպեդիա,
            սոցիալական ցանց, պրոֆիլի նկար, ընկերության հայտ, հետևորդ, լայք, մեկնաբանություն, սթորի, գրառում, հեշթեգ, մեմ,
            էմոջի, սթիքեր, վիրուսային տեսանյութ, ուղիղ եթեր, ինֆլուենսեր, թրոլ, սպամ, կեղծ լուր, բլոկել, խմբային չաթ,
            ձայնային հաղորդագրություն, տեսազանգ, բաց թողնված զանգ, էլեկտրոնային նամակ, կցված ֆայլ, ծանուցում, անձայն ռեժիմ, ինքնաթիռի ռեժիմ, Bluetooth, GPS,
            QR կոդ, սքրինշոթ, ֆիլտր, ֆլեշկա, ամպային պահոց, ներբեռնում, թարմացում, վերագործարկում, վիրուս, հակավիրուս,
            հաքերային հարձակում, սխալ 404, կախված համակարգիչ, աղբարկղ, թղթապանակ, առցանց խանութ, առցանց վճարում, բանկային քարտ, կրիպտոարժույթ, բիթքոյն,
            անվճար փորձաշրջան, բաժանորդագրություն, փոդքաստ, վիրտուալ իրականություն, խաղային վահանակ, ջոյսթիք, սելֆի ձող, փաուերբանկ, պաշտպանիչ ապակի, հեռախոսի պատյան,
            մատնահետք, դեմքի ճանաչում, նստած մարտկոց, էլեկտրական մեքենա, արբանյակ, տիեզերանավ, արևային վահանակ, հեռավար աշխատանք, տեսահսկում, նավիգատոր
            """;

        private const string InternetRu = """
            интернет, Wi-Fi, смартфон, планшет, ноутбук, мышка, клавиатура, экран, принтер, сканер,
            видеокамера, микрофон, умные часы, робот, дрон, искусственный интеллект, чат-бот, приложение, сайт, браузер,
            Google, YouTube, Instagram, TikTok, ВКонтакте, Telegram, WhatsApp, Netflix, Spotify, Википедия,
            социальная сеть, аватарка, заявка в друзья, подписчик, лайк, комментарий, сторис, пост, хештег, мем,
            эмодзи, стикер, вирусное видео, прямой эфир, инфлюенсер, тролль, спам, фейковая новость, чёрный список, групповой чат,
            голосовое сообщение, видеозвонок, пропущенный звонок, электронная почта, вложение, уведомление, беззвучный режим, авиарежим, Bluetooth, навигатор,
            QR-код, скриншот, фильтр, флешка, облачное хранилище, скачивание, обновление, перезагрузка, вирус, антивирус,
            хакерская атака, ошибка 404, зависший компьютер, корзина, папка, интернет-магазин, онлайн-оплата, банковская карта, криптовалюта, биткоин,
            бесплатная пробная версия, подписка, подкаст, виртуальная реальность, игровая приставка, джойстик, селфи-палка, пауэрбанк, защитное стекло, чехол,
            отпечаток пальца, распознавание лица, севшая батарея, электромобиль, спутник, ракета, солнечная панель, удалённая работа, видеонаблюдение, онлайн-урок
            """;

        private const string InternetEn = """
            internet, Wi-Fi, smartphone, tablet, laptop, keyboard, screen, printer, scanner, webcam,
            microphone, smartwatch, robot, drone, artificial intelligence, chatbot, app, website, browser, search engine,
            Google, YouTube, Instagram, TikTok, Facebook, Telegram, WhatsApp, Netflix, Spotify, Wikipedia,
            social network, profile picture, friend request, follower, like button, comment, story, hashtag, meme, emoji,
            sticker, viral video, live stream, influencer, troll, spam, fake news, blocked user, group chat, voice message,
            video call, missed call, email, attachment, notification, silent mode, flight mode, Bluetooth, GPS, QR code,
            screenshot, photo filter, memory stick, cloud storage, download, software update, restart, computer virus, antivirus, cyber attack,
            error 404, frozen computer, recycle bin, folder, copy and paste, online shop, online payment, bank card, cryptocurrency, Bitcoin,
            free trial, subscription, podcast, virtual reality, games console, joystick, selfie stick, power bank, screen protector, phone case,
            fingerprint, face recognition, flat battery, electric car, satellite, rocket, solar panel, remote work, CCTV, online lesson
            """;
    }
}
