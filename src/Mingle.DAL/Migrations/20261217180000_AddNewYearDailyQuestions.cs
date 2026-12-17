using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Mingle.DAL.Seeding;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <summary>
    /// New Year questions, each set to its day from 21 to 31 December 2026. They are left not approved, so they never come
    /// up by themselves on another day. A line each: Armenian | Russian | English, as question = answers split by ";".
    /// </summary>
    [DbContext(typeof(MingleDbContext))]
    [Migration("20261217180000_AddNewYearDailyQuestions")]
    public sealed class AddNewYearDailyQuestions : Migration
    {
        private const string Questions = """
            Ամանորյա ո՞ր երգից ես արդեն հոգնել։ = Last Christmas-ից; Jingle Bells-ից; Բոլորից միանգամից; Ոչ մեկից, ձայնը բարձրացրու | От какой новогодней песни ты уже устал(а)? = Last Christmas; Jingle Bells; От всех сразу; Ни от какой, сделай громче | Which holiday song are you already tired of? = Last Christmas; Jingle Bells; All of them at once; None, turn it up
            Ամանորին տանը մենակ ես մնացել, ինչպես Քևինը։ Ի՞նչ ես անում։ = Պիցցա եմ պատվիրում; Գողերի համար թակարդ եմ դնում; Ամբողջ օրը քնում եմ; Մամայիս եմ զանգում | Ты на Новый год один дома, как Кевин. Что делаешь? = Заказываю пиццу; Ставлю ловушки для воров; Сплю весь день; Звоню маме | You are home alone for New Year, like Kevin. What do you do? = Order a pizza; Set traps for the burglars; Sleep all day; Call my mum
            Ո՞րն է Ամանորի ամենասարսափելի հարցը։ = Ե՞րբ ես ամուսնանալու; Ինչո՞ւ չես ուտում; Աշխատանքդ ո՞նց է; Բա մեզ մոտ ե՞րբ եք գալու | Какой самый страшный вопрос на Новый год? = Когда свадьба?; Почему не ешь?; Как работа?; А к нам когда придёте? | What is the scariest question at New Year? = When are you getting married?; Why aren't you eating?; How's work?; And when are you coming to ours?
            Ի՞նչ կգրես Ձմեռ պապին այս տարի։ = Լավ երեխա եմ եղել; Ո՞ւր է անցած տարվա նվերս; Նվեր պետք չէ, փող տուր; Հասցես նույնն է, էլ չմոլորվես | Что напишешь Деду Морозу в этом году? = Я хорошо себя вёл, честно; Где мой прошлый подарок?; Лучше деньгами; Адрес тот же, больше не заблудись | What will you write to Santa this year? = I've been good, honestly; Where is last year's present?; Cash is fine; Same address, don't get lost again
            Ամանորի գիշերը լույսերն անջատվեցին։ Ի՞նչ ես անում։ = Մոմ եմ վառում; Մյուսներին եմ վախեցնում; Հեռախոսիս մարտկոցն եմ նայում; Մթության մեջ ուտում եմ | В новогоднюю ночь погас свет. Что делаешь? = Зажигаю свечи; Пугаю остальных; Смотрю, сколько зарядки; Ем в темноте | The lights go out on New Year's Eve. What do you do? = Light candles; Scare the others; Check my phone battery; Keep eating in the dark
            Մի օրով Ձմեռ պապ ես դարձել։ Ի՞նչ ես անում առաջինը։ = Բոլորին փող եմ նվիրում; Եղջերուներով ման եմ գալիս; Մորուքս եմ սափրում; Աշխատանքից դուրս եմ գալիս | Ты на один день Дед Мороз. Что делаешь первым делом? = Дарю всем деньги; Катаюсь на оленях; Сбриваю бороду; Увольняюсь | You are Santa for a day. What do you do first? = Give everyone money; Go for a ride with the reindeer; Shave the beard; Quit the job
            Ձեր տանը ո՞վ է ամենաշատը հոգնում Ամանորից։ = Մաման; Ես; Սառնարանը; Հարևանները | Кто у вас дома больше всех устаёт от Нового года? = Мама; Я; Холодильник; Соседи | Who gets the most tired of New Year at your place? = Mum; Me; The fridge; The neighbours
            Ո՞վ կլինեիր ամանորյա հեքիաթում։ = Ձմեռ պապը; Ձյունանուշը; Եղջերուն; Հյուրը, որ տուն չի գնում | Кем бы ты был(а) в новогодней сказке? = Дедом Морозом; Снегурочкой; Оленем; Гостем, который не уходит | Who would you be in a New Year fairy tale? = Santa; The Snow Maiden; A reindeer; The guest who won't go home
            Նոր տարվա ո՞ր խոստումդ կխախտես առաջինը։ = Սպորտով զբաղվելը; Շուտ քնելը; Քիչ ծախսելը; Բոլորը, հենց հունվարի 1-ին | Какое новогоднее обещание нарушишь первым? = Заняться спортом; Раньше ложиться; Меньше тратить; Все сразу, 1 января | Which New Year promise will you break first? = Working out; Sleeping earlier; Spending less; All of them, on January 1
            Հունվարի 1-ն է, դուռը թակում են։ Ի՞նչ ես անում։ = Ներս եմ հրավիրում; Շտապ հագնվում եմ; Ձևացնում եմ, թե տանը չեմ; Նայում եմ՝ ձեռքին նվեր կա՞ | 1 января, стучат в дверь. Что делаешь? = Зову к столу; Срочно одеваюсь; Делаю вид, что никого нет; Смотрю, есть ли подарок в руках | It's January 1 and someone knocks. What do you do? = Invite them in; Get dressed, quickly; Pretend nobody's home; Check if they brought a present
            Ժամը ուղիղ 00:00 է։ Ի՞նչ ես անում։ = Բոլորին գրկում եմ; Երազանք եմ պահում; Զանգում եմ, բայց կապ չկա; Ցայվում եմ | Ровно 00:00. Что делаешь? = Обнимаю всех; Загадываю желание; Звоню, но связи нет; Отрываюсь | It's exactly midnight. What are you doing? = Hugging everyone; Making a wish; Calling, but there's no signal; Partying
            """;

        private static (string[] Text, string[][] Options)[] Rows() =>
            [.. Questions.ReplaceLineEndings("\n").Split('\n').Select(line => line.Split(" | ").Select(l => l.Split(" = ")).ToArray())
                .Select(l => (l.Select(x => x[0]).ToArray(), l.Select(x => x[1].Split("; ")).ToArray()))];

        private static string Id(int index) => $"'{StableId.For("daily", $"new-year-2026-{index + 1:00}")}'::uuid";
        private static string S(string text) => $"'{text.Replace("'", "''")}'";

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "INSERT INTO daily_questions (id, text_hy, text_ru, text_en, options_hy, options_ru, options_en, approved, created_at) VALUES\n"
                + string.Join(",\n", Rows().Select((q, i) =>
                    $"({Id(i)}, {string.Join(", ", q.Text.Select(S))}, {string.Join(", ", q.Options.Select(o => $"ARRAY[{string.Join(", ", o.Select(S))}]"))}, FALSE, now() + interval '{i} milliseconds')"))
                + "\nON CONFLICT (id) DO NOTHING;");
            migrationBuilder.Sql("INSERT INTO daily_days (day, question_id) VALUES\n"
                + string.Join(",\n", Rows().Select((_, i) => $"(date '2026-12-21' + {i}, {Id(i)})")) + "\nON CONFLICT DO NOTHING;");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            var ids = string.Join(", ", Rows().Select((_, i) => Id(i)));
            migrationBuilder.Sql($"DELETE FROM daily_days WHERE question_id IN ({ids});\nDELETE FROM daily_questions WHERE id IN ({ids});");
        }
    }
}
