using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Mingle.DAL.Content;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <summary>
    /// Four more quiz decks for «Գրավիր քարտեզը» and «Սաբոտաժ»: world geography, history, nature and animals, food and
    /// drinks. A line a language: Armenian, English, Russian; the question, then the right answer and three wrong ones
    /// (the game shuffles them). Ids follow the order: only add cards at the end.
    /// </summary>
    [DbContext(typeof(MingleDbContext))]
    [Migration("20261216100000_AddQuizThemeDecks")]
    public sealed class AddQuizThemeDecks : ContentMigration
    {
        public override ContentChange Content() => new()
        {
            Decks =
            [
                Deck("quiz-geo", en: "Quiz: world geography", hy: "Վիկտորինա՝ աշխարհի շուրջ", ru: "Викторина: география", Cards("quiz-geo", Geography)),
                Deck("quiz-history", en: "Quiz: history", hy: "Վիկտորինա՝ պատմություն", ru: "Викторина: история", Cards("quiz-history", History)),
                Deck("quiz-nature", en: "Quiz: nature and animals", hy: "Վիկտորինա՝ բնություն և կենդանիներ", ru: "Викторина: природа и животные", Cards("quiz-nature", Nature)),
                Deck("quiz-food", en: "Quiz: food and drinks", hy: "Վիկտորինա՝ ուտելիք և խմիչք", ru: "Викторина: еда и напитки", Cards("quiz-food", Food)),
            ],
        };

        private static Engine.Card[] Cards(string prefix, string questions) =>
            [.. questions.ReplaceLineEndings("\n").Split("\n\n").Select((block, i) =>
            {
                var lines = block.Trim().Split('\n').Select(l => l.Split('|', StringSplitOptions.TrimEntries)).ToArray();
                if (lines.Length != 3 || lines.Any(l => l.Length != 5)) throw new FormatException($"{prefix} {i + 1}: three lines, each a question and four answers");
                return Card($"{prefix}-{i + 1:00}", "quiz", 1, [], hy: lines[0][0], en: lines[1][0], ru: lines[2][0],
                    hyOptions: lines[0][1..], enOptions: lines[1][1..], ruOptions: lines[2][1..]);
            })];

        private const string Geography = """
            Ո՞րն է Ճապոնիայի մայրաքաղաքը։ | Տոկիո | Կիոտո | Օսակա | Սեուլ
            What is the capital of Japan? | Tokyo | Kyoto | Osaka | Seoul
            Какая столица у Японии? | Токио | Киото | Осака | Сеул

            Ո՞րն է Նորվեգիայի մայրաքաղաքը։ | Օսլո | Բերգեն | Ստոկհոլմ | Հելսինկի
            What is the capital of Norway? | Oslo | Bergen | Stockholm | Helsinki
            Какая столица у Норвегии? | Осло | Берген | Стокгольм | Хельсинки

            Ո՞րն է Հարավային Կորեայի մայրաքաղաքը։ | Սեուլ | Պուսան | Փխենյան | Տոկիո
            What is the capital of South Korea? | Seoul | Busan | Pyongyang | Tokyo
            Какая столица у Южной Кореи? | Сеул | Пусан | Пхеньян | Токио

            Նայրոբին ո՞ր երկրի մայրաքաղաքն է։ | Քենիա | Նիգերիա | Եթովպիա | Գանա
            Nairobi is the capital of which country? | Kenya | Nigeria | Ethiopia | Ghana
            Найроби — столица какой страны? | Кения | Нигерия | Эфиопия | Гана

            Բոգոտան ո՞ր երկրի մայրաքաղաքն է։ | Կոլումբիա | Վենեսուելա | Էկվադոր | Պերու
            Bogotá is the capital of which country? | Colombia | Venezuela | Ecuador | Peru
            Богота — столица какой страны? | Колумбия | Венесуэла | Эквадор | Перу

            Ո՞ր գետն է հոսում Փարիզով։ | Սենա | Լուարա | Հռենոս | Ռոն
            Which river flows through Paris? | Seine | Loire | Rhine | Rhône
            Какая река течёт через Париж? | Сена | Луара | Рейн | Рона

            Ո՞ր գետն է հոսում Լոնդոնով։ | Թեմզա | Սենա | Դանուբ | Սևերն
            Which river flows through London? | Thames | Seine | Danube | Severn
            Какая река течёт через Лондон? | Темза | Сена | Дунай | Северн

            Ո՞ր գետն է հոսում և՛ Վիեննայով, և՛ Բուդապեշտով։ | Դանուբ | Հռենոս | Էլբա | Վոլգա
            Which river flows through both Vienna and Budapest? | Danube | Rhine | Elbe | Volga
            Какая река течёт и через Вену, и через Будапешт? | Дунай | Рейн | Эльба | Волга

            Ո՞րն է Ասիայի ամենաերկար գետը։ | Յանցզի | Դեղին գետ | Մեկոնգ | Գանգես
            Which is the longest river in Asia? | Yangtze | Yellow River | Mekong | Ganges
            Какая река самая длинная в Азии? | Янцзы | Хуанхэ | Меконг | Ганг

            Ո՞րն է աշխարհի ամենամեծ լիճը։ | Կասպից ծով | Վերին լիճ | Բայկալ | Վիկտորիա
            Which is the largest lake in the world? | Caspian Sea | Lake Superior | Lake Baikal | Lake Victoria
            Какое озеро самое большое в мире? | Каспийское море | Верхнее | Байкал | Виктория

            Ո՞ր երկրում է Չիչեն Իցա հին քաղաքը։ | Մեքսիկա | Պերու | Գվատեմալա | Բրազիլիա
            In which country is the ancient city of Chichen Itza? | Mexico | Peru | Guatemala | Brazil
            В какой стране древний город Чичен-Ица? | Мексика | Перу | Гватемала | Бразилия

            Մեծ արգելախութը ո՞ր երկրի ափերի մոտ է։ | Ավստրալիա | Բրազիլիա | Ինդոնեզիա | Հարավային Աֆրիկա
            The Great Barrier Reef lies off the coast of which country? | Australia | Brazil | Indonesia | South Africa
            У берегов какой страны Большой Барьерный риф? | Австралия | Бразилия | Индонезия | ЮАР

            Ո՞ր մայրցամաքն է ամենացուրտը։ | Անտարկտիդա | Ասիա | Եվրոպա | Հյուսիսային Ամերիկա
            Which continent is the coldest? | Antarctica | Asia | Europe | North America
            Какой материк самый холодный? | Антарктида | Азия | Европа | Северная Америка

            Ո՞րն է ամենափոքր մայրցամաքը։ | Ավստրալիա | Եվրոպա | Անտարկտիդա | Հարավային Ամերիկա
            Which is the smallest continent? | Australia | Europe | Antarctica | South America
            Какой материк самый маленький? | Австралия | Европа | Антарктида | Южная Америка

            Ո՞ր երկիրն է և՛ Եվրոպայում, և՛ Ասիայում։ | Թուրքիա | Հունաստան | Իրան | Եգիպտոս
            Which country is in both Europe and Asia? | Turkey | Greece | Iran | Egypt
            Какая страна находится и в Европе, и в Азии? | Турция | Греция | Иран | Египет

            Ո՞ր երկրում է Կիլիմանջարո լեռը։ | Տանզանիա | Քենիա | Եթովպիա | Ուգանդա
            In which country is Mount Kilimanjaro? | Tanzania | Kenya | Ethiopia | Uganda
            В какой стране гора Килиманджаро? | Танзания | Кения | Эфиопия | Уганда

            Գրենլանդիան ո՞ր երկրին է պատկանում։ | Դանիա | Նորվեգիա | Իսլանդիա | Կանադա
            Which country does Greenland belong to? | Denmark | Norway | Iceland | Canada
            Какой стране принадлежит Гренландия? | Дания | Норвегия | Исландия | Канада

            Ո՞ր երկրի դրոշին է սպիտակ ֆոնի վրա կարմիր շրջան։ | Ճապոնիա | Չինաստան | Հարավային Կորեա | Վիետնամ
            Which country's flag is a red circle on white? | Japan | China | South Korea | Vietnam
            На флаге какой страны красный круг на белом? | Япония | Китай | Южная Корея | Вьетнам

            Ո՞ր երկրի դրոշին է մայրի ծառ։ | Լիբանան | Կիպրոս | Կանադա | Վրաստան
            Which country has a cedar tree on its flag? | Lebanon | Cyprus | Canada | Georgia
            На флаге какой страны изображён кедр? | Ливан | Кипр | Канада | Грузия

            Ո՞ր երկիրն է ձգվում Խաղաղ օվկիանոսի ափով՝ երկար ու նեղ շերտով։ | Չիլի | Պերու | Արգենտինա | Էկվադոր
            Which country is a long, thin strip along the Pacific coast? | Chile | Peru | Argentina | Ecuador
            Какая страна тянется длинной узкой полосой вдоль Тихого океана? | Чили | Перу | Аргентина | Эквадор

            Վիկտորիա ջրվեժը Զիմբաբվեի և ո՞ր երկրի սահմանին է։ | Զամբիա | Քենիա | Տանզանիա | Բոտսվանա
            Victoria Falls is on the border of Zimbabwe and which country? | Zambia | Kenya | Tanzania | Botswana
            Водопад Виктория на границе Зимбабве и какой страны? | Замбия | Кения | Танзания | Ботсвана

            Նիագարա ջրվեժը ո՞ր երկու երկրի սահմանին է։ | ԱՄՆ և Կանադա | ԱՄՆ և Մեքսիկա | Կանադա և Գրենլանդիա | Բրազիլիա և Արգենտինա
            Niagara Falls is on the border of which two countries? | USA and Canada | USA and Mexico | Canada and Greenland | Brazil and Argentina
            Ниагарский водопад на границе каких двух стран? | США и Канада | США и Мексика | Канада и Гренландия | Бразилия и Аргентина

            Ո՞րն է աշխարհի ամենաբարձր ջրվեժը։ | Անխել | Նիագարա | Վիկտորիա | Իգուասու
            Which is the highest waterfall in the world? | Angel Falls | Niagara Falls | Victoria Falls | Iguazu Falls
            Какой водопад самый высокий в мире? | Анхель | Ниагарский | Виктория | Игуасу

            Աֆրիկայի ո՞ր երկրում են ամենաշատ մարդիկ ապրում։ | Նիգերիա | Եգիպտոս | Եթովպիա | Հարավային Աֆրիկա
            Which African country has the most people? | Nigeria | Egypt | Ethiopia | South Africa
            В какой африканской стране больше всего жителей? | Нигерия | Египет | Эфиопия | ЮАР

            Ո՞ր գիծն է Երկիրը բաժանում հյուսիսային և հարավային կեսերի։ | Հասարակած | Գրինվիչի միջօրեական | Խեցգետնի արևադարձ | Հյուսիսային բևեռային շրջան
            Which line divides the Earth into northern and southern halves? | The equator | The prime meridian | The Tropic of Cancer | The Arctic Circle
            Какая линия делит Землю на северную и южную половины? | Экватор | Гринвичский меридиан | Тропик Рака | Северный полярный круг

            Ո՞ր լեռներն են Ռուսաստանում բաժանում Եվրոպան Ասիայից։ | Ուրալյան լեռներ | Կովկաս | Ալպեր | Կարպատներ
            Which mountains divide Europe from Asia in Russia? | The Urals | The Caucasus | The Alps | The Carpathians
            Какие горы в России разделяют Европу и Азию? | Уральские | Кавказ | Альпы | Карпаты

            Ո՞ր մայրցամաքում են Անդերը։ | Հարավային Ամերիկա | Հյուսիսային Ամերիկա | Աֆրիկա | Ասիա
            On which continent are the Andes? | South America | North America | Africa | Asia
            На каком материке Анды? | Южная Америка | Северная Америка | Африка | Азия

            Ո՞րն է Հարավային Ամերիկայի ամենամեծ երկիրը։ | Բրազիլիա | Արգենտինա | Պերու | Կոլումբիա
            Which is the largest country in South America? | Brazil | Argentina | Peru | Colombia
            Какая страна самая большая в Южной Америке? | Бразилия | Аргентина | Перу | Колумбия

            ԱՄՆ-ի ո՞ր նահանգն է կազմված Խաղաղ օվկիանոսի կղզիներից։ | Հավայի | Ալյասկա | Ֆլորիդա | Կալիֆոռնիա
            Which US state is made of islands in the Pacific? | Hawaii | Alaska | Florida | California
            Какой штат США состоит из островов в Тихом океане? | Гавайи | Аляска | Флорида | Калифорния

            Ո՞ր երկրում է Դուբայը։ | Արաբական Միացյալ Էմիրություններ | Կատար | Սաուդյան Արաբիա | Օման
            In which country is Dubai? | United Arab Emirates | Qatar | Saudi Arabia | Oman
            В какой стране Дубай? | ОАЭ | Катар | Саудовская Аравия | Оман

            Ո՞ր օվկիանոսն է Աֆրիկայի և Ավստրալիայի միջև։ | Հնդկական | Ատլանտյան | Խաղաղ | Հյուսիսային սառուցյալ
            Which ocean lies between Africa and Australia? | Indian | Atlantic | Pacific | Arctic
            Какой океан между Африкой и Австралией? | Индийский | Атлантический | Тихий | Северный Ледовитый

            Ո՞ր երկիրն է ամբողջությամբ շրջապատված Հարավային Աֆրիկայով։ | Լեսոտո | Էսվատինի | Բոտսվանա | Նամիբիա
            Which country is completely surrounded by South Africa? | Lesotho | Eswatini | Botswana | Namibia
            Какая страна со всех сторон окружена ЮАР? | Лесото | Эсватини | Ботсвана | Намибия

            Ո՞րն է Հունաստանի մայրաքաղաքը։ | Աթենք | Սալոնիկ | Սպարտա | Նիկոսիա
            What is the capital of Greece? | Athens | Thessaloniki | Sparta | Nicosia
            Какая столица у Греции? | Афины | Салоники | Спарта | Никосия

            Ո՞րն է Հունգարիայի մայրաքաղաքը։ | Բուդապեշտ | Վիեննա | Պրահա | Բուխարեստ
            What is the capital of Hungary? | Budapest | Vienna | Prague | Bucharest
            Какая столица у Венгрии? | Будапешт | Вена | Прага | Бухарест

            Ո՞րն է Չեխիայի մայրաքաղաքը։ | Պրահա | Բռնո | Բրատիսլավա | Վիեննա
            What is the capital of Czechia? | Prague | Brno | Bratislava | Vienna
            Какая столица у Чехии? | Прага | Брно | Братислава | Вена

            Ո՞րն է Շվեդիայի մայրաքաղաքը։ | Ստոկհոլմ | Օսլո | Գյոթեբորգ | Կոպենհագեն
            What is the capital of Sweden? | Stockholm | Oslo | Gothenburg | Copenhagen
            Какая столица у Швеции? | Стокгольм | Осло | Гётеборг | Копенгаген

            Ո՞րն է Թաիլանդի մայրաքաղաքը։ | Բանգկոկ | Պխուկետ | Հանոյ | Կուալա Լումպուր
            What is the capital of Thailand? | Bangkok | Phuket | Hanoi | Kuala Lumpur
            Какая столица у Таиланда? | Бангкок | Пхукет | Ханой | Куала-Лумпур

            Ո՞րն է Մեքսիկայի մայրաքաղաքը։ | Մեխիկո | Կանկուն | Գվադալախարա | Հավանա
            What is the capital of Mexico? | Mexico City | Cancún | Guadalajara | Havana
            Какая столица у Мексики? | Мехико | Канкун | Гвадалахара | Гавана

            Ո՞րն է Հնդկաստանի մայրաքաղաքը։ | Նյու Դելի | Մումբայ | Կալկաթա | Բանգալոր
            What is the capital of India? | New Delhi | Mumbai | Kolkata | Bangalore
            Какая столица у Индии? | Нью-Дели | Мумбаи | Калькутта | Бангалор

            Ո՞րն է Իրաքի մայրաքաղաքը։ | Բաղդադ | Բասրա | Դամասկոս | Թեհրան
            What is the capital of Iraq? | Baghdad | Basra | Damascus | Tehran
            Какая столица у Ирака? | Багдад | Басра | Дамаск | Тегеран

            Ո՞րն է Սիրիայի մայրաքաղաքը։ | Դամասկոս | Հալեպ | Բեյրութ | Բաղդադ
            What is the capital of Syria? | Damascus | Aleppo | Beirut | Baghdad
            Какая столица у Сирии? | Дамаск | Алеппо | Бейрут | Багдад

            Ո՞րն է Ֆինլանդիայի մայրաքաղաքը։ | Հելսինկի | Տալլին | Օսլո | Տուրկու
            What is the capital of Finland? | Helsinki | Tallinn | Oslo | Turku
            Какая столица у Финляндии? | Хельсинки | Таллин | Осло | Турку

            Ո՞րն է Իռլանդիայի մայրաքաղաքը։ | Դուբլին | Բելֆաստ | Կորկ | Էդինբուրգ
            What is the capital of Ireland? | Dublin | Belfast | Cork | Edinburgh
            Какая столица у Ирландии? | Дублин | Белфаст | Корк | Эдинбург

            Ո՞րն է Չիլիի մայրաքաղաքը։ | Սանտյագո | Վալպարաիսո | Լիմա | Բուենոս Այրես
            What is the capital of Chile? | Santiago | Valparaíso | Lima | Buenos Aires
            Какая столица у Чили? | Сантьяго | Вальпараисо | Лима | Буэнос-Айрес

            Ո՞րն է Սաուդյան Արաբիայի մայրաքաղաքը։ | Էր Ռիադ | Մեքքա | Ջիդդա | Դուբայ
            What is the capital of Saudi Arabia? | Riyadh | Mecca | Jeddah | Dubai
            Какая столица у Саудовской Аравии? | Эр-Рияд | Мекка | Джидда | Дубай

            Ո՞ր երկրում է Ֆուձի լեռը։ | Ճապոնիա | Չինաստան | Հարավային Կորեա | Ֆիլիպիններ
            In which country is Mount Fuji? | Japan | China | South Korea | Philippines
            В какой стране гора Фудзи? | Япония | Китай | Южная Корея | Филиппины

            Ո՞ր երկրում է Քեյփթաուն քաղաքը։ | Հարավային Աֆրիկա | Ավստրալիա | Քենիա | Եգիպտոս
            In which country is Cape Town? | South Africa | Australia | Kenya | Egypt
            В какой стране Кейптаун? | ЮАР | Австралия | Кения | Египет

            Ո՞ր գետն է հոսում Կահիրեով։ | Նեղոս | Կոնգո | Նիգեր | Եփրատ
            Which river flows through Cairo? | Nile | Congo | Niger | Euphrates
            Какая река течёт через Каир? | Нил | Конго | Нигер | Евфрат

            Ո՞ր երկու գետերի միջև էր Միջագետքը։ | Տիգրիս և Եփրատ | Նեղոս և Կոնգո | Ինդոս և Գանգես | Դանուբ և Հռենոս
            Mesopotamia lay between which two rivers? | Tigris and Euphrates | Nile and Congo | Indus and Ganges | Danube and Rhine
            Между какими реками лежала Месопотамия? | Тигр и Евфрат | Нил и Конго | Инд и Ганг | Дунай и Рейн

            Ո՞ր ծովն է Եվրոպայի և Աֆրիկայի միջև։ | Միջերկրական | Սև | Կարմիր | Բալթիկ
            Which sea lies between Europe and Africa? | Mediterranean | Black Sea | Red Sea | Baltic
            Какое море между Европой и Африкой? | Средиземное | Чёрное | Красное | Балтийское
            """;

        private const string History = """
            Ո՞վ առաջինը քայլեց Լուսնի վրա։ | Նիլ Արմսթրոնգ | Բազ Օլդրին | Յուրի Գագարին | Մայքլ Քոլինզ
            Who was the first person to walk on the Moon? | Neil Armstrong | Buzz Aldrin | Yuri Gagarin | Michael Collins
            Кто первым ступил на Луну? | Нил Армстронг | Базз Олдрин | Юрий Гагарин | Майкл Коллинз

            Ինչպե՞ս էր կոչվում տիեզերք թռած առաջին արբանյակը (1957)։ | Սպուտնիկ-1 | Վոստոկ-1 | Ապոլլոն-11 | Էքսպլորեր-1
            What was the first satellite sent into space (1957)? | Sputnik 1 | Vostok 1 | Apollo 11 | Explorer 1
            Как назывался первый спутник, запущенный в космос (1957)? | Спутник-1 | Восток-1 | Аполлон-11 | Эксплорер-1

            Ո՞ր թվականին սկսվեց Առաջին համաշխարհային պատերազմը։ | 1914 | 1918 | 1905 | 1920
            In which year did World War I begin? | 1914 | 1918 | 1905 | 1920
            В каком году началась Первая мировая война? | 1914 | 1918 | 1905 | 1920

            Ո՞վ էր ԱՄՆ-ի առաջին նախագահը։ | Ջորջ Վաշինգտոն | Աբրահամ Լինքոլն | Թոմաս Ջեֆերսոն | Ջոն Ադամս
            Who was the first President of the USA? | George Washington | Abraham Lincoln | Thomas Jefferson | John Adams
            Кто был первым президентом США? | Джордж Вашингтон | Авраам Линкольн | Томас Джефферсон | Джон Адамс

            Ո՞վ էր Նոբելյան մրցանակ ստացած առաջին կինը։ | Մարի Կյուրի | Մայր Թերեզա | Ֆլորենս Նայթինգեյլ | Ջեյն Օսթին
            Who was the first woman to win a Nobel Prize? | Marie Curie | Mother Teresa | Florence Nightingale | Jane Austen
            Кто первой из женщин получил Нобелевскую премию? | Мария Кюри | Мать Тереза | Флоренс Найтингейл | Джейн Остин

            Ո՞ր երկրի կայսրն էր Նապոլեոնը։ | Ֆրանսիա | Իտալիա | Իսպանիա | Ավստրիա
            Which country did Napoleon rule as emperor? | France | Italy | Spain | Austria
            Императором какой страны был Наполеон? | Франции | Италии | Испании | Австрии

            Ո՞ր թվականին Կոլումբոսը հասավ Ամերիկա։ | 1492 | 1592 | 1392 | 1500
            In which year did Columbus reach the Americas? | 1492 | 1592 | 1392 | 1500
            В каком году Колумб доплыл до Америки? | 1492 | 1592 | 1392 | 1500

            Ո՞ր քաղաքը թաղվեց Վեզուվի ժայթքումից մ.թ. 79 թվականին։ | Պոմպեյ | Հռոմ | Աթենք | Կարթագեն
            Which city was buried when Vesuvius erupted in AD 79? | Pompeii | Rome | Athens | Carthage
            Какой город засыпало при извержении Везувия в 79 году? | Помпеи | Рим | Афины | Карфаген

            Ո՞ր ճակատամարտում հայերը 1918 թվականին կանգնեցրին թուրքական բանակը։ | Սարդարապատի | Ավարայրի | Տիգրանակերտի | Չալդրանի
            In which battle of 1918 did Armenians stop the Ottoman army? | Sardarapat | Avarayr | Tigranakert | Chaldiran
            В какой битве 1918 года армяне остановили турецкую армию? | Сардарапатской | Аварайрской | Тигранакертской | Чалдыранской

            Ինչպե՞ս էին կոչվում միջնադարյան Ճապոնիայի ասպետները։ | Սամուրայներ | Նինձյաներ | Շոգուններ | Սումոիստներ
            What were the warriors of medieval Japan called? | Samurai | Ninja | Shoguns | Sumo wrestlers
            Как называли воинов средневековой Японии? | Самураи | Ниндзя | Сёгуны | Сумоисты

            Եգիպտոսի ո՞ր թագուհին էր կապված Հուլիոս Կեսարի և Մարկոս Անտոնիոսի հետ։ | Կլեոպատրա | Նեֆերտիտի | Հաթշեփսութ | Իսիդա
            Which queen of Egypt is linked with Julius Caesar and Mark Antony? | Cleopatra | Nefertiti | Hatshepsut | Isis
            Какая царица Египта связана с Юлием Цезарем и Марком Антонием? | Клеопатра | Нефертити | Хатшепсут | Исида

            Ո՞վ էր Թութանխամոնը։ | Եգիպտական փարավոն | Հռոմեական կայսր | Պարսից արքա | Հունական աստված
            Who was Tutankhamun? | An Egyptian pharaoh | A Roman emperor | A Persian king | A Greek god
            Кем был Тутанхамон? | Египетским фараоном | Римским императором | Персидским царём | Греческим богом

            Ո՞ր թվականին փլուզվեց ԽՍՀՄ-ը։ | 1991 | 1989 | 1985 | 1993
            In which year did the USSR break up? | 1991 | 1989 | 1985 | 1993
            В каком году распался СССР? | 1991 | 1989 | 1985 | 1993

            Ո՞վ ստեղծեց Եվրոպայում առաջին տպագրական մեքենան։ | Յոհան Գուտենբերգ | Լեոնարդո դա Վինչի | Մարտին Լյութեր | Գալիլեո Գալիլեյ
            Who made the first printing press in Europe? | Johannes Gutenberg | Leonardo da Vinci | Martin Luther | Galileo Galilei
            Кто создал первый в Европе печатный станок? | Иоганн Гутенберг | Леонардо да Винчи | Мартин Лютер | Галилео Галилей

            ԱՄՆ-ը ո՞ր երկրից գնեց Ալյասկան։ | Ռուսաստանից | Կանադայից | Բրիտանիայից | Իսպանիայից
            Which country sold Alaska to the USA? | Russia | Canada | Britain | Spain
            У какой страны США купили Аляску? | У России | У Канады | У Британии | У Испании

            Ո՞ր նավով 1620 թվականին պիլիգրիմները հասան Ամերիկա։ | Մեյֆլաուեր | Սանտա Մարիա | Բիգլ | Վիկտորի
            On which ship did the Pilgrims sail to America in 1620? | Mayflower | Santa María | Beagle | Victory
            На каком корабле пилигримы приплыли в Америку в 1620 году? | «Мэйфлауэр» | «Санта-Мария» | «Бигль» | «Виктори»

            Ո՞ւմ արշավախումբն առաջինը շրջեց Երկրի շուրջը։ | Ֆեռնան Մագելանի | Քրիստափոր Կոլումբոսի | Վասկո դա Գամայի | Ջեյմս Կուկի
            Whose expedition was the first to sail around the world? | Ferdinand Magellan's | Christopher Columbus's | Vasco da Gama's | James Cook's
            Чья экспедиция первой обогнула Землю? | Фернана Магеллана | Христофора Колумба | Васко да Гамы | Джеймса Кука

            Ո՞վ առաջնորդեց Հնդկաստանի խաղաղ պայքարն անկախության համար։ | Մահաթմա Գանդի | Ջավահարլալ Ներու | Բուդդա | Նելսոն Մանդելա
            Who led India's peaceful struggle for independence? | Mahatma Gandhi | Jawaharlal Nehru | Buddha | Nelson Mandela
            Кто возглавил мирную борьбу Индии за независимость? | Махатма Ганди | Джавахарлал Неру | Будда | Нельсон Мандела

            Ո՞վ դարձավ Հարավային Աֆրիկայի առաջին սևամորթ նախագահը 1994 թվականին։ | Նելսոն Մանդելա | Դեզմոնդ Տուտու | Քոֆի Անան | Մարտին Լյութեր Քինգ
            Who became South Africa's first Black president in 1994? | Nelson Mandela | Desmond Tutu | Kofi Annan | Martin Luther King
            Кто стал первым чернокожим президентом ЮАР в 1994 году? | Нельсон Мандела | Десмонд Туту | Кофи Аннан | Мартин Лютер Кинг

            Ո՞վ է ասել հայտնի «Ես երազանք ունեմ» ճառը։ | Մարտին Լյութեր Քինգ | Մալքոլմ Իքս | Բարաք Օբամա | Ջոն Քենեդի
            Who gave the famous "I Have a Dream" speech? | Martin Luther King Jr. | Malcolm X | Barack Obama | John F. Kennedy
            Кто произнёс знаменитую речь «У меня есть мечта»? | Мартин Лютер Кинг | Малкольм Икс | Барак Обама | Джон Кеннеди

            Ի՞նչ թռցրին Ռայթ եղբայրները 1903 թվականին։ | Շարժիչով ինքնաթիռ | Օդապարիկ | Ուղղաթիռ | Դիրիժաբլ
            What did the Wright brothers fly in 1903? | An airplane with an engine | A hot-air balloon | A helicopter | An airship
            Что подняли в воздух братья Райт в 1903 году? | Самолёт с мотором | Воздушный шар | Вертолёт | Дирижабль

            Ի՞նչ էին կառուցում հռոմեացիները, որ ջուրը հասցնեն քաղաքներ։ | Ջրատարներ | Բուրգեր | Զիկուրատներ | Պագոդաներ
            What did the Romans build to carry water into their cities? | Aqueducts | Pyramids | Ziggurats | Pagodas
            Что строили римляне, чтобы доставлять воду в города? | Акведуки | Пирамиды | Зиккураты | Пагоды

            Ո՞ր երկրում սկսվեց Վերածնունդը։ | Իտալիա | Ֆրանսիա | Անգլիա | Իսպանիա
            In which country did the Renaissance begin? | Italy | France | England | Spain
            В какой стране началось Возрождение? | Италия | Франция | Англия | Испания

            Ո՞վ էր Ռուսաստանի վերջին ցարը։ | Նիկոլայ Երկրորդ | Պետրոս Առաջին | Ալեքսանդր Երրորդ | Իվան Ահեղ
            Who was the last tsar of Russia? | Nicholas II | Peter the Great | Alexander III | Ivan the Terrible
            Кто был последним российским царём? | Николай II | Пётр I | Александр III | Иван Грозный

            Ումի՞ց էր հիմնականում պաշտպանում Չինական մեծ պարիսպը։ | Հյուսիսի քոչվորներից | Ճապոնական ծովահեններից | Հնդկական զորքերից | Ջրհեղեղներից
            The Great Wall of China was built mainly against… | Nomads from the north | Japanese pirates | Indian armies | Floods
            Великую Китайскую стену строили в основном для защиты от… | Кочевников с севера | Японских пиратов | Индийских войск | Наводнений

            Կանանցից ո՞վ առաջինը մենակ թռավ Ատլանտյան օվկիանոսի վրայով։ | Ամելիա Էրհարթ | Վալենտինա Տերեշկովա | Մարի Կյուրի | Կոկո Շանել
            Which woman was the first to fly alone across the Atlantic? | Amelia Earhart | Valentina Tereshkova | Marie Curie | Coco Chanel
            Какая женщина первой в одиночку перелетела Атлантику? | Амелия Эрхарт | Валентина Терешкова | Мария Кюри | Коко Шанель

            Ի՞նչ բացականչեց Արքիմեդը լոգարանում։ | Էվրիկա՜ | Բրավո՜ | Ուռա՜ | Կարպե դիեմ
            What did Archimedes shout in his bath? | Eureka! | Bravo! | Hooray! | Carpe diem!
            Что воскликнул Архимед в ванне? | Эврика! | Браво! | Ура! | Карпе дием!

            Ո՞ր երկրում բացվեց ուղևորների համար առաջին երկաթուղին։ | Մեծ Բրիտանիա | ԱՄՆ | Գերմանիա | Ֆրանսիա
            Which country opened the first passenger railway? | Britain | USA | Germany | France
            В какой стране открылась первая пассажирская железная дорога? | Великобритания | США | Германия | Франция

            Ի՞նչ սկսվեց Ֆրանսիայում 1789 թվականին։ | Ֆրանսիական հեղափոխությունը | Նապոլեոնի թագադրումը | Հարյուրամյա պատերազմը | Փարիզի կոմունան
            What began in France in 1789? | The French Revolution | Napoleon's coronation | The Hundred Years' War | The Paris Commune
            Что началось во Франции в 1789 году? | Французская революция | Коронация Наполеона | Столетняя война | Парижская коммуна

            Ո՞վ առաջինը հասավ Հարավային բևեռ։ | Ռուալ Ամունդսեն | Ռոբերտ Սքոթ | Էռնեստ Շեքլթոն | Էդմունդ Հիլարի
            Who was the first to reach the South Pole? | Roald Amundsen | Robert Scott | Ernest Shackleton | Edmund Hillary
            Кто первым достиг Южного полюса? | Руаль Амундсен | Роберт Скотт | Эрнест Шеклтон | Эдмунд Хиллари

            Ո՞վ Թենզինգ Նորգեյի հետ առաջինը բարձրացավ Էվերեստ 1953 թվականին։ | Էդմունդ Հիլարի | Ռուալ Ամունդսեն | Ռայնհոլդ Մեսներ | Ջորջ Մելորի
            Who first climbed Everest with Tenzing Norgay in 1953? | Edmund Hillary | Roald Amundsen | Reinhold Messner | George Mallory
            Кто вместе с Тенцингом Норгеем первым поднялся на Эверест в 1953 году? | Эдмунд Хиллари | Руаль Амундсен | Райнхольд Месснер | Джордж Мэллори

            Ո՞վ է գրել «Իլիականը» և «Ոդիսականը»։ | Հոմերոս | Պլատոն | Սոֆոկլես | Հերոդոտոս
            Who wrote the Iliad and the Odyssey? | Homer | Plato | Sophocles | Herodotus
            Кто написал «Илиаду» и «Одиссею»? | Гомер | Платон | Софокл | Геродот

            Ո՞րն էր ացտեկների մայրաքաղաքը։ | Տենոչտիտլան | Կուսկո | Տեոտիուական | Տիկալ
            What was the capital of the Aztecs? | Tenochtitlan | Cusco | Teotihuacan | Tikal
            Какой город был столицей ацтеков? | Теночтитлан | Куско | Теотиуакан | Тикаль

            Ո՞վ էր ԽՍՀՄ ղեկավարը Երկրորդ համաշխարհային պատերազմի տարիներին։ | Իոսիֆ Ստալին | Վլադիմիր Լենին | Նիկիտա Խրուշչով | Լեոնիդ Բրեժնև
            Who led the USSR during World War II? | Joseph Stalin | Vladimir Lenin | Nikita Khrushchev | Leonid Brezhnev
            Кто руководил СССР во время Второй мировой войны? | Иосиф Сталин | Владимир Ленин | Никита Хрущёв | Леонид Брежнев

            Ո՞ր թվականին թողարկվեց առաջին iPhone-ը։ | 2007 | 2005 | 2010 | 2001
            In which year did the first iPhone come out? | 2007 | 2005 | 2010 | 2001
            В каком году вышел первый iPhone? | 2007 | 2005 | 2010 | 2001

            Ի՞նչ ստեղծեց Թիմ Բեռներս-Լին։ | Համաշխարհային ցանցը (WWW) | Հեռախոսը | Էլեկտրոնային փոստը | Համակարգչի մկնիկը
            What did Tim Berners-Lee invent? | The World Wide Web | The telephone | Email | The computer mouse
            Что изобрёл Тим Бернерс-Ли? | Всемирную паутину (WWW) | Телефон | Электронную почту | Компьютерную мышь

            Ո՞վ հորինեց սեպագիրը։ | Շումերները | Եգիպտացիները | Հույները | Չինացիները
            Who invented cuneiform writing? | The Sumerians | The Egyptians | The Greeks | The Chinese
            Кто придумал клинопись? | Шумеры | Египтяне | Греки | Китайцы

            Ո՞ր երկիր ճանապարհորդեց Մարկո Պոլոն ու գրեց դրա մասին։ | Չինաստան | Ամերիկա | Ավստրալիա | Անտարկտիդա
            Which country did Marco Polo travel to and write about? | China | America | Australia | Antarctica
            В какую страну путешествовал Марко Поло и написал о ней? | В Китай | В Америку | В Австралию | В Антарктиду

            Հռոմեական ո՞ր կայսրն առաջինն ընդունեց քրիստոնեությունը։ | Կոստանդին Մեծ | Ներոն | Օգոստոս | Տրայանոս
            Which Roman emperor was the first to become a Christian? | Constantine the Great | Nero | Augustus | Trajan
            Какой римский император первым принял христианство? | Константин Великий | Нерон | Август | Траян
            

            Ո՞ր քաղաքի հետ է կապված Տրոյական ձիու պատմությունը։ | Տրոյա | Սպարտա | Աթենք | Կարթագեն
            Which city is the story of the Trojan Horse about? | Troy | Sparta | Athens | Carthage
            С каким городом связана история о троянском коне? | Троя | Спарта | Афины | Карфаген

            Որտեղի՞ց էին վիկինգները։ | Սկանդինավիայից | Իսպանիայից | Հունաստանից | Եգիպտոսից
            Where did the Vikings come from? | Scandinavia | Spain | Greece | Egypt
            Откуда были викинги? | Из Скандинавии | Из Испании | Из Греции | Из Египта

            Ո՞ր կայսրությունն ավելի քան հազար տարի կառավարվեց Կոստանդնուպոլսից։ | Բյուզանդական | Մոնղոլական | Ինկաների | Պարսկական
            Which empire was ruled from Constantinople for over a thousand years? | Byzantine | Mongol | Inca | Persian
            Какой империей больше тысячи лет правили из Константинополя? | Византийской | Монгольской | Империей инков | Персидской

            Ո՞ր թվականին տեղի ունեցավ Ռուսական հեղափոխությունը։ | 1917 | 1905 | 1921 | 1914
            In which year was the Russian Revolution? | 1917 | 1905 | 1921 | 1914
            В каком году произошла Октябрьская революция? | 1917 | 1905 | 1921 | 1914

            Ո՞վ էր ԱՄՆ-ի նախագահը Քաղաքացիական պատերազմի ժամանակ։ | Աբրահամ Լինքոլն | Ջորջ Վաշինգտոն | Թեոդոր Ռուզվելտ | Ջոն Քենեդի
            Who was US president during the American Civil War? | Abraham Lincoln | George Washington | Theodore Roosevelt | John F. Kennedy
            Кто был президентом США во время Гражданской войны? | Авраам Линкольн | Джордж Вашингтон | Теодор Рузвельт | Джон Кеннеди

            Ո՞րն էր ինկաների կայսրության մայրաքաղաքը։ | Կուսկո | Լիմա | Կիտո | Մաչու Պիկչու
            What was the capital of the Inca Empire? | Cusco | Lima | Quito | Machu Picchu
            Какой город был столицей империи инков? | Куско | Лима | Кито | Мачу-Пикчу

            Ո՞վ էր հին հույների ծովի աստվածը։ | Պոսեյդոն | Զևս | Հադես | Ապոլոն
            Who was the ancient Greek god of the sea? | Poseidon | Zeus | Hades | Apollo
            Кто был древнегреческим богом моря? | Посейдон | Зевс | Аид | Аполлон

            Ո՞ր ֆրանսուհին 15-րդ դարում բանակ առաջնորդեց։ | Ժաննա դ'Արկ | Մարի Անտուանետ | Եկատերինա Մեդիչի | Կոկո Շանել
            Which French woman led an army in the 15th century? | Joan of Arc | Marie Antoinette | Catherine de' Medici | Coco Chanel
            Какая француженка в XV веке возглавила армию? | Жанна д'Арк | Мария-Антуанетта | Екатерина Медичи | Коко Шанель

            Եվրոպական ո՞ր երկիրը գաղութացրեց Բրազիլիան։ | Պորտուգալիա | Իսպանիա | Ֆրանսիա | Նիդեռլանդներ
            Which European country colonised Brazil? | Portugal | Spain | France | The Netherlands
            Какая европейская страна колонизировала Бразилию? | Португалия | Испания | Франция | Нидерланды

            Հին աշխարհի ո՞ր հայտնի գրադարանն այրվեց։ | Ալեքսանդրիայի | Կոնգրեսի | Բոդլեյան | Մատենադարան
            Which famous library of the ancient world burned down? | The Library of Alexandria | The Library of Congress | The Bodleian Library | The Matenadaran
            Какая знаменитая библиотека древнего мира сгорела? | Александрийская | Библиотека Конгресса | Бодлианская | Матенадаран

            Ի՞նչ էր կապում Մետաքսի ճանապարհը։ | Չինաստանը և Եվրոպան | Ամերիկան և Աֆրիկան | Հնդկաստանը և Ավստրալիան | Ճապոնիան և Կանադան
            What did the Silk Road connect? | China and Europe | America and Africa | India and Australia | Japan and Canada
            Что соединял Великий шёлковый путь? | Китай и Европу | Америку и Африку | Индию и Австралию | Японию и Канаду
            """;

        private const string Nature = """
            Ո՞րն է ամենամեծ թռչունը։ | Ջայլամ | Էմու | Ալբատրոս | Կոնդոր
            Which is the largest bird? | Ostrich | Emu | Albatross | Condor
            Какая птица самая большая? | Страус | Эму | Альбатрос | Кондор

            Քանի՞ ոտք ունի միջատը։ | 6 | 8 | 4 | 10
            How many legs does an insect have? | 6 | 8 | 4 | 10
            Сколько ног у насекомого? | 6 | 8 | 4 | 10

            Քանի՞ ոտք ունի ութոտնուկը։ | 8 | 6 | 10 | 12
            How many arms does an octopus have? | 8 | 6 | 10 | 12
            Сколько щупалец у осьминога? | 8 | 6 | 10 | 12

            Որտե՞ղ է կենգուրուն պահում իր ձագին։ | Պարկում | Մեջքին | Բերանում | Թևի տակ
            Where does a kangaroo carry its baby? | In a pouch | On its back | In its mouth | Under its arm
            Где кенгуру носит детёныша? | В сумке | На спине | Во рту | Под мышкой

            Ո՞ր կաթնասունն իսկապես կարողանում է թռչել։ | Չղջիկ | Թռչող սկյուռ | Լեմուր | Ոզնի
            Which mammal can really fly? | Bat | Flying squirrel | Lemur | Hedgehog
            Какое млекопитающее по-настоящему умеет летать? | Летучая мышь | Белка-летяга | Лемур | Ёж

            Ո՞ր կենդանուն են անվանում «գազանների արքա»։ | Առյուծ | Վագր | Փիղ | Գորիլա
            Which animal is called the "king of the beasts"? | Lion | Tiger | Elephant | Gorilla
            Какое животное называют «царём зверей»? | Лев | Тигр | Слон | Горилла

            Ո՞ր կենդանին է գույնը փոխում, որ աննկատ մնա։ | Քամելեոն | Իգուանա | Գորտ | Կրիա
            Which animal changes colour to hide? | Chameleon | Iguana | Frog | Turtle
            Какое животное меняет цвет, чтобы спрятаться? | Хамелеон | Игуана | Лягушка | Черепаха

            Սովորաբար քանի՞ ճառագայթ ունի ծովաստղը։ | 5 | 6 | 8 | 4
            How many arms does a starfish usually have? | 5 | 6 | 8 | 4
            Сколько лучей обычно у морской звезды? | 5 | 6 | 8 | 4

            Կատվազգիներից ո՞րն ունի գծավոր մորթի։ | Վագր | Առյուծ | Ընձառյուծ | Գեպարդ
            Which big cat has stripes? | Tiger | Lion | Leopard | Cheetah
            У какой большой кошки полосатая шкура? | Тигр | Лев | Леопард | Гепард

            Ո՞րն է կատվազգիներից ամենամեծը։ | Վագր | Առյուծ | Յագուար | Ընձառյուծ
            Which is the largest wild cat? | Tiger | Lion | Jaguar | Leopard
            Какая из диких кошек самая крупная? | Тигр | Лев | Ягуар | Леопард

            Ո՞ր թռչունն է իմաստության խորհրդանիշ։ | Բու | Արծիվ | Թութակ | Կարապ
            Which bird is a symbol of wisdom? | Owl | Eagle | Parrot | Swan
            Какая птица — символ мудрости? | Сова | Орёл | Попугай | Лебедь

            Ո՞ր կենդանին է ամբողջ ձմեռը քնում։ | Արջ | Գայլ | Աղվես | Եղնիկ
            Which animal sleeps through the winter? | Bear | Wolf | Fox | Deer
            Какое животное спит всю зиму? | Медведь | Волк | Лиса | Олень

            Ո՞ր մայրցամաքում մրջյուններ չկան։ | Անտարկտիդա | Ավստրալիա | Եվրոպա | Հարավային Ամերիկա
            Which continent has no ants? | Antarctica | Australia | Europe | South America
            На каком материке нет муравьёв? | Антарктида | Австралия | Европа | Южная Америка

            Ո՞ր կենդանուն են անվանում «անապատի նավ»։ | Ուղտ | Ձի | Էշ | Փիղ
            Which animal is called the "ship of the desert"? | Camel | Horse | Donkey | Elephant
            Какое животное называют «кораблём пустыни»? | Верблюд | Лошадь | Осёл | Слон

            Ո՞ր կենդանին է գետերի վրա ամբարտակներ կառուցում։ | Կուղբ | Ջրասամույր | Ոնդատրա | Բադակտուց
            Which animal builds dams on rivers? | Beaver | Otter | Muskrat | Platypus
            Какое животное строит плотины на реках? | Бобр | Выдра | Ондатра | Утконос

            Ո՞ր ծառի վրա են կաղիններ աճում։ | Կաղնի | Թխկի | Սոճի | Կեչի
            Which tree grows acorns? | Oak | Maple | Pine | Birch
            На каком дереве растут жёлуди? | Дуб | Клён | Сосна | Берёза

            Ինչպե՞ս են կոչվում գորտի ձագերը։ | Շերեփուկներ | Թրթուրներ | Հորթեր | Ճուտեր
            What is a baby frog called? | Tadpole | Caterpillar | Calf | Chick
            Как называется детёныш лягушки? | Головастик | Гусеница | Телёнок | Цыплёнок

            Ո՞ր կենդանին կարող է նոր պոչ աճեցնել։ | Մողես | Օձ | Կրիա | Կոկորդիլոս
            Which animal can grow a new tail? | Lizard | Snake | Turtle | Crocodile
            Какое животное может отрастить новый хвост? | Ящерица | Змея | Черепаха | Крокодил

            Ո՞րն է ամենափոքր թռչունը։ | Կոլիբրի | Ճնճղուկ | Երաշտահավ | Ծիծեռնակ
            Which is the smallest bird? | Hummingbird | Sparrow | Tit | Swallow
            Какая птица самая маленькая? | Колибри | Воробей | Синица | Ласточка

            Ո՞րն է ամենամեծ ձուկը։ | Կետնաշնաձուկ | Կապույտ կետ | Սպիտակ շնաձուկ | Թրաձուկ
            Which is the largest fish? | Whale shark | Blue whale | Great white shark | Swordfish
            Какая рыба самая большая? | Китовая акула | Синий кит | Белая акула | Рыба-меч

            Ինչպե՞ս են կոչվում միայն բույսեր ուտող կենդանիները։ | Բուսակերներ | Մսակերներ | Ամենակերներ | Գիշատիչներ
            What are animals that eat only plants called? | Herbivores | Carnivores | Omnivores | Predators
            Как называют животных, которые едят только растения? | Травоядные | Хищные | Всеядные | Плотоядные

            Սրանցից ո՞վ է հիմնականում գիշերը արթուն։ | Ոզնի | Սկյուռ | Հավ | Աղավնի
            Which of these is awake mainly at night? | Hedgehog | Squirrel | Chicken | Pigeon
            Кто из них бодрствует в основном ночью? | Ёж | Белка | Курица | Голубь

            Պինգվինների քանի՞ տեսակ է ապրում Հյուսիսային բևեռում։ | Ոչ մեկը | 2 | 5 | 1
            How many kinds of penguin live at the North Pole? | None | 2 | 5 | 1
            Сколько видов пингвинов живёт на Северном полюсе? | Ни одного | 2 | 5 | 1

            Ի՞նչն է տերևներին կանաչ գույն տալիս։ | Քլորոֆիլը | Մելանինը | Ջուրը | Արևի լույսը
            What makes leaves green? | Chlorophyll | Melanin | Water | Sunlight
            Что делает листья зелёными? | Хлорофилл | Меланин | Вода | Солнечный свет

            Բույսի ո՞ր մասն է հողից ջուր վերցնում։ | Արմատները | Տերևները | Ծաղիկները | Ցողունը
            Which part of a plant takes water from the soil? | The roots | The leaves | The flowers | The stem
            Какая часть растения берёт воду из почвы? | Корни | Листья | Цветки | Стебель

            Ինչպե՞ս է կոչվում մեր գալակտիկան։ | Ծիր Կաթին | Անդրոմեդա | Օրիոն | Մեծ Արջ
            What is our galaxy called? | The Milky Way | Andromeda | Orion | The Great Bear
            Как называется наша галактика? | Млечный Путь | Андромеда | Орион | Большая Медведица

            Ի՞նչն է հիմնականում առաջացնում ծովի մակընթացությունները։ | Լուսինը | Քամին | Երկրաշարժերը | Ամպերը
            What mainly causes the tides of the sea? | The Moon | The wind | Earthquakes | Clouds
            Что в основном вызывает морские приливы? | Луна | Ветер | Землетрясения | Облака

            Ինչպե՞ս են կոչվում աստղերի խմբերը, որոնք երկնքում պատկեր են կազմում։ | Համաստեղություններ | Գալակտիկաներ | Գիսաստղեր | Միգամածություններ
            What do we call groups of stars that form a picture in the sky? | Constellations | Galaxies | Comets | Nebulae
            Как называют группы звёзд, которые складываются в рисунок на небе? | Созвездия | Галактики | Кометы | Туманности

            Որտե՞ղ է Արեգակնային համակարգի ամենամեծ հրաբուխը։ | Մարսի վրա | Երկրի վրա | Լուսնի վրա | Վեներայի վրա
            Where is the largest volcano in the Solar System? | On Mars | On Earth | On the Moon | On Venus
            Где самый большой вулкан Солнечной системы? | На Марсе | На Земле | На Луне | На Венере

            Ինչի՞ց է հիմնականում կազմված Երկրի միջուկը։ | Երկաթից և նիկելից | Ժայռից | Լավայից | Ոսկուց
            What is the Earth's core mostly made of? | Iron and nickel | Rock | Lava | Gold
            Из чего в основном состоит ядро Земли? | Из железа и никеля | Из камня | Из лавы | Из золота

            Որքա՞ն ժամանակում է Երկիրը մեկ անգամ պտտվում իր առանցքի շուրջ։ | Մոտ 24 ժամում | 12 ժամում | 36 ժամում | Մեկ տարում
            How long does the Earth take to spin once? | About 24 hours | 12 hours | 36 hours | A year
            За сколько Земля делает один оборот вокруг своей оси? | Примерно за 24 часа | За 12 часов | За 36 часов | За год

            Ինչպե՞ս են կոչվում ամպերից թափվող սառցե գնդիկները։ | Կարկուտ | Ձյուն | Թաց ձյուն | Ցող
            What do we call balls of ice that fall from clouds? | Hail | Snow | Sleet | Dew
            Как называют ледяные шарики, падающие из облаков? | Град | Снег | Мокрый снег | Роса

            Ո՞ր գույնն է ծիածանի ամենավերևում։ | Կարմիր | Մանուշակագույն | Կապույտ | Դեղին
            Which colour is at the top of a rainbow? | Red | Violet | Blue | Yellow
            Какой цвет у радуги сверху? | Красный | Фиолетовый | Синий | Жёлтый

            Փեթակում ո՞վ է ձու ածում։ | Մայր մեղուն | Բանվոր մեղուները | Բոռերը | Բոլորը
            Who lays the eggs in a beehive? | The queen | The worker bees | The drones | All of them
            Кто откладывает яйца в улье? | Матка | Рабочие пчёлы | Трутни | Все
            

            Ո՞ր կենդանին է իր տունը մեջքին կրում։ | Խխունջ | Ոզնի | Բզեզ | Գորտ
            Which animal carries its house on its back? | Snail | Hedgehog | Beetle | Frog
            Какое животное носит свой домик на спине? | Улитка | Ёж | Жук | Лягушка

            Ինչից են կազմված եղջերուի եղջյուրները։ | Ոսկորից | Եղջրանյութից | Ատամից | Մազից
            What are a deer's antlers made of? | Bone | Horn | Tooth | Hair
            Из чего состоят рога оленя? | Из кости | Из рогового вещества | Из зуба | Из шерсти

            Ո՞ր թռչունն է ձվերը դնում ուրիշ թռչունների բներում։ | Կկու | Ճնճղուկ | Արագիլ | Ագռավ
            Which bird lays its eggs in other birds' nests? | Cuckoo | Sparrow | Stork | Crow
            Какая птица подкладывает яйца в чужие гнёзда? | Кукушка | Воробей | Аист | Ворона

            Ըստ հին հավատալիքի՝ ո՞ր թռչունն է երեխաներ բերում։ | Արագիլ | Կռունկ | Կարապ | Հավալուսն
            Which bird is said to bring babies? | Stork | Crane | Swan | Pelican
            Какая птица, по поверью, приносит детей? | Аист | Журавль | Лебедь | Пеликан

            Ո՞ր կենդանին է մարդու ամենամոտ ազգականը։ | Շիմպանզե | Գորիլա | Օրանգուտան | Գիբոն
            Which animal is humans' closest relative? | Chimpanzee | Gorilla | Orangutan | Gibbon
            Какое животное — ближайший родственник человека? | Шимпанзе | Горилла | Орангутан | Гиббон

            Ո՞ր բույսը կարող է օրական գրեթե մեկ մետր աճել։ | Բամբուկ | Կաղնի | Արևածաղիկ | Կակտուս
            Which plant can grow almost a metre in a day? | Bamboo | Oak | Sunflower | Cactus
            Какое растение может вырасти почти на метр за день? | Бамбук | Дуб | Подсолнух | Кактус

            Ո՞ր ծաղիկն է երիտասարդ ժամանակ շրջվում Արևի ետևից։ | Արևածաղիկ | Վարդ | Կակաչ | Երիցուկ
            Which flower turns to follow the Sun while it is young? | Sunflower | Rose | Tulip | Daisy
            Какой цветок, пока молодой, поворачивается за Солнцем? | Подсолнух | Роза | Тюльпан | Ромашка

            Որտե՞ղ է կակտուսը ջուր պահում։ | Ցողունում | Միայն արմատներում | Ծաղիկներում | Փշերում
            Where does a cactus store water? | In its stem | Only in its roots | In its flowers | In its spines
            Где кактус запасает воду? | В стебле | Только в корнях | В цветках | В колючках

            Ինչպե՞ս են կոչվում կենդանիներին ուսումնասիրող գիտնականները։ | Կենդանաբաններ | Բուսաբաններ | Երկրաբաններ | Աստղագետներ
            What are scientists who study animals called? | Zoologists | Botanists | Geologists | Astronomers
            Как называют учёных, изучающих животных? | Зоологи | Ботаники | Геологи | Астрономы

            Ո՞ր մոլորակն է չափերով ամենամոտը Երկրին։ | Վեներա | Մարս | Մերկուրի | Նեպտուն
            Which planet is closest in size to Earth? | Venus | Mars | Mercury | Neptune
            Какая планета ближе всех к Земле по размеру? | Венера | Марс | Меркурий | Нептун

            Իրականում ի՞նչ է «ընկնող աստղը»։ | Մթնոլորտում այրվող երկնաքար | Իսկական ընկնող աստղ | Գիսաստղի պոչ | Արբանյակ
            What is a "shooting star" really? | A meteor burning up in the air | A real falling star | A comet's tail | A satellite
            Что такое «падающая звезда» на самом деле? | Сгорающий в воздухе метеор | Настоящая падающая звезда | Хвост кометы | Спутник

            Ինչպե՞ս է կոչվում Լուսնի փուլը, երբ այն չի երևում։ | Նորալուսին | Լիալուսին | Կիսալուսին | Մահիկ
            What is the Moon's phase called when we can't see it? | New moon | Full moon | Half moon | Crescent
            Как называется фаза Луны, когда её не видно? | Новолуние | Полнолуние | Полумесяц | Серп

            Ո՞ր թռչունն է կատարում ամենաերկար չվերթը։ | Բևեռային ծովածիծառ | Ծիծեռնակ | Արագիլ | Արծիվ
            Which bird makes the longest migration? | Arctic tern | Swallow | Stork | Eagle
            Какая птица совершает самый длинный перелёт? | Полярная крачка | Ласточка | Аист | Орёл

            Ո՞ր կենդանին կարող է քնել ուղեղի միայն մի կեսով։ | Դելֆին | Կատու | Ձի | Կով
            Which animal can sleep with only half of its brain? | Dolphin | Cat | Horse | Cow
            Какое животное может спать только половиной мозга? | Дельфин | Кошка | Лошадь | Корова

            Քանի՞ թև ունի մեղուն։ | 4 | 2 | 6 | 8
            How many wings does a bee have? | 4 | 2 | 6 | 8
            Сколько крыльев у пчелы? | 4 | 2 | 6 | 8

            Սովորաբար քանի՞ աչք ունի սարդը։ | 8 | 2 | 6 | 4
            How many eyes does a spider usually have? | 8 | 2 | 6 | 4
            Сколько глаз обычно у паука? | 8 | 2 | 6 | 4
            """;

        private const string Food = """
            Ո՞ր երկրից է սուշին։ | Ճապոնիա | Չինաստան | Կորեա | Թաիլանդ
            Which country is sushi from? | Japan | China | Korea | Thailand
            Из какой страны суши? | Япония | Китай | Корея | Таиланд

            Ո՞ր երկրի ուտեստ է պաելյան։ | Իսպանիա | Իտալիա | Մեքսիկա | Պորտուգալիա
            Paella is a dish from which country? | Spain | Italy | Mexico | Portugal
            Паэлья — блюдо какой страны? | Испания | Италия | Мексика | Португалия

            Ո՞ր երկիրն է հայտնի տակոսով։ | Մեքսիկա | Իսպանիա | Արգենտինա | Կուբա
            Which country is famous for tacos? | Mexico | Spain | Argentina | Cuba
            Какая страна славится тако? | Мексика | Испания | Аргентина | Куба

            Ինչի՞ց են հիմնականում պատրաստում հումուսը։ | Սիսեռից | Ոսպից | Լոբուց | Ոլոռից
            What is hummus mainly made from? | Chickpeas | Lentils | Beans | Peas
            Из чего в основном делают хумус? | Из нута | Из чечевицы | Из фасоли | Из гороха

            Ինչի՞ց են պատրաստում տոֆուն։ | Սոյայից | Բրնձից | Ցորենից | Եգիպտացորենից
            What is tofu made from? | Soybeans | Rice | Wheat | Corn
            Из чего делают тофу? | Из сои | Из риса | Из пшеницы | Из кукурузы

            Ո՞ր համեմունքն է ամենաթանկը։ | Զաֆրան | Վանիլ | Դարչին | Սև պղպեղ
            Which spice is the most expensive? | Saffron | Vanilla | Cinnamon | Black pepper
            Какая пряность самая дорогая? | Шафран | Ваниль | Корица | Чёрный перец

            Ո՞ր համեմունքն են ստանում ծառի կեղևից։ | Դարչին | Մշկընկույզ | Մեխակ | Կոճապղպեղ
            Which spice comes from tree bark? | Cinnamon | Nutmeg | Cloves | Ginger
            Какую пряность получают из коры дерева? | Корицу | Мускатный орех | Гвоздику | Имбирь

            Ո՞ր համեմունքն է կարրիին դեղին գույն տալիս։ | Քրքում | Զաֆրան | Պապրիկա | Քեմոն
            Which spice makes curry yellow? | Turmeric | Saffron | Paprika | Cumin
            Какая пряность делает карри жёлтым? | Куркума | Шафран | Паприка | Кумин

            Իրականում ի՞նչ է գետնանուշը։ | Լոբազգի բույս | Ընկույզ | Ծառի սերմ | Միրգ
            What is a peanut really? | A legume | A nut | A tree seed | A fruit
            Чем на самом деле является арахис? | Бобовым | Орехом | Семенем дерева | Фруктом

            Ո՞ր ընկույզն է Nutella-ի հիմքը։ | Պնդուկ | Նուշ | Ընկույզ | Քեշյու
            Which nut is Nutella made with? | Hazelnut | Almond | Walnut | Cashew
            Какой орех лежит в основе Nutella? | Фундук | Миндаль | Грецкий орех | Кешью

            Ո՞ր ըմպելիքն են ստանում խաղողը խմորելով։ | Գինի | Գարեջուր | Սիդր | Կվաս
            Which drink is made by fermenting grapes? | Wine | Beer | Cider | Kvass
            Какой напиток получают, сбраживая виноград? | Вино | Пиво | Сидр | Квас

            Ինչի՞ց են հիմնականում պատրաստում գարեջուրը։ | Գարուց | Բրնձից | Կարտոֆիլից | Խաղողից
            What is beer mostly made from? | Barley | Rice | Potatoes | Grapes
            Из чего в основном делают пиво? | Из ячменя | Из риса | Из картофеля | Из винограда

            Ո՞ր մրգից են պատրաստում սիդրը։ | Խնձորից | Խաղողից | Սալորից | Բալից
            Which fruit is cider made from? | Apples | Grapes | Plums | Cherries
            Из какого фрукта делают сидр? | Из яблок | Из винограда | Из слив | Из вишни

            Շամպայնն իր անունը ո՞ր երկրի շրջանից է ստացել։ | Ֆրանսիա | Իտալիա | Իսպանիա | Գերմանիա
            Which country's region gives champagne its name? | France | Italy | Spain | Germany
            Регион какой страны дал имя шампанскому? | Франции | Италии | Испании | Германии

            Ո՞ր ըմպելիքով է հայտնի Հայաստանը՝ խաղողից, տակառներում հնեցված։ | Կոնյակ | Օղի | Վիսկի | Ռոմ
            Which grape drink aged in barrels is Armenia famous for? | Brandy | Vodka | Whisky | Rum
            Каким выдержанным в бочках виноградным напитком славится Армения? | Коньяком | Водкой | Виски | Ромом

            Ո՞ր բանջարեղենն է կտրելիս արտասվել տալիս։ | Սոխ | Սխտոր | Գազար | Կաղամբ
            Which vegetable makes you cry when you cut it? | Onion | Garlic | Carrot | Cabbage
            Какой овощ заставляет плакать, когда его режешь? | Лук | Чеснок | Морковь | Капуста

            Ո՞ր երկրից է ֆետա պանիրը։ | Հունաստան | Իտալիա | Ֆրանսիա | Թուրքիա
            Which country is feta cheese from? | Greece | Italy | France | Turkey
            Из какой страны сыр фета? | Греция | Италия | Франция | Турция

            Ո՞ր երկրից է պարմեզան պանիրը։ | Իտալիա | Ֆրանսիա | Շվեյցարիա | Իսպանիա
            Which country is Parmesan cheese from? | Italy | France | Switzerland | Spain
            Из какой страны сыр пармезан? | Италия | Франция | Швейцария | Испания

            Ո՞ր պանիրն է հայտնի իր մեծ անցքերով։ | Էմենտալ | Չեդեր | Բրի | Ֆետա
            Which cheese is famous for its big holes? | Emmental | Cheddar | Brie | Feta
            Какой сыр славится большими дырками? | Эмменталь | Чеддер | Бри | Фета

            Ավանդաբար ի՞նչ կաթից են պատրաստում մոցարելան։ | Գոմեշի | Այծի | Ոչխարի | Ուղտի
            Traditionally, what milk is mozzarella made from? | Buffalo milk | Goat milk | Sheep milk | Camel milk
            Из какого молока традиционно делают моцареллу? | Из молока буйволицы | Из козьего | Из овечьего | Из верблюжьего

            Ինչի՞ հետ են սովորաբար մատուցում վասաբին։ | Սուշիի | Պիցցայի | Մակարոնի | Տակոսի
            What is wasabi usually served with? | Sushi | Pizza | Pasta | Tacos
            С чем обычно подают васаби? | С суши | С пиццей | С пастой | С тако

            Ո՞ր միրգն է հայտնի իր շատ ուժեղ հոտով և կոչվում «մրգերի արքա»։ | Դուրիան | Մանգո | Արքայախնձոր | Պապայա
            Which strong-smelling fruit is called the "king of fruits"? | Durian | Mango | Pineapple | Papaya
            Какой фрукт с очень сильным запахом называют «королём фруктов»? | Дуриан | Манго | Ананас | Папайя

            Ինչպե՞ս է կոչվում մակարոնի թերթերով, սոուսով ու պանրով շերտ-շերտ իտալական ուտեստը։ | Լազանյա | Ռիզոտո | Նյոկի | Կարբոնարա
            What is the Italian dish of pasta sheets layered with sauce and cheese? | Lasagne | Risotto | Gnocchi | Carbonara
            Как называется итальянское блюдо из слоёв пасты, соуса и сыра? | Лазанья | Ризотто | Ньокки | Карбонара

            Ինչի՞ց են պատրաստում ռիզոտոն։ | Բրնձից | Մակարոնից | Կարտոֆիլից | Բլղուրից
            What is risotto made from? | Rice | Pasta | Potatoes | Bulgur
            Из чего готовят ризотто? | Из риса | Из макарон | Из картофеля | Из булгура

            Ի՞նչն է բորշին կարմիր գույն տալիս։ | Բազուկը | Լոլիկը | Կարմիր պղպեղը | Բալը
            What gives borscht its red colour? | Beetroot | Tomatoes | Red pepper | Cherries
            Что придаёт борщу красный цвет? | Свёкла | Помидоры | Красный перец | Вишня

            Ո՞ր երկրից է կիմչին։ | Կորեա | Ճապոնիա | Չինաստան | Վիետնամ
            Which country is kimchi from? | Korea | Japan | China | Vietnam
            Из какой страны кимчи? | Корея | Япония | Китай | Вьетнам

            Ո՞ր երկրի ուտեստ է պադ թայը։ | Թաիլանդ | Վիետնամ | Չինաստան | Մալայզիա
            Pad thai is a dish from which country? | Thailand | Vietnam | China | Malaysia
            Пад-тай — блюдо какой страны? | Таиланд | Вьетнам | Китай | Малайзия

            Ո՞ր երկրից է գուլաշը։ | Հունգարիա | Լեհաստան | Չեխիա | Ավստրիա
            Which country is goulash from? | Hungary | Poland | Czechia | Austria
            Из какой страны гуляш? | Венгрия | Польша | Чехия | Австрия

            Ի՞նչ է զաուերկրաուտը։ | Թթու դրած կաղամբ | Թթու վարունգ | Թթվասեր | Թթու բազուկ
            What is sauerkraut? | Fermented cabbage | Pickled cucumbers | Sour cream | Pickled beetroot
            Что такое зауэркраут? | Квашеная капуста | Солёные огурцы | Сметана | Маринованная свёкла

            Ո՞ր երկիրն է ամենաշատ ձիթապտղի յուղ արտադրում։ | Իսպանիա | Իտալիա | Հունաստան | Թուրքիա
            Which country produces the most olive oil? | Spain | Italy | Greece | Turkey
            Какая страна производит больше всего оливкового масла? | Испания | Италия | Греция | Турция

            Ինչի՞ց են պատրաստում հարիսան։ | Ցորենից և մսից | Բրնձից և ձկից | Կարտոֆիլից և պանրից | Ոսպից և ձվից
            What is harissa (the Armenian porridge) made from? | Wheat and meat | Rice and fish | Potatoes and cheese | Lentils and eggs
            Из чего готовят арису? | Из пшеницы и мяса | Из риса и рыбы | Из картофеля и сыра | Из чечевицы и яиц

            Ինչի՞ց են պատրաստում խաշը։ | Տավարի ոտքերից | Գառան կողերից | Ձկից | Հավի թևերից
            What is khash made from? | Cow's feet | Lamb ribs | Fish | Chicken wings
            Из чего готовят хаш? | Из говяжьих ножек | Из бараньих рёбер | Из рыбы | Из куриных крылышек

            Ի՞նչ է գաթան։ | Քաղցր թխվածք | Ապուր | Պանիր | Ըմպելիք
            What is gata? | A sweet pastry | A soup | A cheese | A drink
            Что такое гата? | Сладкая выпечка | Суп | Сыр | Напиток

            Ինչի՞ց են պատրաստում թանը։ | Մածունից և ջրից | Կաթից և մեղրից | Վարունգի հյութից | Ծիրանի հյութից
            What is tan (the Armenian drink) made from? | Matsun and water | Milk and honey | Cucumber juice | Apricot juice
            Из чего делают тан? | Из мацуна и воды | Из молока и мёда | Из огуречного сока | Из абрикосового сока

            Ո՞ր հայկական ուտեստն են փաթաթում խաղողի կամ կաղամբի տերևի մեջ։ | Տոլմա | Խորոված | Ղափամա | Քյուֆթա
            Which Armenian dish is wrapped in grape or cabbage leaves? | Dolma | Khorovats | Ghapama | Kyufta
            Какое армянское блюдо заворачивают в виноградные или капустные листья? | Толма | Хоровац | Гапама | Кюфта

            Ինչի՞ց է պատրաստվում կապուչինոն։ | Էսպրեսոյից և կաթի փրփուրից | Թեյից և կաթից | Շոկոլադից և սերուցքից | Սուրճից և պաղպաղակից
            What is a cappuccino made of? | Espresso and milk foam | Tea and milk | Chocolate and cream | Coffee and ice cream
            Из чего делают капучино? | Из эспрессо и молочной пены | Из чая и молока | Из шоколада и сливок | Из кофе и мороженого

            Ինչպե՞ս է կոչվում ճապոնական կանաչ թեյի փոշին։ | Մատչա | Չայ | Մատե | Ռոյբուշ
            What is the Japanese green tea powder called? | Matcha | Chai | Mate | Rooibos
            Как называется японский порошковый зелёный чай? | Матча | Масала-чай | Мате | Ройбуш

            Ո՞ր ծառի սերմերից են պատրաստում շոկոլադը։ | Կակաոյի | Սուրճի | Վանիլի | Եղջերենու
            Chocolate is made from the beans of which tree? | Cacao | Coffee | Vanilla | Carob
            Из бобов какого дерева делают шоколад? | Какао | Кофе | Ванили | Рожкового дерева

            Ի՞նչն է խմորն ուռցնում։ | Խմորիչը | Աղը | Շաքարը | Յուղը
            What makes bread dough rise? | Yeast | Salt | Sugar | Oil
            Что заставляет тесто подниматься? | Дрожжи | Соль | Сахар | Масло

            Ինչի՞ց են մեղուները պատրաստում մեղրը։ | Ծաղիկների նեկտարից | Ծառի հյութից | Միայն ծաղկափոշուց | Մրգահյութից
            What do bees make honey from? | Flower nectar | Tree sap | Only pollen | Fruit juice
            Из чего пчёлы делают мёд? | Из цветочного нектара | Из древесного сока | Только из пыльцы | Из фруктового сока

            Ո՞ր միրգն են չորացնում, որ չամիչ ստանան։ | Խաղողը | Սալորը | Ծիրանը | Թուզը
            Which fruit is dried to make raisins? | Grapes | Plums | Apricots | Figs
            Какой фрукт сушат, чтобы получить изюм? | Виноград | Сливы | Абрикосы | Инжир

            Չրերից ո՞րն է չորացրած սալորը։ | Սալորաչիր | Չամիչ | Չիր | Թզաչիր
            Which dried fruit is made from plums? | Prunes | Raisins | Dried apricots | Dried figs
            Какой сухофрукт делают из слив? | Чернослив | Изюм | Курага | Сушёный инжир

            Ո՞ր միրգն է աճում ողկույզներով՝ որթատունկի վրա։ | Խաղող | Բալ | Խնձոր | Տանձ
            Which fruit grows in bunches on a vine? | Grapes | Cherries | Apples | Pears
            Какой фрукт растёт гроздьями на лозе? | Виноград | Вишня | Яблоки | Груши

            Ո՞ր միրգն է պինյա կոլադա կոկտեյլի հիմքը։ | Արքայախնձոր | Մանգո | Բանան | Նարինջ
            Which fruit is the base of a piña colada? | Pineapple | Mango | Banana | Orange
            Какой фрукт — основа коктейля пина колада? | Ананас | Манго | Банан | Апельсин
            

            Ֆալաֆելը տապակած գնդիկներ են, որոնք հիմնականում պատրաստում են… | Սիսեռից | Կարտոֆիլից | Մսից | Բրնձից
            Falafel are fried balls made mainly of… | Chickpeas | Potatoes | Meat | Rice
            Фалафель — жареные шарики, в основном из… | Нута | Картофеля | Мяса | Риса

            Ի՞նչ է ժենգյալով հացը։ | Տասնյակ կանաչիներով լցոնած հաց | Պանրով կարկանդակ | Մսով ապուր | Քաղցր թխվածք
            What is zhingyalov hats? | Flatbread filled with many herbs | A cheese pie | A meat soup | A sweet pastry
            Что такое женгялов хац? | Лепёшка с множеством трав | Пирог с сыром | Мясной суп | Сладкая выпечка

            Ինչի՞ց են պատրաստում սուջուխը։ | Ընկույզից և խաղողի հյութից | Չորացրած մսից | Պանրից | Խմորից
            What is sujukh (the Armenian sweet) made from? | Walnuts and grape juice | Dried meat | Cheese | Dough
            Из чего делают суджух (армянскую сладость)? | Из орехов и виноградного сока | Из вяленого мяса | Из сыра | Из теста

            Ի՞նչ է բաստուրման։ | Համեմունքներով չորացրած տավարի միս | Քաղցր հաց | Պանիր | Ապուր
            What is basturma? | Spiced, air-dried beef | A sweet bread | A cheese | A soup
            Что такое бастурма? | Вяленая говядина в специях | Сладкий хлеб | Сыр | Суп

            Ո՞ր երկրից է տիրամիսուն։ | Իտալիա | Ֆրանսիա | Իսպանիա | Ավստրիա
            Which country is tiramisu from? | Italy | France | Spain | Austria
            Из какой страны тирамису? | Италия | Франция | Испания | Австрия

            Ո՞ր ըմպելիքն են պատրաստում մեղրը խմորելով։ | Մեղրագինի | Կվաս | Սիդր | Սակե
            Which drink is made by fermenting honey? | Mead | Kvass | Cider | Sake
            Какой напиток делают, сбраживая мёд? | Медовуха | Квас | Сидр | Саке
            """;
    }
}
