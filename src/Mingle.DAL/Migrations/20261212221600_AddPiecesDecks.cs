using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Mingle.DAL.Content;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <summary>
    /// «Կտորներ»: the torn messages, and the clues and cases "who did it" puzzles are made from. Each card has a line a
    /// language, Armenian, English, Russian, as text | options. Ids follow the order: only add cards at the end.
    /// </summary>
    [DbContext(typeof(MingleDbContext))]
    [Migration("20261212221600_AddPiecesDecks")]
    public sealed class AddPiecesDecks : ContentMigration
    {
        public override ContentChange Content() => new()
        {
            Decks =
            [
                Deck("pieces-torn", en: "Pieces: torn messages", hy: "Կտորներ՝ պատռված նամակներ", ru: "Кусочки: разорванные письма",
                    Cards("torn", Messages)),
                Deck("pieces-who", en: "Pieces: who did it?", hy: "Կտորներ՝ ո՞վ է արել", ru: "Кусочки: кто это сделал?",
                    [.. Cards("clue", Clues), .. Cases.ReplaceLineEndings("\n").Split('\n').Select((line, i) =>
                    {
                        var c = line.Split(" | ");
                        return Card($"case-{i + 1:00}", "case", 1, [], hy: c[0], en: c[1], ru: c[2]);
                    })]),
            ],
        };

        private static Engine.Card[] Cards(string kind, string text) =>
            // A number like 20 000 stays on one line: its space becomes a non-breaking one.
            [.. Regex.Replace(text, @"(?<=\d) (?=\d{3}\b)", "\u00A0").ReplaceLineEndings("\n").Split("\n\n").Select((block, i) =>
            {
                var lines = block.Split('\n').Select(l => l.Split('|', StringSplitOptions.TrimEntries)).ToArray();
                return Card($"{kind}-{i + 1:00}", kind, 1, [], hy: lines[0][0], en: lines[1][0], ru: lines[2][0],
                    hyOptions: lines[0][1..], enOptions: lines[1][1..], ruOptions: lines[2][1..]);
            })];

        /// <summary>
        /// Question | right answer | three wrong ones | the message in four parts | a part of some other message.
        /// The wrong answers are what you get with a part missing.
        /// </summary>
        private const string Messages = """
            Ե՞րբ ենք հանդիպում։ | Շաբաթ, 19:00 | Ուրբաթ, 19:00 | Շաբաթ, 18:00 | Ուրբաթ, 18:00 | Հանդիպենք կամրջի մոտ, բայց ոչ թե | ուրբաթ, այլ հաջորդ օրը։ Եվ սովորականից | մեկ ժամ ուշ, որովհետև միշտ հանդիպում ենք | 18:00-ին։ | …իսկ կիրակի տատիկի մոտ ենք։
            When are we meeting? | Saturday, 19:00 | Friday, 19:00 | Saturday, 18:00 | Friday, 18:00 | Let's meet at the bridge, but not on | Friday, on the day after. And an hour later | than usual, because we always meet at | 18:00. | …and on Sunday we're at Grandma's.
            Когда встречаемся? | Суббота, 19:00 | Пятница, 19:00 | Суббота, 18:00 | Пятница, 18:00 | Давай встретимся у моста, но не в | пятницу, а на следующий день. И на час позже | обычного, ведь мы всегда встречаемся в | 18:00. | …а в воскресенье мы у бабушки.

            Ո՞րն է դռան կոդը։ | 804 | 408 | 402 | 844 | Դռան կոդի առաջին թիվը վերջինի | կրկնապատիկն է, մեջտեղում զրո է, | իսկ վերջինն այնքան է, որքան | ոտք ունի աթոռը։ | …հարևանի բնակարանը 27-ն է։
            What is the door code? | 804 | 408 | 402 | 844 | The first digit of the door code is the last one | doubled, the middle one is zero, | and the last is as many as | a chair has legs. | …the neighbour's flat is number 27.
            Какой код у двери? | 804 | 408 | 402 | 844 | Первая цифра кода — это последняя, | умноженная на два, в середине ноль, | а последняя — столько, сколько | ножек у стула. | …квартира соседа — номер 27.

            Ո՞ր ավտոբուսը նստել և որտե՞ղ իջնել։ | 10 համարը, թատրոնից մեկ կանգառ շուտ | 10 համարը, թատրոնի մոտ | 5 համարը, թատրոնից մեկ կանգառ շուտ | 5 համարը, թատրոնի մոտ | Կիրակի օրերին 5 համարի ավտոբուսը չի աշխատում, | իսկ այսօր կիրակի է։ Նստիր այն մեկը, որի համարը | երկու անգամ մեծ է, և իջիր | թատրոնից մեկ կանգառ շուտ։ | …տոմսը 100 դրամ է, մանր վերցրու։
            Which bus, and where to get off? | No. 10, one stop before the theatre | No. 10, at the theatre | No. 5, one stop before the theatre | No. 5, at the theatre | Bus number 5 doesn't run on Sundays, | and today is Sunday. Take the one whose number | is twice as big, and get off | one stop before the theatre. | …the ticket is 100 drams, bring change.
            На чём ехать и где выйти? | №10, за остановку до театра | №10, у театра | №5, за остановку до театра | №5, у театра | По воскресеньям автобус номер 5 не ходит, | а сегодня воскресенье. Садись на тот, чей номер | в два раза больше, и выходи | за одну остановку до театра. | …билет 100 драмов, возьми мелочь.

            Ի՞նչ գնել։ | Միայն շաքարավազ | Ձու և շաքարավազ | Ալյուր և շաքարավազ | Ձու և ալյուր | Տորթի համար պետք են ձու, ալյուր և | շաքարավազ։ Ալյուրը գտա, բայց շաքարավազի | տուփը դատարկ է։ Ձու չգնես, | հարևանը տասը հատ տվեց։ | …կաթն էլ լցրու կատվին։
            What to buy? | Only sugar | Eggs and sugar | Flour and sugar | Eggs and flour | For the cake we need eggs, flour and | sugar. I've found the flour, but the sugar | jar is empty. Don't buy eggs, | the neighbour gave us ten. | …and pour the cat some milk.
            Что купить? | Только сахар | Яйца и сахар | Муку и сахар | Яйца и муку | Для торта нужны яйца, мука и | сахар. Мука нашлась, а вот банка с сахаром | пустая. Яйца не покупай, | соседка дала десяток. | …и налей кошке молока.

            Ո՞ր հարկում եմ ապրում։ | 6-րդ | 5-րդ | 4-րդ | 7-րդ | Ես ապրում եմ Գոռից երկու հարկ վերև, | Գոռը՝ ատամնաբույժից | մեկ հարկ ներքև, իսկ ատամնաբույժը | հինգերորդ հարկում է։ | …վերելակն այսօր չի աշխատում։
            Which floor do I live on? | 6th | 5th | 4th | 7th | I live two floors above Gor, | Gor lives one floor | below the dentist, and the dentist is | on the fifth floor. | …the lift is out of order today.
            На каком этаже я живу? | На 6-м | На 5-м | На 4-м | На 7-м | Я живу на два этажа выше Гора, | Гор — на этаж | ниже зубного врача, а зубной врач — | на пятом этаже. | …лифт сегодня не работает.

            Ինչպիսի՞ շարֆ գնել պապիկի համար։ | Կանաչ, բամբակյա | Կանաչ, բրդյա | Կապույտ, բամբակյա | Կապույտ, բրդյա | Պապիկին կապույտ շարֆ չգնես, նա հիմա ուզում է | մայրիկի շարֆի գույնից, միայն թե | ոչ թե բրդյա, այլ բամբակյա։ Իսկ մայրիկինը | կանաչ է ու բրդյա։ | …տատիկի ձեռնոցները սպիտակ են։
            Which scarf to buy for Grandpa? | Green, cotton | Green, wool | Blue, cotton | Blue, wool | Don't get Grandpa a blue scarf, he now wants | the same colour as Mum's, only | cotton, not wool. And Mum's | is green and made of wool. | …Grandma's gloves are white.
            Какой шарф купить дедушке? | Зелёный, хлопковый | Зелёный, шерстяной | Синий, хлопковый | Синий, шерстяной | Синий шарф дедушке не бери, он теперь хочет | такого же цвета, как у мамы, только | не шерстяной, а хлопковый. А у мамы — | зелёный и шерстяной. | …бабушкины перчатки белые.

            Քանի՞ աթոռ է պակասում։ | 3 | 1 | 5 | 2 | Ութ հոգի ենք, բայց Արամն ու Լիլիթը | չեն գա։ Փոխարենը Անին բերում է | իր երկու եղբայրներին։ Իսկ տանը | ընդամենը հինգ աթոռ կա։ | …ափսեները տասներկուսն են։
            How many chairs are missing? | 3 | 1 | 5 | 2 | There are eight of us, but Aram and Lilit | aren't coming. Ani, though, is bringing | her two brothers. And at home | there are only five chairs. | …there are twelve plates.
            Сколько стульев не хватает? | 3 | 1 | 5 | 2 | Нас восемь, но Арам и Лилит | не придут. Зато Ани приводит | двух своих братьев. А дома | всего пять стульев. | …тарелок двенадцать.

            Ժամը քանիսի՞ն լինել կառամատում։ | 10:10 | 10:30 | 9:20 | 10:50 | 9:40-ի գնացքը չեղարկվել է, | հաջորդը դրանից 50 րոպե հետո է։ | Կառամատում եղիր դրա մեկնումից | քսան րոպե շուտ։ | …ճանապարհը երեք ժամ է։
            What time to be on the platform? | 10:10 | 10:30 | 9:20 | 10:50 | The 9:40 train is cancelled, | the next one is 50 minutes after it. | Be on the platform | twenty minutes before that one leaves. | …the trip takes three hours.
            Во сколько быть на платформе? | 10:10 | 10:30 | 9:20 | 10:50 | Поезд в 9:40 отменили, | следующий — через 50 минут после него. | Будь на платформе | за двадцать минут до его отправления. | …ехать три часа.

            Որտե՞ղ է բանալին։ | Դռան ձախ կողմի ծաղկամանում | Դռան աջ կողմի ծաղկամանում | Գորգի տակ | Փոստարկղում | Բանալին այլևս գորգի տակ չէ, տեղափոխեցի | ծաղկաման։ Դռան մոտ երկուսն են. աջինը | դատարկ է, նայիր | մյուսում։ | …փոստարկղը վաղուց կոտրված է։
            Where is the key? | In the pot left of the door | In the pot right of the door | Under the mat | In the letterbox | The key is no longer under the mat, it's now | in a flowerpot. There are two by the door: the right one | is empty, so look | in the other. | …the letterbox has been broken for ages.
            Где ключ? | В горшке слева от двери | В горшке справа от двери | Под ковриком | В почтовом ящике | Ключ больше не под ковриком, теперь он | в цветочном горшке. У двери их два: правый | пустой, так что смотри | в другом. | …почтовый ящик давно сломан.

            Քանի՞ տարեկան է եղբայրս։ | 16 | 22 | 14 | 8 | Քույրս ինձնից երեք տարով | փոքր է, իսկ եղբայրս քրոջիցս | երկու անգամ մեծ է։ Ես | տասնմեկ տարեկան եմ։ | …պապիկը յոթանասուն է դառնում։
            How old is my brother? | 16 | 22 | 14 | 8 | My sister is three years | younger than me, and my brother is | twice my sister's age. I am | eleven years old. | …Grandpa is turning seventy.
            Сколько лет моему брату? | 16 | 22 | 14 | 8 | Моя сестра на три года | младше меня, а брат | вдвое старше сестры. Мне | одиннадцать лет. | …дедушке исполняется семьдесят.

            Որքա՞ն պետք է ինձ ուղարկես։ | 1000 դրամ | 2000 դրամ | 3000 դրամ | 4000 դրամ | Ընթրիքը 10 000 դրամ էր, ես եմ վճարել, տաքսին՝ | 6000, վճարել ես դու։ Ամեն ինչ կիսում ենք | հավասար։ Բայց հիշիր, որ երեկվանից | ես քեզ 1000 դրամ պարտք եմ։ | …թեյավճարը կանխիկ թողեցինք։
            How much should you send me? | 1000 drams | 2000 drams | 3000 drams | 4000 drams | Dinner was 10,000 drams, I paid; the taxi was | 6000, you paid. We split everything | evenly. But remember that since yesterday | I owe you 1000 drams. | …we left the tip in cash.
            Сколько денег ты мне переводишь? | 1000 драмов | 2000 драмов | 3000 драмов | 4000 драмов | Ужин стоил 10 000 драмов, за него плачу я, такси — | 6000, за него платишь ты. Всё делим | поровну. Но не забудь, что со вчера | за мной долг тебе — 1000 драмов. | …чаевые оставили наличными.

            Ֆիլմից հետո քանի՞ րոպե ունենք մետրոյին հասնելու։ | 15 | 30 | 45 | 60 | Ֆիլմը նշված է 20:30-ին, բայց սկզբում | տասնհինգ րոպե գովազդ է։ Ինքը տևում է | ուղիղ երկու ժամ, իսկ վերջին մետրոն | 23:00-ին է։ | …ադիբուդին ես կգնեմ։
            How many minutes do we have to catch the metro after the film? | 15 | 30 | 45 | 60 | The film is listed for 20:30, but first there are | fifteen minutes of ads. The film itself runs | exactly two hours, and the last metro | is at 23:00. | …I'll get the popcorn.
            Сколько минут останется после фильма, чтобы успеть на метро? | 15 | 30 | 45 | 60 | Фильм указан на 20:30, но сначала | пятнадцать минут рекламы. Сам он идёт | ровно два часа, а последнее метро — | в 23:00. | …попкорн с меня.

            Ո՞րն է գաղտնաբառը։ | ՄԻԲ12 | ԲԻՄ12 | ՄԻԲ21 | ԲԻՄ21 | Գաղտնաբառը մեր շան անունն է՝ գրված | հակառակ կողմից, իսկ վերջում՝ | մեր բնակարանի համարը։ Շան անունը ԲԻՄ է, | բնակարանը՝ 12-ը։ | …կատուն երկու տարեկան է։
            What is the password? | MIB12 | BIM12 | MIB21 | BIM21 | The password is our dog's name written | backwards, and at the end | the number of our flat. The dog is called BIM, | the flat is 12. | …the cat is two years old.
            Какой пароль? | МИБ12 | БИМ12 | МИБ21 | БИМ21 | Пароль — это имя нашей собаки, написанное | задом наперёд, а в конце — | номер нашей квартиры. Собаку зовут БИМ, | квартира 12. | …кошке два года.

            Ի՞նչ վերցնել արշավին։ | Հարմար կոշիկ և տաք բաճկոն | Հարմար կոշիկ և անձրևանոց | Սանդալ և տաք բաճկոն | Սանդալ և անձրևանոց | Առավոտյան անձրև է, բայց մենք դուրս ենք գալիս | ճաշից հետո, երբ արդեն չոր է։ Ճանապարհը | քարքարոտ է, վեց կիլոմետր վերելք, | իսկ գագաթին սառը քամի է։ | …քարտեզն ինձ մոտ է։
            What to take on the hike? | Good shoes and a warm jacket | Good shoes and an umbrella | Sandals and a warm jacket | Sandals and an umbrella | It's raining in the morning, but we set off | after lunch, when it's dry. The path | is rocky, six kilometres uphill, | and at the top there's a cold wind. | …I have the map.
            Что взять в поход? | Удобную обувь и тёплую куртку | Удобную обувь и зонт | Сандалии и тёплую куртку | Сандалии и зонт | Утром дождь, но мы выходим | после обеда, когда уже сухо. Тропа | каменистая, шесть километров вверх, | а на вершине холодный ветер. | …карта у меня.

            Ո՞վ է նստած Անիի կողքին։ | Արամը | Գոռը | Լիլիթը | Ոչ ոք | Չորսով նստած ենք մի շարքով, պատուհանի մոտ՝ | եզրին, Անին է։ Գոռը | Անիի կողքին չէ, իսկ Լիլիթը նստած է ուղիղ | Գոռի և Արամի միջև։ | …դռան մոտ դատարկ սեղան կա։
            Who is sitting next to Ani? | Aram | Gor | Lilit | Nobody | The four of us sit in one row; by the window, | at the end, is Ani. Gor | is not next to Ani, and Lilit sits right | between Gor and Aram. | …there's an empty table by the door.
            Кто сидит рядом с Ани? | Арам | Гор | Лилит | Никто | Мы вчетвером сидим в один ряд, у окна, | с краю, — Ани. Гор | не рядом с Ани, а Лилит сидит ровно | между Гором и Арамом. | …у двери есть свободный столик.

            Որտե՞ղ է մեքենան։ | −3 հարկ, կապույտ գոտի | −1 հարկ, կապույտ գոտի | −3 հարկ, կարմիր գոտի | −1 հարկ, կարմիր գոտի | Ավտոկայանատեղիի մուտքը −2 հարկում է, մեքենան՝ | մեկ հարկ ներքև։ Այս անգամ | ոչ թե կարմիր գոտում է, ինչպես միշտ, | այլ կապույտում։ | …վճարումը մուտքի մոտ է։
            Where is the car? | Level −3, blue zone | Level −1, blue zone | Level −3, red zone | Level −1, red zone | You enter the car park on level −2, the car is | one level down. This time | it's not in the red zone as always, | but in the blue one. | …you pay at the entrance.
            Где машина? | Этаж −3, синяя зона | Этаж −1, синяя зона | Этаж −3, красная зона | Этаж −1, красная зона | Вход на парковку на этаже −2, машина — | этажом ниже. На этот раз | она не в красной зоне, как всегда, | а в синей. | …оплата у входа.

            Այսօր դեռ քանի՞ կաթիլ պետք է տալ կատվին։ | 4 | 6 | 2 | 8 | Կատվին օրական երկու անգամ կաթիլ ենք տալիս՝ առավոտյան | երկու հատ, իսկ երեկոյան՝ դրանից | կրկնակի շատ։ Այսօր առավոտվա բաժինն | արդեն տվել եմ։ | …շանը երեկ լողացրինք։
            How many drops does the cat still need today? | 4 | 6 | 2 | 8 | The cat gets its drops twice a day: in the morning | two, and in the evening | double that. Today's morning share | I've already given. | …we washed the dog yesterday.
            Сколько капель кошке ещё дать сегодня? | 4 | 6 | 2 | 8 | Кошке капли дают дважды в день: утром | две, а вечером — | вдвое больше. Сегодняшняя утренняя порция | уже дана. | …собаку вчера помыли.

            Ժամը քանիսի՞ն դուրս կգամ՝ Երևանի ժամով։ | 18:00 | 17:00 | 15:00 | 14:00 | Իմ ժամացույցով վայրէջք եմ կատարում 14:00-ին, | բայց այն դեռ Փարիզի ժամն է ցույց տալիս, | իսկ Երևանում երեք ժամով ավելի է։ Դուրս կգամ | վայրէջքից մեկ ժամ հետո։ | …ճամպրուկս կարմիր է։
            What time will I come out, Yerevan time? | 18:00 | 17:00 | 15:00 | 14:00 | By my watch I land at 14:00, | but it still shows Paris time, | and in Yerevan it's three hours later. I'll come out | one hour after landing. | …my suitcase is red.
            Во сколько я выйду по ереванскому времени? | В 18:00 | В 17:00 | В 15:00 | В 14:00 | По моим часам посадка в 14:00, | но они ещё показывают парижское время, | а в Ереване на три часа больше. Я выйду | через час после посадки. | …чемодан у меня красный.

            Քանի՞ բաժակ բրինձ եփել։ | 3 | 4 | 2 | 6 | Չորս հոգու համար երկու բաժակ | բրինձն է բավական։ Այսօր ութ հոգի ենք, | բայց նրանցից երկուսը | բրինձ չեն ուտում։ | …աղը դիր ամենավերջում։
            How many cups of rice to cook? | 3 | 4 | 2 | 6 | For four people two cups | of rice are enough. Today we are eight, | but two of them | don't eat rice. | …add the salt at the very end.
            Сколько стаканов риса варить? | 3 | 4 | 2 | 6 | На четверых хватает двух стаканов | риса. Сегодня нас восемь, | но двое из них | рис не едят. | …соль добавь в самом конце.

            Ո՞ր ձագուկն է քոնը։ | Շեկը | Սպիտակը | Սևը | Դեռ ոչ մեկը | Երեք ձագուկ կա՝ սև, սպիտակ և շեկ։ Սևը | խոստացել եմ մորաքրոջս։ Սպիտակն | աղջիկ է, իսկ դու ուզում էիր | տղա։ | …կերն արդեն գնել եմ։
            Which kitten is yours? | The ginger one | The white one | The black one | None yet | There are three kittens: black, white and ginger. The black one | is promised to my aunt. The white one | is a girl, and you wanted | a boy. | …I've already bought the food.
            Какой котёнок твой? | Рыжий | Белый | Чёрный | Пока никакой | Котят трое: чёрный, белый и рыжий. Чёрного | ждёт моя тётя. Белый — | это девочка, а тебе хотелось | мальчика. | …корм уже куплен.

            Ո՞ր օրվա տոմսեր ենք գնում և ի՞նչ գումարով։ | Հինգշաբթի, 10 000 դրամ | Հինգշաբթի, 20 000 դրամ | Շաբաթ, 20 000 դրամ | Ուրբաթ, 10 000 դրամ | Ուրբաթվա տոմսերն արդեն սպառվել են։ Շաբաթվանը | 10 000 դրամ է, դա շատ է. հինգշաբթիինը | դրա կեսն արժե։ Վերցրու հինգշաբթվա | երկու տոմս։ | …համերգը երկու ժամ է։
            Tickets for which day, and how much in total? | Thursday, 10,000 drams | Thursday, 20,000 drams | Saturday, 20,000 drams | Friday, 10,000 drams | Friday tickets are sold out. Saturday's | cost 10,000 drams, that's too much; Thursday's | are half that price. Get two | for Thursday. | …the concert is two hours long.
            Билеты на какой день и сколько всего? | Четверг, 10 000 драмов | Четверг, 20 000 драмов | Суббота, 20 000 драмов | Пятница, 10 000 драмов | Билеты на пятницу раскуплены. На субботу — | 10 000 драмов, это дорого, а на четверг — | вдвое дешевле. Бери на четверг | два билета. | …концерт идёт два часа.

            Ինչպե՞ս գնալ մետրոյից։ | Ձախ, հետո երրորդ փողոցով աջ | Աջ, հետո երրորդ փողոցով աջ | Ձախ, հետո երկրորդ փողոցով աջ | Ձախ, հետո երրորդ փողոցով ձախ | Մետրոյից դուրս արի ու մի՛ լսիր քարտեզին. այն ասում է՝ աջ, | իսկ դու գնա հակառակ կողմ։ Երկու փողոց | բաց թող, հաջորդով | թեքվիր աջ։ | …շենքը դեղին է։
            How to get there from the metro? | Left, then the third street right | Right, then the third street right | Left, then the second street right | Left, then the third street left | Come out of the metro and don't trust the map: it says right, | but you go the other way. Pass two | streets, and at the next one | turn right. | …the building is yellow.
            Как идти от метро? | Налево, потом на третьей улице направо | Направо, потом на третьей улице направо | Налево, потом на второй улице направо | Налево, потом на третьей улице налево | Выйди из метро и не верь карте: она говорит «направо», | а ты иди в другую сторону. Две улицы | пропусти, а на следующей | поверни направо. | …дом жёлтый.

            Ե՞րբ է մայրիկի ծննդյան օրը։ | Հունվարի 5 | Հունվարի 7 | Դեկտեմբերի 22 | Դեկտեմբերի 29 | Մայրիկի ծննդյան օրը հայրիկինից | ուղիղ մեկ շաբաթ հետո է։ Իսկ հայրիկինը | դեկտեմբերի 31-ից | երկու օր առաջ է։ | …տորթը ես կպատվիրեմ։
            When is Mum's birthday? | 5 January | 7 January | 22 December | 29 December | Mum's birthday is | exactly one week after Dad's. And Dad's | is two days before | 31 December. | …I'll order the cake.
            Когда день рождения у мамы? | 5 января | 7 января | 22 декабря | 29 декабря | Мамин день рождения — ровно | через неделю после папиного. А папин — | за два дня до | 31 декабря. | …торт закажу я.

            Ինչպե՞ս միացնել մեծ լույսը։ | Աջ կոճակը երկու անգամ սեղմել | Աջ կոճակը մեկ անգամ սեղմել | Ձախ կոճակը երկու անգամ սեղմել | Մեջտեղի կոճակը մեկ անգամ սեղմել | Պատին երեք կոճակ կա. ձախը օդափոխիչինն է, | մեջտեղինը չի աշխատում։ Մնացածը | մեկ անգամ սեղմելիս գիշերալամպն է միացնում, | երկու անգամ՝ մեծ լույսը։ | …լամպը երեկ եմ փոխել։
            How to turn on the main light? | Press the right switch twice | Press the right switch once | Press the left switch twice | Press the middle switch once | There are three switches on the wall: the left one is for the fan, | the middle one doesn't work. The other one | turns on the night light if you press it once, | and the main light if you press it twice. | …I changed the bulb yesterday.
            Как включить большой свет? | Нажать правую кнопку два раза | Нажать правую кнопку один раз | Нажать левую кнопку два раза | Нажать среднюю кнопку один раз | На стене три кнопки: левая — для вентилятора, | средняя не работает. Оставшаяся | с одного нажатия включает ночник, | а с двух — большой свет. | …лампочка новая, вчера поменяли.

            Ո՞ր շենքի մոտ կանչել տաքսին։ | 16 | 14 | 12 | 28 | Տաքսին մեր շենքի մոտ մի՛ կանչիր, փողոցը փակ է։ | Կանչիր հարևան շենքի մոտ. դրա համարը մերից | երկուսով մեծ է։ Իսկ մերը | 14-ն է։ | …վարորդի անունը Կարեն է։
            Which building to call the taxi to? | 16 | 14 | 12 | 28 | Don't call the taxi to our building, the street is closed. | Call it to the one next door: its number is bigger than ours | by two. And ours | is 14. | …the driver's name is Karen.
            К какому дому вызвать такси? | 16 | 14 | 12 | 28 | Не вызывай такси к нашему дому, улица перекрыта. | Вызови к соседнему: его номер больше нашего | на два. А наш — | 14. | …водителя зовут Карен.

            Ո՞ր վարժություններն են մնացել։ | 5 և 9 | 5, 7 և 9 | 4, 6 և 8 | 5 և 7 | Տնային աշխատանքը 4-ից մինչև | 9-րդ վարժություններն են, բայց | միայն կենտ համարները։ Յոթերորդն էլ | դասարանում արեցինք։ | …վաղը ֆիզկուլտուրա կա։
            Which exercises are left? | 5 and 9 | 5, 7 and 9 | 4, 6 and 8 | 5 and 7 | The homework is exercises 4 to | 9, but | only the odd numbers. And the seventh | we did in class. | …there's PE tomorrow.
            Какие упражнения остались? | 5 и 9 | 5, 7 и 9 | 4, 6 и 8 | 5 и 7 | На дом — упражнения с 4-го по | 9-е, но | только нечётные. А седьмое | мы сделали в классе. | …завтра физкультура.

            Ո՞ր ֆիլմն ենք նայում։ | Դետեկտիվը | Կատակերգությունը | Սարսափ ֆիլմը | Մուլտֆիլմը | Այսօր չորս ֆիլմ կա՝ սարսափ, կատակերգություն, մուլտֆիլմ և դետեկտիվ։ | Անին սարսափ ֆիլմ չի նայում, | Գոռը կատակերգությունն արդեն տեսել է, | իսկ մուլտֆիլմի տոմսերը վերջացել են։ | …դահլիճը երկրորդ հարկում է։
            Which film are we watching? | The detective film | The comedy | The horror film | The cartoon | There are four films today: a horror, a comedy, a cartoon and a detective film. | Ani doesn't watch horror, | Gor has already seen the comedy, | and the cartoon is sold out. | …the hall is on the second floor.
            Какой фильм смотрим? | Детектив | Комедию | Фильм ужасов | Мультфильм | Сегодня четыре фильма: ужасы, комедия, мультфильм и детектив. | Ани ужасы не смотрит, | комедию Гор уже знает наизусть, | а билеты на мультфильм кончились. | …зал на втором этаже.

            Քանի՞ կիլոմետր է մնում ճաշից հետո։ | 4 | 6 | 8 | 3 | Այսօր քայլում ենք 12 կիլոմետր. | մեկ երրորդը՝ մինչև նախաճաշ, | մնացածի կեսը՝ մինչև ճաշ, իսկ վերջին մասը՝ | ճաշից հետո։ | …ջուր կա երկրորդ կանգառում։
            How many kilometres are left after lunch? | 4 | 6 | 8 | 3 | Today we walk 12 kilometres: | a third before breakfast, | half of what's left before lunch, and the last part | after lunch. | …there's water at the second stop.
            Сколько километров останется после обеда? | 4 | 6 | 8 | 3 | Сегодня идём 12 километров: | треть — до завтрака, | половину остатка — до обеда, а последнюю часть — | после обеда. | …вода есть на второй остановке.

            Քանի՞ կիլոգրամ կկշռի ճամպրուկը։ | 20 | 18 | 25 | 23 | Ճամպրուկը գրքերի հետ 23 կիլոգրամ է։ | Գրքերը հինգ կիլոգրամ են. դրանք հանիր, | ուսապարկիս մեջ դիր, իսկ փոխարենը | երկու կիլոգրամանոց նվերն ավելացրու։ | …անձնագրերը սեղանին են։
            How many kilos will the suitcase weigh? | 20 | 18 | 25 | 23 | With the books, the suitcase weighs 23 kilos. | The books are five kilos: take them out, | put them in my backpack, and instead | add the two-kilo present. | …the passports are on the table.
            Сколько килограммов будет весить чемодан? | 20 | 18 | 25 | 23 | Чемодан с книгами весит 23 килограмма. | Книги — это пять килограммов: вынь их, | положи в мой рюкзак, а вместо них | добавь подарок на два килограмма. | …паспорта на столе.

            Ո՞վ է նվեր տալիս Անիին։ | Արամը | Լիլիթը | Գոռը | Ոչ ոք | Չորսով նվերներ ենք փոխանակում, ամեն մեկը՝ մեկ հոգու։ | Անին տալիս է Գոռին, | Գոռը՝ Լիլիթին, | իսկ Լիլիթը՝ ոչ թե Անիին, այլ Արամին։ | …նվերը՝ մինչև 5000 դրամ։
            Who gives a present to Ani? | Aram | Lilit | Gor | Nobody | The four of us are swapping presents, one each. | Ani gives hers to Gor, | Gor to Lilit, | and Lilit not to Ani but to Aram. | …presents up to 5000 drams.
            Кто дарит подарок Ани? | Арам | Лилит | Гор | Никто | Мы вчетвером меняемся подарками, каждый дарит один. | Ани дарит Гору, | Гор — Лилит, | а Лилит — не Ани, а Араму. | …подарок до 5000 драмов.

            Ո՞րն է պահարանի կոդը։ | 0914 | 1409 | 0314 | 1403 | Պահարանի կոդը մեր հարսանիքի օրն է, բայց | սկզբում ամիսն է, հետո՝ օրը։ Հարսանիքը | մարտին չէր, դա նշանդրեքն էր, այլ՝ սեպտեմբերի | 14-ին։ | …մատանին երկրորդ դարակում է։
            What is the safe's code? | 0914 | 1409 | 0314 | 1403 | The safe's code is our wedding day, but | the month comes first, then the day. The wedding | wasn't in March, that was the engagement, but on | 14 September. | …the ring is on the second shelf.
            Какой код у сейфа? | 0914 | 1409 | 0314 | 1403 | Код сейфа — день нашей свадьбы, но | сначала месяц, потом день. Свадьба была | не в марте, в марте была помолвка, а | 14 сентября. | …кольцо на второй полке.

            Քանի՞ կտոր պիցցա է պակասում։ | 1 | 2 | 3 | Բոլորին բավարարում է | Մեկ պիցցա ունենք, ութ կտոր։ Մենք | հինգ հոգի ենք, բոլորն ուզում են երկու կտոր, | բացի Գոռից. նա ուզում է | միայն մեկը։ | …սոուսը սառնարանում է։
            How many slices of pizza are missing? | 1 | 2 | 3 | There is enough | We have one pizza, eight slices. There are | five of us, everyone wants two slices | except Gor, who wants | only one. | …the sauce is in the fridge.
            Скольких кусков пиццы не хватает? | Одного | Двух | Трёх | Всем хватит | У нас одна пицца, восемь кусков. Нас | пятеро, все хотят по два куска, | кроме Гора: он хочет | только один. | …соус в холодильнике.

            Ո՞ր ծաղիկը ջրել հինգշաբթի։ | Միայն ֆիկուսը | Ֆիկուսն ու կակտուսը | Ֆիկուսն ու խոլորձը | Ոչ մեկը | Կակտուսն ամիսը մեկ ենք ջրում, երեկ ջրել եմ։ | Ֆիկուսը՝ երեք օրը մեկ, վերջին անգամ | երկուշաբթի էր։ Խոլորձին | այս շաբաթ ձեռք մի՛ տուր։ | …պատուհանը փակ պահիր։
            Which plant to water on Thursday? | Only the ficus | The ficus and the cactus | The ficus and the orchid | None | The cactus is watered once a month, I did it yesterday. | The ficus every three days, and the last time | was Monday. The orchid: | don't touch it this week. | …keep the window closed.
            Что полить в четверг? | Только фикус | Фикус и кактус | Фикус и орхидею | Ничего | Кактус поливаем раз в месяц, последний раз — вчера. | Фикус — раз в три дня, в последний раз это было | в понедельник. Орхидею | на этой неделе не трогай. | …окно держи закрытым.

            Որտե՞ղ կարելի է շանն արձակել։ | Կամրջից այն կողմ՝ դաշտում | Այգում | Գետափին | Կամրջի վրա | Շանն այգի մի՛ տար, այնտեղ վերանորոգում է։ | Գնացեք գետափով, բայց այնտեղ | կապից մի՛ արձակիր. անցեք կամուրջը, | դաշտում թող վազի։ | …գնդակը պայուսակում է։
            Where can the dog be let off the lead? | In the field beyond the bridge | In the park | On the riverbank | On the bridge | Don't take the dog to the park, they're doing repairs there. | Walk along the river, but there | keep it on the lead; cross the bridge | and let it run in the field. | …the ball is in the bag.
            Где можно спустить собаку с поводка? | В поле за мостом | В парке | На берегу | На мосту | В парк собаку не веди, там ремонт. | Идите вдоль реки, но там | с поводка не спускай; перейдите мост, | и пусть бегает в поле. | …мячик в сумке.

            Ո՞վ եղավ երկրորդը։ | Արամը | Գոռը | Լիլիթը | Անին | Վազքում չորս հոգի էինք։ Գոռը | վերջնագծին հասավ Անիից շուտ, | բայց Արամից ուշ։ Իսկ Լիլիթը | նույնիսկ Արամից շուտ հասավ։ | …մրցանակը շոկոլադ էր։
            Who came second? | Aram | Gor | Lilit | Ani | There were four in the race. Gor | reached the finish before Ani | but after Aram. And Lilit | got there even before Aram. | …the prize was chocolate.
            Кто на втором месте? | Арам | Гор | Лилит | Ани | В забеге было четверо. Гор | на финише раньше Ани, | но позже Арама. А Лилит — | даже раньше Арама. | …приз — шоколадка.

            Ո՞ր տուփը բերել։ | Կարմիրը | Կապույտը | Երկուսն էլ | Ոչ մեկը | Լուսանկարները կարմիր տուփում էին, նամակները՝ | կապույտում։ Բայց երեկ | դրանք տեղերով փոխեցի։ Բեր ինձ այն տուփը, | որտեղ հիմա նամակներն են։ | …սանդուղքը պատշգամբում է։
            Which box to bring? | The red one | The blue one | Both | Neither | The photos were in the red box, the letters | in the blue one. But yesterday | I swapped them. Bring me the box | where the letters are now. | …the ladder is on the balcony.
            Какую коробку принести? | Красную | Синюю | Обе | Никакую | Фотографии лежали в красной коробке, письма — | в синей. Но вчера | они поменялись местами. Принеси ту, | где письма сейчас. | …лестница на балконе.

            Ի՞նչ է ուզում Անին։ | Թեյ՝ շաքարով, առանց կաթի | Թեյ՝ կաթով, առանց շաքարի | Սուրճ՝ շաքարով, առանց կաթի | Սուրճ՝ կաթով, առանց շաքարի | Ինձ համար սուրճ վերցրու՝ կաթով, առանց շաքարի, | իսկ Անիի համար՝ լրիվ հակառակը՝ | առանց կաթի, շաքարով։ Չէ, սպասիր, Անին սուրճի փոխարեն | հիմա թեյ է ուզում, մնացածը նույնն է։ | …թխվածքը երկուսի համար է։
            What does Ani want? | Tea with sugar, no milk | Tea with milk, no sugar | Coffee with sugar, no milk | Coffee with milk, no sugar | Get me a coffee with milk, no sugar, | and for Ani exactly the opposite: | no milk, with sugar. No, wait, instead of coffee Ani | now wants tea, the rest stays the same. | …the cake is for two.
            Чего хочет Ани? | Чай с сахаром, без молока | Чай с молоком, без сахара | Кофе с сахаром, без молока | Кофе с молоком, без сахара | Мне возьми кофе с молоком, без сахара, | а для Ани — всё наоборот: | без молока, с сахаром. Нет, стой, вместо кофе Ани | теперь хочет чай, остальное так же. | …пирожное на двоих.

            Վերևից ո՞ր դարակում է գիրքը։ | Հինգերորդ | Չորրորդ | Երկրորդ | Վեցերորդ | Գիրքը ներքևից երկրորդ դարակում է, բայց | ներքևը տուփերով փակված է, | դրա համար հաշվիր վերևից։ Դարակներն ընդամենը | վեցն են։ | …կազմը մաշված է։
            Which shelf from the top is the book on? | The fifth | The fourth | The second | The sixth | The book is on the second shelf from the bottom, but | the bottom is blocked by boxes, | so count from the top. There are | six shelves in all. | …the cover is worn.
            На какой полке сверху стоит книга? | На пятой | На четвёртой | На второй | На шестой | Книга на второй полке снизу, но | низ заставлен коробками, | поэтому считай сверху. Всего полок | шесть. | …обложка потёртая.

            Ե՞րբ հանձնել զեկույցը։ | Հինգշաբթի | Ուրբաթ | Չորեքշաբթի | Երեքշաբթի | Զեկույցը պետք է հանձնեինք չորեքշաբթի, | բայց ղեկավարը երկու օրով հետաձգեց։ | Հետո միտքը փոխեց ու այդ նոր օրից | մեկ օր շուտ է ուզում։ | …ժողովը երրորդ հարկում է։
            When is the report due? | Thursday | Friday | Wednesday | Tuesday | The report was due on Wednesday, | but the boss moved it two days later. | Then the boss had second thoughts and now wants it | one day before that new date. | …the meeting is on the third floor.
            Когда сдавать отчёт? | В четверг | В пятницу | В среду | Во вторник | Отчёт надо было сдать в среду, | но начальство перенесло срок на два дня позже. | Потом там передумали и ждут его | на день раньше нового срока. | …собрание на третьем этаже.

            Քանի՞ վրան վերցնել։ | 2 | 1 | 3 | 4 | Յոթ հոգի ենք։ Երկուսը քնելու են մեքենայում, | ես՝ ցանցաճոճում, մյուսները՝ վրաններում։ | Մեկ վրանում տեղավորվում է | երեք հոգի։ | …լապտերի մարտկոցը նոր է։
            How many tents to take? | 2 | 1 | 3 | 4 | There are seven of us. Two will sleep in the car, | I'll be in the hammock, the others in tents. | One tent fits | three people. | …the torch has new batteries.
            Сколько палаток брать? | 2 | 1 | 3 | 4 | Нас семеро. Двое будут спать в машине, | я — в гамаке, остальные — в палатках. | В одну палатку помещаются | трое. | …батарейки в фонарике новые.
            """;

        /// <summary>
        /// A clue about whoever did it | the fact that rules out one person | the same about two. Russian facts stay in
        /// the present tense or go without a verb, so they fit a man and a woman alike.
        /// </summary>
        private const string Clues = """
            Դա անողը կարմիր հագուստով չէր։ | {@ը} ամբողջ երեկո կարմիր սվիտերով էր։ | {@ը} ամբողջ երեկո կարմիր սվիտերներով էին։
            Whoever did it wasn't wearing red. | {@} was in a red sweater all evening. | {@} were both in red sweaters all evening.
            На том, кто это сделал, не было ничего красного. | {@} — весь вечер в красном свитере. | {@} — весь вечер в красных свитерах.

            Ժամը ութին դեռ ամեն ինչ կարգին էր։ | {@ը} յոթին գնաց տուն և այլևս չվերադարձավ։ | {@ը} յոթին գնացին տուն և այլևս չվերադարձան։
            At eight o'clock everything was still fine. | {@} went home at seven and didn't come back. | {@} went home at seven and didn't come back.
            В восемь часов всё ещё было в порядке. | {@} в семь уходит домой и больше не возвращается. | {@} в семь уходят домой и больше не возвращаются.

            Դա անողն առանց աթոռի հասնում է վերևի դարակին։ | {@ը} չի հասնում վերևի դարակին, նույնիսկ ոտնաթաթերի վրա։ | {@ը} չեն հասնում վերևի դարակին, նույնիսկ ոտնաթաթերի վրա։
            Whoever did it can reach the top shelf without a chair. | {@} can't reach the top shelf, even on tiptoe. | {@} can't reach the top shelf, even on tiptoe.
            Тот, кто это сделал, достаёт до верхней полки без стула. | {@} не достаёт до верхней полки даже на цыпочках. | {@} не достают до верхней полки даже на цыпочках.

            Շունը ձայն չհանեց. դա անողին նա լավ է ճանաչում։ | {@ը} այստեղ առաջին անգամ է, շունը նրան չի ճանաչում։ | {@ը} այստեղ առաջին անգամ են, շունը նրանց չի ճանաչում։
            The dog didn't make a sound: it knows whoever did it well. | {@} is here for the first time and is a stranger to the dog. | {@} are here for the first time and are strangers to the dog.
            Собака даже не залаяла: того, кто это сделал, она хорошо знает. | {@} здесь впервые, для собаки это чужой человек. | {@} здесь впервые, для собаки это чужие люди.

            Դա անողը պահարանի բանալի ունի։ | {@ը} պահարանի բանալի չունի։ | {@ը} պահարանի բանալի չունեն։
            Whoever did it has a key to the cupboard. | {@} has no key to the cupboard. | {@} have no key to the cupboard.
            У того, кто это сделал, есть ключ от шкафа. | {@} не имеет ключа от шкафа. | {@} не имеют ключа от шкафа.

            Դա անողը ձախլիկ է։ | {@ը} աջլիկ է։ | {@ը} աջլիկ են։
            Whoever did it is left-handed. | {@} is right-handed. | {@} are both right-handed.
            Тот, кто это сделал, — левша. | {@} — правша. | {@} — правши.

            Դա անողը հենց նոր էր դրսից եկել՝ թաց կոշիկներով։ | {@ը} ամբողջ օրը տնից դուրս չի եկել։ | {@ը} ամբողջ օրը տնից դուրս չեն եկել։
            Whoever did it had just come in from the rain, in wet shoes. | {@} hadn't been outside all day. | {@} hadn't been outside all day.
            Тот, кто это сделал, только что пришёл с улицы в мокрой обуви. | {@} весь день сидит дома и на улицу не выходит. | {@} весь день сидят дома и на улицу не выходят.

            Դա անողն ակնոց է կրում։ | {@ը} երբեք ակնոց չի կրել։ | {@ը} երբեք ակնոց չեն կրել։
            Whoever did it wears glasses. | {@} has never worn glasses. | {@} have never worn glasses.
            Тот, кто это сделал, носит очки. | {@} не носит очки. | {@} не носят очки.

            Դա անողը ֆրանսերեն երկտող է թողել։ | {@ը} ֆրանսերեն ոչ մի բառ չգիտի։ | {@ը} ֆրանսերեն ոչ մի բառ չգիտեն։
            Whoever did it left a note in French. | {@} doesn't know a word of French. | {@} don't know a word of French.
            Тот, кто это сделал, оставил записку на французском. | {@} не знает по-французски ни слова. | {@} не знают по-французски ни слова.

            Դա անողը կատվին գրկել էր. թևքին մազեր էին մնացել։ | {@ը} կատվից ալերգիա ունի և երբեք չի գրկում նրան։ | {@ը} կատվից ալերգիա ունեն և երբեք չեն գրկում նրան։
            Whoever did it had been holding the cat: there was hair on their sleeve. | {@} is allergic to the cat and never picks it up. | {@} are allergic to the cat and never pick it up.
            Тот, кто это сделал, держал кошку на руках: на рукаве осталась шерсть. | {@} не берёт кошку на руки из-за аллергии. | {@} не берут кошку на руки из-за аллергии.

            Դա անողն իր ճանապարհը հեռախոսով էր լուսավորել։ | {@ը} հեռախոսը մոռացել էր տանը։ | {@ը} հեռախոսները մոռացել էին տանը։
            Whoever did it lit the way with their phone. | {@} had left their phone at home. | {@} had both left their phones at home.
            Тот, кто это сделал, светил себе телефоном. | {@} сегодня без телефона. | {@} сегодня без телефонов.
            """;

        private const string Cases = """
            Ո՞վ կերավ տորթի վերջին կտորը։ | Who ate the last piece of cake? | Кто съел последний кусок торта?
            Ո՞վ կոտրեց ծաղկամանը։ | Who broke the vase? | Кто разбил вазу?
            Ո՞վ թաքցրեց հեռուստացույցի վահանակը։ | Who hid the TV remote? | Кто спрятал пульт от телевизора?
            Ո՞վ բաց թողեց թութակին։ | Who let the parrot out? | Кто выпустил попугая?
            Ո՞վ խմեց տատիկի սուրճը։ | Who drank Grandma's coffee? | Кто выпил бабушкин кофе?
            Ո՞վ դիմանկարին բեղեր նկարեց։ | Who drew a moustache on the portrait? | Кто пририсовал портрету усы?
            Ո՞վ վերցրեց մեքենայի բանալիները։ | Who took the car keys? | Кто взял ключи от машины?
            Ո՞վ բացեց նվերը ժամանակից շուտ։ | Who opened the present early? | Кто раньше времени открыл подарок?
            Ո՞վ կերավ ամբողջ մուրաբան։ | Who finished all the jam? | Кто съел всё варенье?
            Ո՞վ քանդեց փազլը։ | Who broke up the jigsaw puzzle? | Кто разобрал пазл?
            """;
    }
}
