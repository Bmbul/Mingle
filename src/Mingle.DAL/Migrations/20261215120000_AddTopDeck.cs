using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Mingle.DAL.Content;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <summary>
    /// «Ասա մի բան…»: things to name, each with its six popular answers, the most popular first (our estimate, not a
    /// survey). A line a language: Armenian, English, Russian. Ids follow the order: only add cards at the end.
    /// </summary>
    [DbContext(typeof(MingleDbContext))]
    [Migration("20261215120000_AddTopDeck")]
    public sealed class AddTopDeck : ContentMigration
    {
        public override ContentChange Content() => new()
        {
            Decks =
            [
                Deck("top", en: "Name something: everyday life", hy: "Ասա մի բան՝ ամեն օրվանից", ru: "Назови: каждый день",
                    [.. Questions.ReplaceLineEndings("\n").Split("\n\n").Select((block, i) =>
                    {
                        var lines = block.Split('\n').Select(l => l.Split('|', StringSplitOptions.TrimEntries)).ToArray();
                        return Card($"top-{i + 1:00}", "top", 1, [], hy: lines[0][0], en: lines[1][0], ru: lines[2][0],
                            hyOptions: lines[0][1..], enOptions: lines[1][1..], ruOptions: lines[2][1..]);
                    })]),
            ],
        };

        private const string Questions = """
            Ասա մի բան, որ մարդիկ միշտ կորցնում են | Բանալիներ | Հեռախոս | Գուլպա | Փող | Անձրևանոց | Համբերություն
            Name something people always lose | Keys | Phone | A sock | Money | Umbrella | Patience
            Назови то, что люди вечно теряют | Ключи | Телефон | Носок | Деньги | Зонт | Терпение

            Ասա մի բան, որ անում են արթնանալուն պես | Հեռախոսը նայել | Լվացվել | Սուրճ խմել | Նորից քնել | Ձգվել | Պատուհանը բացել
            Name something people do right after waking up | Check the phone | Wash their face | Drink coffee | Go back to sleep | Stretch | Open the window
            Назови то, что делают сразу после пробуждения | Смотрят в телефон | Умываются | Пьют кофе | Снова засыпают | Потягиваются | Открывают окно

            Ասա մի բան, որ միշտ կա հայի սառնարանում | Պանիր | Ձու | Մածուն | Կարագ | Կանաչի | Թթու
            Name something you always find in an Armenian fridge | Cheese | Eggs | Matsun (yogurt) | Butter | Fresh herbs | Pickles
            Назови то, что всегда есть в армянском холодильнике | Сыр | Яйца | Мацун | Масло | Зелень | Соленья

            Ասա մի բան, որ դնում են Նոր տարվա սեղանին | Բուդ | Տոլմա | Սալաթ | Չրեր | Թխվածք | Միրգ
            Name something you see on an Armenian New Year table | Roast ham | Dolma | Salad | Dried fruit | Cakes and pastry | Fruit
            Назови то, что ставят на новогодний стол | Окорок | Толма | Салат | Сухофрукты | Выпечка | Фрукты

            Ասա մի բան, որ տանում են լողափ | Սրբիչ | Լողազգեստ | Արևապաշտպան քսուք | Արևային ակնոց | Ջուր | Գլխարկ
            Name something people take to the beach | Towel | Swimsuit | Sunscreen | Sunglasses | Water | Hat
            Назови то, что берут на пляж | Полотенце | Купальник | Солнцезащитный крем | Очки от солнца | Вода | Шляпа

            Ասա մի արդարացում, որ ասում են ուշացողները | Խցանում էր | Քնով էի անցել | Տրանսպորտը ուշացավ | Հեռախոսս անջատվել էր | Բանալիները չէի գտնում | Տաքսի չկար
            Name an excuse people give for being late | There was traffic | I overslept | The bus was late | My phone died | I couldn't find my keys | There were no taxis
            Назови отговорку опоздавшего | Были пробки | Не сработал будильник | Транспорт задержался | Телефон разрядился | Потерялись ключи | Не было такси

            Ասա մի բան, որ գնում են, բայց հետո չեն օգտագործում | Մարզասարք | Հագուստ | Խոհանոցային տեխնիկա | Գիրք | Կոսմետիկա | Մարզասրահի աբոնեմենտ
            Name something people buy and then never use | Exercise machine | Clothes | Kitchen gadget | Book | Makeup | Gym membership
            Назови то, что покупают, а потом не используют | Тренажёр | Одежда | Кухонная техника | Книга | Косметика | Абонемент в спортзал

            Ասա մի բան, որից երեխաները վախենում են | Մութ | Բժիշկ | Հրեշ | Շուն | Որոտ | Մենակ մնալ
            Name something children are afraid of | The dark | Doctors | Monsters | Dogs | Thunder | Being alone
            Назови то, чего боятся дети | Темнота | Врач | Монстры | Собаки | Гром | Остаться одному

            Ասա մի բան, որ մարդիկ թաքցնում են ծնողներից | Ծխելը | Վատ գնահատականը | Ում են սիրում | Ինչի վրա են փող ծախսել | Խմելը | Դաջվածքը
            Name something people hide from their parents | Smoking | Bad grades | Who they're dating | What they spent money on | Drinking | A tattoo
            Назови то, что скрывают от родителей | Курение | Плохие оценки | С кем встречаются | На что потратили деньги | Алкоголь | Татуировка

            Ասա մի կենդանի, որ պահում են տանը | Շուն | Կատու | Ձուկ | Թութակ | Համստեր | Կրիա
            Name an animal people keep at home | Dog | Cat | Fish | Parrot | Hamster | Turtle
            Назови животное, которое держат дома | Собака | Кошка | Рыбка | Попугай | Хомяк | Черепаха

            Ասա մի միրգ, որ ուտում են ամռանը | Ձմերուկ | Ծիրան | Դեղձ | Սեխ | Կեռաս | Խաղող
            Name a fruit people eat in summer | Watermelon | Apricot | Peach | Melon | Cherry | Grapes
            Назови фрукт, который едят летом | Арбуз | Абрикос | Персик | Дыня | Черешня | Виноград

            Ասա մի նվեր, որ տանում են հարսանիքի | Փող | Ոսկի | Սպասք | Տեխնիկա | Անկողնային հավաքածու | Ծաղիկներ
            Name a wedding gift | Money | Gold | Dishes | Home appliance | Bed linen | Flowers
            Назови подарок на свадьбу | Деньги | Золото | Посуда | Техника | Постельное бельё | Цветы

            Ասա մի բան, որ անում են երկար ճանապարհին | Երաժշտություն լսել | Քնել | Ուտել | Զրուցել | Հեռախոսը նայել | Պատուհանից նայել
            Name something people do on a long drive | Listen to music | Sleep | Eat | Chat | Look at the phone | Look out the window
            Назови то, что делают в долгой дороге | Слушают музыку | Спят | Едят | Разговаривают | Сидят в телефоне | Смотрят в окно

            Ասա մի բան, որ չի կարելի անել առաջին ժամադրությանը | Ուշանալ | Խոսել նախկինից | Հեռախոսը նայել | Շատ խմել | Միայն քեզնից խոսել | Փողից խոսել
            Name something you shouldn't do on a first date | Be late | Talk about your ex | Look at your phone | Drink too much | Talk only about yourself | Talk about money
            Назови то, чего нельзя делать на первом свидании | Опаздывать | Говорить о бывших | Сидеть в телефоне | Много пить | Говорить только о себе | Говорить о деньгах

            Ասա մի բան, որի պատճառով զույգերը վիճում են | Փող | Խանդ | Տան գործեր | Հեռախոս | Ծնողներ | Ուշացումներ
            Name something couples argue about | Money | Jealousy | Housework | The phone | Parents | Being late
            Назови то, из-за чего ссорятся пары | Деньги | Ревность | Домашние дела | Телефон | Родители | Опоздания

            Ասա մի ուտելիք, որ ուտում են ձեռքով | Պիցցա | Բուրգեր | Խորոված | Լահմաջո | Ֆրի | Չիպս
            Name a food you eat with your hands | Pizza | Burger | Barbecue | Lahmajo | French fries | Chips
            Назови еду, которую едят руками | Пицца | Бургер | Шашлык | Ламаджо | Картошка фри | Чипсы

            Ասա մի բան, որ դնում են պիցցայի վրա | Պանիր | Երշիկ | Սունկ | Լոլիկ | Ձիթապտուղ | Արքայախնձոր
            Name something people put on pizza | Cheese | Sausage | Mushrooms | Tomato | Olives | Pineapple
            Назови то, что кладут на пиццу | Сыр | Колбаса | Грибы | Помидор | Оливки | Ананас

            Ասա մի բան, որ կա բոլոր տատիկների տանը | Մուրաբա | Գորգ | Հին լուսանկարներ | Կատու | Կարի մեքենա | Հյուրերի սպասք
            Name something every grandma has at home | Jam | A rug | Old photos | A cat | A sewing machine | Dishes just for guests
            Назови то, что есть дома у каждой бабушки | Варенье | Ковёр | Старые фотографии | Кошка | Швейная машинка | Посуда для гостей

            Ասա մի մասնագիտություն, որի մասին երազում են երեխաները | Բժիշկ | Տիեզերագնաց | Երգիչ | Ֆուտբոլիստ | Օդաչու | Ոստիկան
            Name a job children dream about | Doctor | Astronaut | Singer | Footballer | Pilot | Police officer
            Назови профессию, о которой мечтают дети | Врач | Космонавт | Певец | Футболист | Лётчик | Полицейский

            Ասա մի բան, որ անում են ձանձրույթից | Հեռախոսը նայել | Ֆիլմ նայել | Ուտել | Քնել | Ընկերներին զանգել | Զբոսնել
            Name something people do when they're bored | Scroll the phone | Watch a film | Eat | Sleep | Call a friend | Go for a walk
            Назови то, что делают от скуки | Листают телефон | Смотрят фильм | Едят | Спят | Звонят друзьям | Гуляют

            Ասա մի բան, որ մոռանում են տանից դուրս գալիս | Հեռախոսը | Բանալիները | Դրամապանակը | Լույսն անջատել | Անձրևանոցը | Ականջակալները
            Name something people forget when leaving home | Phone | Keys | Wallet | To turn off the light | Umbrella | Headphones
            Назови то, что забывают, выходя из дома | Телефон | Ключи | Кошелёк | Выключить свет | Зонт | Наушники

            Ասա մի բան, որ միշտ կա կնոջ պայուսակում | Շրթներկ | Հեռախոս | Դրամապանակ | Անձեռոցիկ | Հայելի | Օծանելիք
            Name something you always find in a woman's handbag | Lipstick | Phone | Wallet | Tissues | Mirror | Perfume
            Назови то, что всегда есть в женской сумке | Помада | Телефон | Кошелёк | Салфетки | Зеркало | Духи

            Ասա մի բան, որ անում են վերելակում | Հայելու մեջ նայել | Հեռախոսը նայել | Լռել | Բարևել | Լուսանկարվել | Երգել
            Name something people do in a lift | Look in the mirror | Look at the phone | Stay silent | Say hello | Take a selfie | Sing
            Назови то, что делают в лифте | Смотрятся в зеркало | Смотрят в телефон | Молчат | Здороваются | Делают селфи | Поют

            Ասա մի պատճառ, որով աշխատանքի չեն գնում | Հիվանդ են | Արձակուրդ է | Քնով են անցել | Ծնունդ է | Երեխան է հիվանդ | Ալարում են
            Name a reason people don't go to work | They're ill | Holiday | They overslept | It's a birthday | Their child is ill | They're too lazy
            Назови причину не пойти на работу | Болезнь | Отпуск | Проспали | День рождения | Заболел ребёнок | Лень

            Ասա մի բան, որ ուտում են ֆիլմ նայելիս | Պոպկորն | Չիպս | Արևածաղիկ | Պիցցա | Պաղպաղակ | Շոկոլադ
            Name something people eat while watching a film | Popcorn | Chips | Sunflower seeds | Pizza | Ice cream | Chocolate
            Назови то, что едят под фильм | Попкорн | Чипсы | Семечки | Пицца | Мороженое | Шоколад

            Ասա մի ձայն, որից արթնանում են | Զարթուցիչ | Հեռախոսազանգ | Երեխայի լաց | Շան հաչոց | Հարևանի վերանորոգում | Որոտ
            Name a sound that wakes people up | Alarm clock | Phone call | A crying baby | A barking dog | The neighbour's drilling | Thunder
            Назови звук, от которого просыпаются | Будильник | Телефонный звонок | Детский плач | Лай собаки | Ремонт у соседей | Гром

            Ասա մի բան, որ նյարդայնացնում է հարևաններին | Բարձր երաժշտություն | Վերանորոգում | Գոռգոռոց | Շան հաչոց | Աղբ | Երեխաների վազվզոց
            Name something that annoys the neighbours | Loud music | Drilling and repairs | Shouting | A barking dog | Rubbish | Children running around
            Назови то, что раздражает соседей | Громкая музыка | Ремонт | Крики | Лай собаки | Мусор | Беготня детей

            Ասա մի բան, որ անում են ինքնաթիռում | Քնել | Պատուհանից նայել | Ֆիլմ նայել | Ուտել | Գիրք կարդալ | Վախենալ
            Name something people do on a plane | Sleep | Look out the window | Watch a film | Eat | Read a book | Feel scared
            Назови то, что делают в самолёте | Спят | Смотрят в окно | Смотрят фильм | Едят | Читают | Боятся

            Ասա մի տեղ, որտեղ միշտ հերթ կա | Բանկ | Խանութ | Պոլիկլինիկա | Օդանավակայան | Զուգարան | Փոստ
            Name a place where there's always a queue | Bank | Shop | Clinic | Airport | Toilet | Post office
            Назови место, где всегда очередь | Банк | Магазин | Поликлиника | Аэропорт | Туалет | Почта

            Ասա մի բան, որ անում են Նոր տարվա գիշերը | Հրավառություն նայել | Ուտել | Շամպայն խմել | Երազանք պահել | Պարել | Հյուր գնալ
            Name something people do on New Year's Eve | Watch fireworks | Eat | Drink champagne | Make a wish | Dance | Visit people
            Назови то, что делают в новогоднюю ночь | Смотрят салют | Едят | Пьют шампанское | Загадывают желание | Танцуют | Ходят в гости

            Ասա մի բան, որ մարդիկ դժվարությամբ են խոստովանում | Որ սխալ են | Որ խանդում են | Որ լացել են | Որ վախենում են | Որ մոլորվել են | Որ փող չունեն
            Name something people find hard to admit | That they're wrong | That they're jealous | That they cried | That they're scared | That they're lost | That they have no money
            Назови то, в чём трудно признаться | Что неправы | Что ревнуют | Что плакали | Что боятся | Что заблудились | Что нет денег

            Ասա մի գերուժ, որ բոլորը կուզեին ունենալ | Թռչել | Անտեսանելի դառնալ | Մտքեր կարդալ | Վայրկյանում տեղափոխվել | Ժամանակը կանգնեցնել | Ապագան տեսնել
            Name a superpower everyone would like | Flying | Being invisible | Reading minds | Teleporting | Stopping time | Seeing the future
            Назови суперсилу, которую хотел бы каждый | Летать | Быть невидимкой | Читать мысли | Телепортация | Останавливать время | Видеть будущее

            Ասա մի բան, որ մարդիկ կանեին, եթե միլիոն շահեին | Տուն կգնեին | Մեքենա կգնեին | Կճամփորդեին | Ծնողներին կօգնեին | Աշխատանքից դուրս կգային | Պարտքերը կփակեին
            Name something people would do after winning a million | Buy a house | Buy a car | Travel | Help their parents | Quit their job | Pay off debts
            Назови то, что сделали бы, выиграв миллион | Купили бы дом | Купили бы машину | Путешествовали бы | Помогли бы родителям | Уволились бы | Закрыли бы долги

            Ասա մի բան, որ տանում են բնություն | Խորովածի միս | Մանղալ | Ջուր | Ծածկոց | Գնդակ | Բարձրախոս
            Name something people take on a picnic | Meat for the barbecue | A grill | Water | A blanket | A ball | A speaker
            Назови то, что берут на природу | Мясо на шашлык | Мангал | Вода | Плед | Мяч | Колонка

            Ասա մի սպորտաձև, որ նայում են հեռուստացույցով | Ֆուտբոլ | Բռնցքամարտ | Բասկետբոլ | Թենիս | Ըմբշամարտ | Ծանրամարտ
            Name a sport people watch on TV | Football | Boxing | Basketball | Tennis | Wrestling | Weightlifting
            Назови спорт, который смотрят по телевизору | Футбол | Бокс | Баскетбол | Теннис | Борьба | Тяжёлая атлетика

            Ասա մի բան, որ կարմիր է | Լոլիկ | Վարդ | Խնձոր | Արյուն | Սիրտ | Ելակ
            Name something red | Tomato | Rose | Apple | Blood | Heart | Strawberry
            Назови что-нибудь красное | Помидор | Роза | Яблоко | Кровь | Сердце | Клубника

            Ասա մի բան, որ կլոր է | Գնդակ | Երկրագունդ | Անիվ | Արև | Պիցցա | Մետաղադրամ
            Name something round | Ball | The Earth | Wheel | The sun | Pizza | Coin
            Назови что-нибудь круглое | Мяч | Земля | Колесо | Солнце | Пицца | Монета

            Ասա մի բան, որի հոտը միանգամից ճանաչում են | Սուրճ | Բենզին | Տաք հաց | Սխտոր | Օծանելիք | Ձուկ
            Name something you recognise by its smell at once | Coffee | Petrol | Fresh bread | Garlic | Perfume | Fish
            Назови то, что сразу узнают по запаху | Кофе | Бензин | Свежий хлеб | Чеснок | Духи | Рыба

            Ասա մի բան, որ ուտում են սուրճի հետ | Շոկոլադ | Թխվածքաբլիթ | Տորթ | Գաթա | Կրուասան | Չիր
            Name something people eat with coffee | Chocolate | Cookies | Cake | Gata | Croissant | Dried fruit
            Назови то, что едят с кофе | Шоколад | Печенье | Торт | Гата | Круассан | Сухофрукты

            Ասա մի բան, որ միայն ձևացնում են, թե դուրները գալիս է | Նվերը | Ուրիշի եփածը | Ուրիշի նոր սանրվածքը | Շեֆի կատակը | Աշխատանքը | Ընկերոջ երգելը
            Name something people only pretend to like | A gift | Someone's cooking | A friend's new haircut | The boss's jokes | Their job | A friend's singing
            Назови то, что нравится только для вида | Подарок | Чужая готовка | Чужая новая стрижка | Шутки начальника | Работа | Пение друга

            Ասա մի բան, որ անում են սիրահարվածները | Անընդհատ գրել իրար | Ժպտալ | Ծաղիկ նվիրել | Գիշերը չքնել | Տխուր երգեր լսել | Նկարները նայել
            Name something people in love do | Text all the time | Smile | Give flowers | Stay up all night | Listen to sad songs | Look at photos
            Назови то, что делают влюблённые | Всё время переписываются | Улыбаются | Дарят цветы | Не спят ночами | Слушают грустные песни | Смотрят фото

            Ասա մի բան, որ տեսնում ես ամեն հարսանիքի | Հարսի զգեստ | Տորթ | Պարող քեռի | Ծաղիկներ | Երաժիշտներ | Հուզված մայր
            Name something you see at every wedding | The bride's dress | A cake | A dancing uncle | Flowers | Musicians | A crying mum
            Назови то, что видишь на каждой свадьбе | Платье невесты | Торт | Танцующий дядя | Цветы | Музыканты | Плачущая мама

            Ասա մի բան, որ անընդհատ թանկանում է | Բենզին | Բնակարան | Ուտելիք | Սուրճ | Դեղ | Ինքնաթիռի տոմս
            Name something that keeps getting more expensive | Petrol | A flat | Food | Coffee | Medicine | Plane tickets
            Назови то, что постоянно дорожает | Бензин | Квартира | Еда | Кофе | Лекарства | Билеты на самолёт

            Ասա մի բան, որ ուտելիս անպայման կեղտոտվում ես | Բուրգեր | Սպագետի | Պաղպաղակ | Նուռ | Ձմերուկ | Շաուրմա
            Name a food you can't eat without making a mess | Burger | Spaghetti | Ice cream | Pomegranate | Watermelon | Shawarma
            Назови еду, которой обязательно испачкаешься | Бургер | Спагетти | Мороженое | Гранат | Арбуз | Шаурма

            Ասա մի կենդանի, որից վախենում են | Օձ | Սարդ | Մուկ | Գայլ | Շնաձուկ | Արջ
            Name an animal people are afraid of | Snake | Spider | Mouse | Wolf | Shark | Bear
            Назови животное, которого боятся | Змея | Паук | Мышь | Волк | Акула | Медведь

            Ասա մի բան, որ միշտ թողնում են վաղվան | Դիետա | Սպորտ | Տան մաքրություն | Բժշկի գնալը | Դասերը | Կարևոր զանգը
            Name something people always put off until tomorrow | Diet | Exercise | Cleaning | Going to the doctor | Homework | An important call
            Назови то, что вечно откладывают на завтра | Диета | Спорт | Уборка | Поход к врачу | Уроки | Важный звонок

            Ասա մի բան, որ անում են լոգարանում | Լողանալ | Երգել | Ատամները լվանալ | Մտածել | Հեռախոսը նայել | Սափրվել
            Name something people do in the bathroom | Shower | Sing | Brush their teeth | Think | Look at the phone | Shave
            Назови то, что делают в ванной | Моются | Поют | Чистят зубы | Размышляют | Сидят в телефоне | Бреются

            Ասա մի բան, որ ոչ մեկին չես տա | Ատամի խոզանակ | Հեռախոս | Ներքնազգեստ | Բանկային քարտ | Մեքենա | Գաղտնաբառ
            Name something you would never lend to anyone | Toothbrush | Phone | Underwear | Bank card | Car | Password
            Назови то, что никому не дашь | Зубная щётка | Телефон | Нижнее бельё | Банковская карта | Машина | Пароль

            Ասա մի հարց, որ միշտ տալիս են բարեկամները | Ե՞րբ ես ամուսնանալու | Որտե՞ղ ես աշխատում | Ինչքա՞ն ես ստանում | Ե՞րբ եք երեխա ունենալու | Սոված չե՞ս | Ինչո՞ւ չես զանգում
            Name a question relatives always ask | When are you getting married? | Where do you work? | How much do you earn? | When will you have kids? | Are you hungry? | Why don't you call?
            Назови вопрос, который вечно задают родственники | Когда свадьба? | Где работаешь? | Сколько получаешь? | Когда дети? | Кушать хочешь? | Почему не звонишь?

            Ասա մի երկիր, ուր շատերն են ուզում գնալ | Իտալիա | Ֆրանսիա | ԱՄՆ | Ճապոնիա | Իսպանիա | Մալդիվներ
            Name a country many people want to visit | Italy | France | The USA | Japan | Spain | The Maldives
            Назови страну, куда многие хотят поехать | Италия | Франция | США | Япония | Испания | Мальдивы

            Ասա մի ուտելիք, որ սառն էլ է համեղ | Պիցցա | Տոլմա | Հավ | Խորոված | Բլինչիկ | Կոտլետ
            Name a hot food that's good cold too | Pizza | Dolma | Chicken | Barbecue | Stuffed pancakes | Meat patties
            Назови еду, которая вкусна и холодной | Пицца | Толма | Курица | Шашлык | Блинчики | Котлеты

            Ասա մի բան, որ երեխաները չեն սիրում ուտել | Սոխ | Բրոկոլի | Ապուր | Շիլա | Ձուկ | Գազար
            Name a food children don't like | Onion | Broccoli | Soup | Porridge | Fish | Carrots
            Назови то, что дети не любят есть | Лук | Брокколи | Суп | Каша | Рыба | Морковь

            Ասա մի բան, որ անում են հյուր գալուց առաջ | Տունը հավաքել | Ուտելիք պատրաստել | Սեղան գցել | Հագուստը փոխել | Խանութ գնալ | Զանգել՝ տեսնել որտեղ են
            Name something people do before guests arrive | Tidy the house | Cook | Set the table | Change clothes | Go to the shop | Call to ask where they are
            Назови то, что делают перед приходом гостей | Убираются | Готовят | Накрывают на стол | Переодеваются | Идут в магазин | Звонят узнать, где они

            Ասա մի բան, որի մասին հաճախ ստում են | Տարիք | Աշխատավարձ | Քաշ | Որտեղ են հիմա | Նախկիններ | Հասակ
            Name something people often lie about | Age | Salary | Weight | Where they are right now | Their exes | Height
            Назови то, о чём часто врут | Возраст | Зарплата | Вес | Где они сейчас | Бывшие | Рост

            Ասա մի բան, որ նյարդայնացնում է վարորդներին | Խցանում | Կարմիր լույս | Դանդաղ վարորդներ | Փոսեր | Կայանատեղի փնտրելը | Ազդանշան տվողներ
            Name something that annoys drivers | Traffic jams | Red lights | Slow drivers | Potholes | Looking for parking | People honking
            Назови то, что раздражает водителей | Пробки | Красный свет | Медленные водители | Ямы | Поиск парковки | Те, кто сигналит

            Ասա մի բան, որ պահում են գրպանում | Հեռախոս | Բանալի | Փող | Անձեռոցիկ | Ականջակալներ | Ծամոն
            Name something people keep in their pocket | Phone | Keys | Money | Tissue | Earphones | Chewing gum
            Назови то, что носят в кармане | Телефон | Ключи | Деньги | Салфетка | Наушники | Жвачка

            Ասա մի բան, առանց որի մի օր էլ չեն դիմանա | Հեռախոս | Սուրճ | Ինտերնետ | Ջուր | Երաժշտություն | Քաղցր
            Name something people can't last a day without | Phone | Coffee | Internet | Water | Music | Sweets
            Назови то, без чего не проживут и дня | Телефон | Кофе | Интернет | Вода | Музыка | Сладкое

            Ասա մի բան, որ անում են, երբ ձյուն է գալիս | Ձնագնդի խաղալ | Ձնեմարդ սարքել | Սահնակ քշել | Լուսանկարել | Տաք թեյ խմել | Տանը մնալ
            Name something people do when it snows | Have a snowball fight | Build a snowman | Go sledging | Take photos | Drink hot tea | Stay at home
            Назови то, что делают, когда идёт снег | Играют в снежки | Лепят снеговика | Катаются на санках | Фотографируют | Пьют горячий чай | Сидят дома

            Ասա մի բան, որ ամաչում են անել ուրիշների մոտ | Պարել | Երգել | Լաց լինել | Ուտել | Ելույթ ունենալ | Լուսանկարվել
            Name something people are shy to do in front of others | Dance | Sing | Cry | Eat | Give a speech | Have their photo taken
            Назови то, что стесняются делать при других | Танцевать | Петь | Плакать | Есть | Выступать | Фотографироваться

            Ասա մի բան, որ միշտ չի հերիքում | Փող | Ժամանակ | Քուն | Համբերություն | Սեր | Տեղ պահարանում
            Name something there's never enough of | Money | Time | Sleep | Patience | Love | Space in the wardrobe
            Назови то, чего всегда не хватает | Деньги | Время | Сон | Терпение | Любовь | Место в шкафу
            """;
    }
}
