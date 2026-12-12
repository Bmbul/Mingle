using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Mingle.DAL.Content;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <summary>
    /// «Լրտես»: a deck of words for each theme; the spy's list comes from the one deck, so it stays on the theme.
    /// One word a line: Armenian | English | Russian. A card's id holds its place: only add words at the end.
    /// </summary>
    [DbContext(typeof(MingleDbContext))]
    [Migration("20261212221500_AddSpyDecks")]
    public sealed class AddSpyDecks : ContentMigration
    {
        public override ContentChange Content() => new()
        {
            Decks =
            [
                Deck("spy-places", en: "Spy: places", hy: "Լրտես՝ վայրեր", ru: "Шпион: места", Words("places", Places)),
                Deck("spy-food", en: "Spy: food", hy: "Լրտես՝ ուտելիք", ru: "Шпион: еда", Words("food", Food)),
                Deck("spy-animals", en: "Spy: animals", hy: "Լրտես՝ կենդանիներ", ru: "Шпион: животные", Words("animals", Animals)),
                Deck("spy-jobs", en: "Spy: jobs", hy: "Լրտես՝ աշխատանք", ru: "Шпион: профессии", Words("jobs", Jobs)),
                Deck("spy-people", en: "Spy: famous people and heroes", hy: "Լրտես՝ հայտնի մարդիկ և հերոսներ", ru: "Шпион: знаменитости и герои", Words("people", People)),
                Deck("spy-home", en: "Spy: things at home", hy: "Լրտես՝ տան իրեր", ru: "Шпион: вещи дома", Words("home", Home)),
            ],
        };

        private static Engine.Card[] Words(string deck, string words) =>
            [.. words.ReplaceLineEndings("\n").Split('\n').Select((line, i) =>
            {
                var w = line.Split(" | ");
                return Card($"spy-{deck}-{i + 1:00}", "spy", 1, [], hy: w[0], en: w[1], ru: w[2]);
            })];

        private const string Places = """
            Երևանի մետրո | Yerevan metro | Ереванское метро
            Կասկադ | The Cascade | Каскад
            Հանրապետության հրապարակ | Republic Square | Площадь Республики
            Վերնիսաժ | Vernissage market | Вернисаж
            Սևանի լողափ | Beach at Sevan | Пляж на Севане
            Ծաղկաձորի ճոպանուղի | Tsaghkadzor ski lift | Канатка в Цахкадзоре
            Գառնիի տաճար | Garni Temple | Храм Гарни
            Օպերա | The Opera | Опера
            Զվարթնոց օդանավակայան | Zvartnots airport | Аэропорт Звартноц
            Երթուղային | Minibus | Маршрутка
            Խորոված բնության գրկում | Barbecue in the countryside | Шашлыки на природе
            Հայկական հարսանիք | Armenian wedding | Армянская свадьба
            Կոնյակի գործարան | Brandy factory | Коньячный завод
            Տատիկի տունը գյուղում | Grandma's village house | Бабушкин дом в деревне
            Արագածի գագաթ | Top of Mount Aragats | Вершина Арагаца
            Սուպերմարկետ | Supermarket | Супермаркет
            Հիվանդանոց | Hospital | Больница
            Ատամնաբույժ | Dentist's | У зубного врача
            Դեղատուն | Pharmacy | Аптека
            Դպրոց | School | Школа
            Մանկապարտեզ | Kindergarten | Детский сад
            Համալսարան | University | Университет
            Գրադարան | Library | Библиотека
            Բանկ | Bank | Банк
            Փոստ | Post office | Почта
            Ոստիկանության բաժին | Police station | Отдел полиции
            Բանտ | Prison | Тюрьма
            Դատարան | Courtroom | Суд
            Հրշեջ կայան | Fire station | Пожарная часть
            Զորամաս | Army base | Воинская часть
            Կինոթատրոն | Cinema | Кинотеатр
            Թանգարան | Museum | Музей
            Կրկես | Circus | Цирк
            Կենդանաբանական այգի | Zoo | Зоопарк
            Լունապարկ | Amusement park | Парк аттракционов
            Ակվապարկ | Water park | Аквапарк
            Մարզասրահ | Gym | Спортзал
            Ֆուտբոլի մարզադաշտ | Football stadium | Футбольный стадион
            Գիշերային ակումբ | Nightclub | Ночной клуб
            Կարաոկե | Karaoke bar | Караоке
            Սրճարան | Café | Кафе
            Ռեստորանի խոհանոց | Restaurant kitchen | Кухня ресторана
            Հացի փուռ | Bakery | Пекарня
            Վարսավիրանոց | Hairdresser's | Парикмахерская
            Սաունա | Sauna | Сауна
            Հյուրանոց | Hotel | Отель
            Ինքնաթիռ | Plane | Самолёт
            Գնացք | Train | Поезд
            Զբոսանավ | Cruise ship | Круизный лайнер
            Սուզանավ | Submarine | Подводная лодка
            Տիեզերակայան | Space station | Космическая станция
            Ավտոսպասարկում | Car repair shop | Автосервис
            Բենզալցակայան | Petrol station | Заправка
            Կազինո | Casino | Казино
            Եկեղեցի | Church | Церковь
            Գերեզմանատուն | Cemetery | Кладбище
            Վրանային ճամբար | Campsite | Палаточный лагерь
            Անապատ | Desert | Пустыня
            Հեռուստաստուդիա | TV studio | Телестудия
            Գրասենյակ | Office | Офис
            Շինհրապարակ | Building site | Стройка
            Հին ամրոց | Old castle | Старинный замок
            Մանկական ծնունդ | Child's birthday party | Детский день рождения
            Համերգ | Concert | Концерт
            """;

        private const string Food = """
            Պիցցա | Pizza | Пицца
            Լահմաջո | Lahmajo | Ламаджо
            Խորոված | Barbecue | Шашлык
            Դոլմա | Dolma | Долма
            Խաշ | Khash | Хаш
            Հարիսա | Harissa porridge | Ариса
            Լավաշ | Lavash | Лаваш
            Խինկալի | Khinkali | Хинкали
            Շաուրմա | Shawarma | Шаурма
            Համբուրգեր | Burger | Бургер
            Կարտոֆիլ ֆրի | French fries | Картошка фри
            Սուշի | Sushi | Суши
            Սպագետտի | Spaghetti | Спагетти
            Ձվածեղ | Fried eggs | Яичница
            Սալաթ | Salad | Салат
            Ապուր | Soup | Суп
            Բրինձ | Rice | Рис
            Պանիր | Cheese | Сыр
            Մածուն | Yoghurt | Йогурт
            Մեղր | Honey | Мёд
            Մուրաբա | Jam | Варенье
            Շոկոլադ | Chocolate | Шоколад
            Պաղպաղակ | Ice cream | Мороженое
            Տորթ | Cake | Торт
            Գաթա | Gata | Гата
            Նրբաբլիթ | Pancakes | Блины
            Չիպս | Crisps | Чипсы
            Պոպկորն | Popcorn | Попкорн
            Ձմերուկ | Watermelon | Арбуз
            Ծիրան | Apricot | Абрикос
            Նուռ | Pomegranate | Гранат
            Խաղող | Grapes | Виноград
            Բանան | Banana | Банан
            Կիտրոն | Lemon | Лимон
            Վարունգ | Cucumber | Огурец
            Սխտոր | Garlic | Чеснок
            Սուրճ | Coffee | Кофе
            Թեյ | Tea | Чай
            Թան | Tan (yoghurt drink) | Тан
            Գինի | Wine | Вино
            """;

        private const string Animals = """
            Շուն | Dog | Собака
            Կատու | Cat | Кошка
            Մուկ | Mouse | Мышь
            Նապաստակ | Hare | Заяц
            Ոզնի | Hedgehog | Ёж
            Սկյուռ | Squirrel | Белка
            Աղվես | Fox | Лиса
            Գայլ | Wolf | Волк
            Արջ | Bear | Медведь
            Առյուծ | Lion | Лев
            Վագր | Tiger | Тигр
            Փիղ | Elephant | Слон
            Ընձուղտ | Giraffe | Жираф
            Զեբր | Zebra | Зебра
            Կապիկ | Monkey | Обезьяна
            Կենգուրու | Kangaroo | Кенгуру
            Պանդա | Panda | Панда
            Ուղտ | Camel | Верблюд
            Ձի | Horse | Лошадь
            Էշ | Donkey | Осёл
            Կով | Cow | Корова
            Ոչխար | Sheep | Овца
            Այծ | Goat | Коза
            Խոզ | Pig | Свинья
            Հավ | Hen | Курица
            Սիրամարգ | Peacock | Павлин
            Թութակ | Parrot | Попугай
            Արծիվ | Eagle | Орёл
            Բու | Owl | Сова
            Արագիլ | Stork | Аист
            Պինգվին | Penguin | Пингвин
            Կրիա | Tortoise | Черепаха
            Օձ | Snake | Змея
            Կոկորդիլոս | Crocodile | Крокодил
            Գորտ | Frog | Лягушка
            Դելֆին | Dolphin | Дельфин
            Շնաձուկ | Shark | Акула
            Ութոտնուկ | Octopus | Осьминог
            Մեղու | Bee | Пчела
            Մոծակ | Mosquito | Комар
            """;

        private const string Jobs = """
            Բժիշկ | Doctor | Врач
            Ատամնաբույժ | Dentist | Стоматолог
            Անասնաբույժ | Vet | Ветеринар
            Ուսուցիչ | Teacher | Учитель
            Ոստիկան | Police officer | Полицейский
            Հրշեջ | Firefighter | Пожарный
            Զինվոր | Soldier | Солдат
            Դատավոր | Judge | Судья
            Փաստաբան | Lawyer | Адвокат
            Լրագրող | Journalist | Журналист
            Հաղորդավար | TV host | Телеведущий
            Դերասան | Actor | Актёр
            Երգիչ | Singer | Певец
            Նկարիչ | Painter | Художник
            Գրող | Writer | Писатель
            Լուսանկարիչ | Photographer | Фотограф
            Մոդել | Model | Модель
            Բլոգեր | Blogger | Блогер
            Ծրագրավորող | Programmer | Программист
            Հաշվապահ | Accountant | Бухгалтер
            Ճարտարապետ | Architect | Архитектор
            Շինարար | Builder | Строитель
            Էլեկտրիկ | Electrician | Электрик
            Խոհարար | Chef | Повар
            Մատուցող | Waiter | Официант
            Վաճառող | Shop assistant | Продавец
            Առաքիչ | Courier | Курьер
            Տաքսու վարորդ | Taxi driver | Таксист
            Օդաչու | Pilot | Пилот
            Ուղեկցորդուհի | Flight attendant | Стюардесса
            Տիեզերագնաց | Astronaut | Космонавт
            Վարսահարդար | Hairdresser | Парикмахер
            Դերձակ | Tailor | Портной
            Ֆերմեր | Farmer | Фермер
            Մարզիչ | Coach | Тренер
            Ֆուտբոլիստ | Footballer | Футболист
            Զբոսավար | Tour guide | Экскурсовод
            Թարգմանիչ | Translator | Переводчик
            Հոգեբան | Psychologist | Психолог
            Թիկնապահ | Bodyguard | Телохранитель
            """;

        private const string People = """
            Շառլ Ազնավուր | Charles Aznavour | Шарль Азнавур
            Հենրիխ Մխիթարյան | Henrikh Mkhitaryan | Генрих Мхитарян
            Արամ Խաչատրյան | Aram Khachaturian | Арам Хачатурян
            Տիգրան Մեծ | Tigran the Great | Тигран Великий
            Քիմ Քարդաշյան | Kim Kardashian | Ким Кардашьян
            Լիոնել Մեսսի | Lionel Messi | Лионель Месси
            Կրիշտիանու Ռոնալդու | Cristiano Ronaldo | Криштиану Роналду
            Մայքլ Ջեքսոն | Michael Jackson | Майкл Джексон
            Էլվիս Փրեսլի | Elvis Presley | Элвис Пресли
            Թեյլոր Սվիֆթ | Taylor Swift | Тейлор Свифт
            Ռիաննա | Rihanna | Рианна
            Չարլի Չապլին | Charlie Chaplin | Чарли Чаплин
            Մերիլին Մոնրո | Marilyn Monroe | Мэрилин Монро
            Լեոնարդո Դի Կապրիո | Leonardo DiCaprio | Леонардо Ди Каприо
            Ջեկի Չան | Jackie Chan | Джеки Чан
            Իլոն Մասկ | Elon Musk | Илон Маск
            Սթիվ Ջոբս | Steve Jobs | Стив Джобс
            Ալբերտ Էյնշտեյն | Albert Einstein | Альберт Эйнштейн
            Լեոնարդո դա Վինչի | Leonardo da Vinci | Леонардо да Винчи
            Պաբլո Պիկասո | Pablo Picasso | Пабло Пикассо
            Մոցարտ | Mozart | Моцарт
            Շեքսպիր | Shakespeare | Шекспир
            Նապոլեոն | Napoleon | Наполеон
            Կլեոպատրա | Cleopatra | Клеопатра
            Քրիստափոր Կոլումբոս | Christopher Columbus | Христофор Колумб
            Յուրի Գագարին | Yuri Gagarin | Юрий Гагарин
            Մոնա Լիզա | Mona Lisa | Мона Лиза
            Հարրի Փոթեր | Harry Potter | Гарри Поттер
            Շերլոք Հոլմս | Sherlock Holmes | Шерлок Холмс
            Ջեյմս Բոնդ | James Bond | Джеймс Бонд
            Բեթմեն | Batman | Бэтмен
            Սարդ-մարդ | Spider-Man | Человек-паук
            Դրակուլա | Dracula | Дракула
            Տարզան | Tarzan | Тарзан
            Ռոբին Հուդ | Robin Hood | Робин Гуд
            Մոխրոտիկ | Cinderella | Золушка
            Կարլսոն | Karlsson-on-the-Roof | Карлсон
            Շրեկ | Shrek | Шрек
            Միկի Մաուս | Mickey Mouse | Микки Маус
            Ձմեռ պապ | Santa Claus | Дед Мороз
            """;

        private const string Home = """
            Սառնարան | Fridge | Холодильник
            Լվացքի մեքենա | Washing machine | Стиральная машина
            Փոշեկուլ | Vacuum cleaner | Пылесос
            Արդուկ | Iron | Утюг
            Թեյնիկ | Kettle | Чайник
            Թավա | Frying pan | Сковорода
            Դանակ | Knife | Нож
            Գդալ | Spoon | Ложка
            Բաժակ | Cup | Чашка
            Հեռուստացույց | Television | Телевизор
            Հեռախոս | Phone | Телефон
            Նոութբուք | Laptop | Ноутбук
            Հեռակառավարման վահանակ | Remote control | Пульт
            Լիցքավորիչ | Charger | Зарядка
            Ականջակալ | Headphones | Наушники
            Բազմոց | Sofa | Диван
            Մահճակալ | Bed | Кровать
            Բարձ | Pillow | Подушка
            Վերմակ | Blanket | Одеяло
            Աթոռ | Chair | Стул
            Սեղան | Table | Стол
            Պահարան | Wardrobe | Шкаф
            Հայելի | Mirror | Зеркало
            Գորգ | Carpet | Ковёр
            Վարագույր | Curtain | Штора
            Լամպ | Lamp | Лампа
            Մոմ | Candle | Свеча
            Ժամացույց | Clock | Часы
            Զարթուցիչ | Alarm clock | Будильник
            Գիրք | Book | Книга
            Բանալի | Key | Ключ
            Հովանոց | Umbrella | Зонт
            Ճամպրուկ | Suitcase | Чемодан
            Հողաթափեր | Slippers | Тапочки
            Ատամի խոզանակ | Toothbrush | Зубная щётка
            Օճառ | Soap | Мыло
            Սրբիչ | Towel | Полотенце
            Լոգարան | Bath | Ванна
            Զուգարանի թուղթ | Toilet paper | Туалетная бумага
            Աղբաման | Rubbish bin | Мусорное ведро
            """;
    }
}
