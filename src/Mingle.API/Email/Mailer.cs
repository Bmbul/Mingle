using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;

namespace Mingle.API.Email;

/// <summary>One email to one person, as HTML and as plain text.</summary>
public sealed record Mail(string To, string Subject, string Html, string Text);

/// <summary>Sends email. Not registered when no email service is set up.</summary>
public interface IMailer
{
    /// <summary>Hands the mail to the email service; throws when it is not accepted.</summary>
    Task SendAsync(Mail mail, CancellationToken ct = default);
}

/// <summary>The email service's address and sign-in. Plain SMTP, so changing the provider is only a change of settings.</summary>
public sealed class EmailOptions
{
    public const string Section = "Email";
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string From { get; set; } = "noreply@playmingle.app";
}

public sealed class SmtpMailer(EmailOptions options) : IMailer
{
    public async Task SendAsync(Mail mail, CancellationToken ct = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20)); // SmtpClient.Timeout does not count for async sends
        using var client = new SmtpClient(options.Host, options.Port) { EnableSsl = true, Credentials = new NetworkCredential(options.User, options.Password) };
        using var message = new MailMessage(new MailAddress(options.From, "Mingle"), new MailAddress(mail.To)) { Subject = mail.Subject, Body = mail.Text };
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(mail.Html, Encoding.UTF8, MediaTypeNames.Text.Html));
        try
        {
            await client.SendMailAsync(message, timeout.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException("The email service did not answer.");
        }
    }
}

/// <summary>Development only: the mail goes to the console instead of to anyone.</summary>
public sealed class ConsoleMailer(ILogger<ConsoleMailer> log) : IMailer
{
    public Task SendAsync(Mail mail, CancellationToken ct = default)
    {
        log.LogInformation("Email to {To}: {Subject}\n{Text}", mail.To, mail.Subject, mail.Text);
        return Task.CompletedTask;
    }
}
