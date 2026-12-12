using System.Collections.Immutable;

namespace Mingle.Engine;

/// <param name="Id">Made from the English name; it stays in players' histories, so renaming a place makes it new to everyone.</param>
public sealed record SpyPlace(string Id, string Hy, string En, string Ru)
{
    public string NameFor(Lang lang) => lang switch { Lang.Hy => Hy, Lang.Ru => Ru, _ => En };
}

/// <summary>The places of «Լրտես»: everybody knows them and can talk about being there. Armenian | English | Russian.</summary>
public static class SpyPlaces
{
    private const string Text = """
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

    public static ImmutableArray<SpyPlace> All { get; } =
        [.. Text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('|', StringSplitOptions.TrimEntries))
            .Select(p => new SpyPlace("spy-" + p[1].ToLowerInvariant().Replace(' ', '-'), p[0], p[1], p[2]))];
}
