using System.Net;
using Mingle.Engine;

namespace Mingle.API.Email;

/// <summary>The "choose a new password" email, in the player's language.</summary>
public static class ResetMail
{
    public const int LinkHours = 1;

    public static Mail Write(string to, string username, string link, Lang lang)
    {
        var (subject, hello, ask, button, ignore) = lang switch
        {
            Lang.Hy => ("Mingle․ նոր գաղտնաբառ", $"Բարև, {username}",
                "Գաղտնաբառը մոռացե՞լ եք։ Ոչինչ, սեղմեք կոճակը և ընտրեք նորը։", "Ընտրել նոր գաղտնաբառ",
                "Հղումը գործում է 1 ժամ։ Եթե դուք չեք խնդրել, պարզապես ուշադրություն մի դարձրեք․ ձեր գաղտնաբառը չի փոխվի։"),
            Lang.Ru => ("Mingle: новый пароль", $"Привет, {username}!",
                "Забыли пароль? Ничего страшного: нажмите кнопку и выберите новый.", "Выбрать новый пароль",
                "Ссылка работает 1 час. Если вы этого не просили, просто не обращайте внимания: пароль останется прежним."),
            _ => ("Mingle: new password", $"Hi {username},",
                "Forgot your password? No problem: press the button and choose a new one.", "Choose a new password",
                "The link works for 1 hour. If you didn't ask for this, just ignore it: your password stays as it is."),
        };
        static string E(string s) => WebUtility.HtmlEncode(s);
        var html = $"""
            <div style="font-family:system-ui,-apple-system,'Segoe UI',Roboto,sans-serif;font-size:16px;line-height:1.5;color:#1c1917;max-width:480px;margin:0 auto;padding:24px">
            <p style="font-size:22px;font-weight:800;margin:0 0 16px">Mingle</p>
            <p>{E(hello)}</p>
            <p>{E(ask)}</p>
            <p style="margin:24px 0"><a href="{E(link)}" style="display:inline-block;padding:14px 24px;border-radius:14px;background:#FF7A59;color:#1c1410;font-weight:700;text-decoration:none">{E(button)}</a></p>
            <p style="font-size:14px;color:#57534e">{E(ignore)}</p>
            </div>
            """;
        return new(to, subject, html, $"{hello}\n\n{ask}\n{link}\n\n{ignore}\n");
    }
}
