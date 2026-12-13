using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Mingle.DAL.Seeding;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <summary>
    /// The first month of daily questions, in the order they come up; the admin panel edits them and adds more. A line
    /// each: Armenian | Russian | English, as question: answers split by ";".
    /// </summary>
    [DbContext(typeof(MingleDbContext))]
    [Migration("20261213190000_AddFirstDailyQuestions")]
    public sealed class AddFirstDailyQuestions : Migration
    {
        private const string Questions = """
            Ո՞ր գերուժը կընտրեիր։ = Թռչել; Մտքեր կարդալ; Անտեսանելի դառնալ; Ժամանակը կանգնեցնել | Какую суперсилу выбираешь? = Летать; Читать мысли; Становиться невидимкой; Останавливать время | Which superpower would you pick? = Flying; Reading minds; Being invisible; Stopping time
            Պիցայից մի կտոր է մնացել։ Ի՞նչ ես անում։ = Միանգամից վերցնում եմ; Հարցնում եմ՝ ով է ուզում; Սպասում եմ, որ ինձ առաջարկեն; Կեսն եմ վերցնում | Остался последний кусок пиццы. Что делаешь? = Сразу беру; Спрашиваю, кто хочет; Жду, пока предложат мне; Беру половину | One slice of pizza is left. What do you do? = Grab it; Ask who wants it; Wait to be offered it; Take half
            Որտե՞ղ կուզեիր արթնանալ վաղը։ = Ծովի ափին; Սարերում; Մեծ քաղաքում; Իմ անկողնում | Где хочешь проснуться завтра? = У моря; В горах; В большом городе; В своей кровати | Where would you like to wake up tomorrow? = By the sea; In the mountains; In a big city; In my own bed
            Ինչքա՞ն արագ ես պատասխանում, երբ գրում են։ = Միանգամից; Մի քանի ժամից; Երբ հիշում եմ; Մտքումս արդեն պատասխանել եմ | Как быстро ты отвечаешь на сообщения? = Сразу; Через пару часов; Когда вспомню; Отвечаю мысленно | How fast do you answer messages? = Right away; In a few hours; When I remember; I answer in my head
            Առանց ինչի՞ խորովածը խորոված չէ։ = Առանց լավաշի; Առանց սոխի; Առանց լոլիկ-բիբարի; Առանց լավ երաժշտության | Без чего шашлык не шашлык? = Без лаваша; Без лука; Без овощей на углях; Без хорошей музыки | What does a barbecue need most? = Lavash; Onions; Grilled vegetables; Good music
            Երկար ճանապարհ եք գնում։ Մեքենայում ի՞նչ ես անում։ = Վարում եմ; Երաժշտություն եմ դնում; Ուտելիք եմ բաժանում; Քնած եմ հետևում | Долгая дорога на машине. Что делаешь ты? = Веду; Включаю музыку; Раздаю еду; Сплю сзади | A long road trip. What are you doing? = Driving; Playing the music; Handing out food; Sleeping in the back
            Ի՞նչն ես ամենից հաճախ կորցնում։ = Բանալիները; Հեռախոսը; Ականջակալները; Ոչինչ չեմ կորցնում | Что ты теряешь чаще всего? = Ключи; Телефон; Наушники; Ничего не теряю | What do you lose most often? = Keys; My phone; Earphones; I never lose things
            Ուրբաթ երեկո է։ Ի՞նչ ես ուզում։ = Գնալ մարդաշատ տեղ; Խաղալ ընկերների հետ; Ֆիլմ նայել; Շուտ քնել | Вечер пятницы. Чего хочется? = Туда, где людно; Поиграть с друзьями; Посмотреть фильм; Лечь пораньше | It's Friday evening. What do you want? = Somewhere busy; Games with friends; A movie; An early night
            Հեռախոսիդ լիցքը 5% է։ Ի՞նչ ես անում։ = Խուճապի մեջ եմ ընկնում; Լիցքավորիչ եմ փնտրում; Օգտվում եմ, մինչև անջատվի; Ինձ մոտ այդպես չի լինում | В телефоне 5% заряда. Что делаешь? = Паникую; Ищу зарядку; Сижу, пока не сядет; У меня так не бывает | Your phone is at 5%. What do you do? = Panic; Look for a charger; Use it until it dies; That never happens to me
            Ո՞վ կլինեիր ֆիլմում։ = Գլխավոր հերոսը; Նրա ծիծաղելի ընկերը; Չարագործը; Նա, ով ամեն ինչ փչացնում է | Кто ты в фильме? = Главный герой; Его смешной друг; Злодей; Тот, кто всё портит | Who would you be in a movie? = The hero; The hero's funny friend; The villain; The one who ruins everything
            Ինչպիսի՞ն է քո իդեալական հանգստյան օրը։ = Ամբողջ օրը տանը; Բնության գրկում; Ընկերների հետ; Մինչև կեսօր քնած | Твой идеальный выходной? = Весь день дома; На природе; С друзьями; Спать до обеда | What's your perfect day off? = At home all day; Out in nature; With friends; Sleeping until noon
            Սո՞ւրճ, թե՞ թեյ։ = Սուրճ; Թեյ; Երկուսն էլ; Ոչ մեկը | Кофе или чай? = Кофе; Чай; И то, и другое; Ни то, ни другое | Coffee or tea? = Coffee; Tea; Both; Neither
            Ի՞նչ ես անում, երբ քունդ չի տանում։ = Հեռախոսս եմ վերցնում; Մտածում եմ ամեն ինչի մասին; Գնում եմ սառնարանի մոտ; Միանգամից քնում եմ | Что делаешь, когда не спится? = Беру телефон; Думаю обо всём подряд; Иду к холодильнику; Я всегда засыпаю сразу | What do you do when you can't sleep? = Pick up my phone; Think about everything; Go to the fridge; I always fall asleep fast
            Մեկ միլիոն դրամ ես շահել։ Առաջինը ի՞նչ ես անում։ = Ճամփորդում եմ; Մի կողմ եմ դնում; Նվերներ եմ առնում; Ինձ համար բան եմ առնում | Тебе достался миллион драмов. Что сделаешь первым делом? = Поеду путешествовать; Отложу; Куплю подарки близким; Куплю что-нибудь себе | You win a million drams. What's the first thing you do? = Travel; Save it; Buy gifts for people; Buy something for myself
            Որտե՞ղ ես երգում։ = Լոգարանում; Մեքենայում; Ամեն տեղ; Չեմ երգում | Где ты поёшь? = В душе; В машине; Везде; Не пою | Where do you sing? = In the shower; In the car; Everywhere; I don't sing
            Ընկերդ կես ժամ ուշանում է։ Ի՞նչ ես անում։ = Ոչինչ, ես էլ եմ ուշանում; Զանգում եմ; Մի քիչ նեղանում եմ; Ես էլ դեռ տանն եմ | Друг опаздывает на полчаса. Что делаешь? = Ничего, я тоже опаздываю; Звоню; Немного обижаюсь; Я тоже ещё дома | A friend is half an hour late. What do you do? = Nothing, I'm late too; Call them; Get a little upset; I'm still at home too
            Քանի՞ անգամ ես հետաձգում զարթուցիչը։ = Ոչ մի անգամ; Մեկ-երկու; Հաշիվը կորցնում եմ; Զարթուցիչ չեմ դնում | Сколько раз ты откладываешь будильник? = Ни разу; Раз или два; Сбиваюсь со счёта; Я без будильника | How many times do you snooze your alarm? = Never; Once or twice; I lose count; I don't set one
            Տարվա ո՞ր եղանակն ես ամենաշատը սիրում։ = Գարունը; Ամառը; Աշունը; Ձմեռը | Какое время года любишь больше всего? = Весну; Лето; Осень; Зиму | Which season do you love most? = Spring; Summer; Autumn; Winter
            Ո՞վ է սովորաբար ընտրում, թե որտեղ ուտել։ = Ես; Ընկերներս; Երկար վիճում ենք; Միշտ նույն տեղն ենք գնում | Кто обычно выбирает, где поесть? = Я; Друзья; Долго спорим; Всегда ходим в одно место | Who usually picks where to eat? = Me; My friends; We argue for ages; We always go to one place
            Անծանոթ համար է զանգում։ Ի՞նչ ես անում։ = Վերցնում եմ; Չեմ վերցնում; Համարն եմ փնտրում; Սպասում եմ, որ գրեն | Звонит незнакомый номер. Что делаешь? = Беру трубку; Не беру; Ищу номер в интернете; Жду, пока напишут | An unknown number is calling. What do you do? = Pick up; Let it ring; Look the number up; Wait for a message
            Մեկ օրով ո՞ւր կվերադառնայիր։ = Մանկություն; Դպրոց; Անցած ամառ; Ոչ մի տեղ, հիմա լավ է | Куда вернёшься на один день? = В детство; В школу; В прошлое лето; Никуда, сейчас хорошо | Where would you go back to for one day? = My childhood; School; Last summer; Nowhere, now is good
            Ի՞նչ կա միշտ քո սառնարանում։ = Պանիր; Ձու; Մի շատ հին բան; Միայն լույս | Что всегда есть в твоём холодильнике? = Сыр; Яйца; Что-то очень старое; Только свет | What's always in your fridge? = Cheese; Eggs; Something very old; Just the light
            Ինչի՞ վրա ես ամենահեշտը ծիծաղում։ = Վատ կատակների; Կենդանիների վիդեոների; Իմ իսկ կատակների; Ամեն ինչի | Что тебя легче всего рассмешит? = Плохие шутки; Видео с животными; Мои же шутки; Что угодно | What makes you laugh most easily? = Bad jokes; Animal videos; My own jokes; Anything
            Ի՞նչ կենդանի կպահեիր տանը։ = Շուն; Կատու; Մի անսովոր կենդանի; Ինձ էլ եմ հազիվ պահում | Какого питомца заведёшь? = Собаку; Кошку; Кого-нибудь необычного; Мне бы за собой уследить | Which pet would you get? = A dog; A cat; Something unusual; I barely look after myself
            Վեճից հետո ո՞վ է առաջինը գրում։ = Ես; Մյուսը; Երկուսս էլ սպասում ենք; Ես չեմ վիճում | Кто первым пишет после ссоры? = Я; Не я; Оба ждём; Я не ссорюсь | Who texts first after a fight? = Me; The other person; We both wait; I don't fight
            Մեկ ամիս առանց ինչի՞ չես դիմանա։ = Առանց հեռախոսի; Առանց սուրճի; Առանց քաղցրի; Առանց երաժշտության | Без чего не протянешь месяц? = Без телефона; Без кофе; Без сладкого; Без музыки | What could you not give up for a month? = My phone; Coffee; Sweets; Music
            Ինչքա՞ն ժամանակ է քեզ պետք, որ տանից դուրս գաս։ = 5 րոպե; Կես ժամ; Մեկ ժամ; Նայած ով է սպասում | Сколько тебе нужно, чтобы выйти из дома? = 5 минут; Полчаса; Час; Смотря кто ждёт | How long do you need to leave the house? = 5 minutes; Half an hour; An hour; Depends who's waiting
            Նվերի մեջ ի՞նչն է ամենակարևորը։ = Որ անսպասելի լինի; Որ պետք գա; Որ ձեռքով արված լինի; Որ թանկ լինի | Что в подарке главное? = Чтобы был неожиданным; Чтобы пригодился; Чтобы был сделан своими руками; Чтобы был дорогим | What matters most in a gift? = That it's a surprise; That it's useful; That it's handmade; That it's expensive
            Սոցցանցերում ի՞նչ ես անում։ = Անընդհատ բան եմ գցում; Միայն լայք եմ դնում; Լուռ նայում եմ; Այնտեղ չկամ | Чем занимаешься в соцсетях? = Всё время что-то выкладываю; Только ставлю лайки; Молча смотрю; Меня там нет | What do you do on social media? = Post all the time; Just like things; Watch quietly; I'm not there
            Օրվա ո՞ր ժամին ես քեզ ամենալավը զգում։ = Առավոտյան; Ցերեկը; Երեկոյան; Գիշերը | Когда ты чувствуешь себя лучше всего? = Утром; Днём; Вечером; Ночью | When do you feel your best? = In the morning; In the afternoon; In the evening; At night
            """;

        private static IEnumerable<(string[] Text, string[][] Options)> Rows() =>
            Questions.ReplaceLineEndings("\n").Split('\n').Select(line => line.Split(" | ").Select(l => l.Split(" = ")).ToArray())
                .Select(l => (l.Select(x => x[0]).ToArray(), l.Select(x => x[1].Split("; ")).ToArray()));

        private static string Id(int index) => $"'{StableId.For("daily", $"first-{index + 1:00}")}'::uuid";
        private static string S(string text) => $"'{text.Replace("'", "''")}'";

        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(
            "INSERT INTO daily_questions (id, text_hy, text_ru, text_en, options_hy, options_ru, options_en, approved, created_at) VALUES\n"
            + string.Join(",\n", Rows().Select((q, i) =>
                $"({Id(i)}, {string.Join(", ", q.Text.Select(S))}, {string.Join(", ", q.Options.Select(o => $"ARRAY[{string.Join(", ", o.Select(S))}]"))}, TRUE, now() + interval '{i} milliseconds')"))
            + "\nON CONFLICT (id) DO NOTHING;");

        protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(
            $"DELETE FROM daily_days WHERE question_id IN ({string.Join(", ", Rows().Select((_, i) => Id(i)))});\nDELETE FROM daily_questions WHERE id IN ({string.Join(", ", Rows().Select((_, i) => Id(i)))});");
    }
}
