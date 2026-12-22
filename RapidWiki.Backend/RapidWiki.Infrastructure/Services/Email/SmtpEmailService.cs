using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using RapidWiki.Application.Interfaces;

namespace RapidWiki.Infrastructure.Services.Email;

internal sealed class SmtpOptions
{
    public string Host { get; set; } = "email-ssl.com.br";
    public int Port { get; set; } = 465;
    public SecureSocketOptions SecurityMode { get; set; } = SecureSocketOptions.SslOnConnect;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "RapidWiki — Rapid Fibra";
    public int Timeout { get; set; } = 15;
}

internal sealed class SmtpEmailService(IOptions<SmtpOptions> configured) : IEmailService
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var settings = configured.Value;
        if (string.IsNullOrWhiteSpace(settings.Password))
            throw new InvalidOperationException("A credencial SMTP ainda não foi configurada.");

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(settings.Timeout));
        var ct = deadline.Token;

        using var mail = new MimeMessage();
        mail.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        mail.To.Add(MailboxAddress.Parse(message.Recipient));
        mail.Subject = message.Subject;
        var body = new BodyBuilder { TextBody = message.Text, HtmlBody = message.Html };
        if (message.InlineImage is { } image)
        {
            var attachment = body.LinkedResources.Add(image.Name, image.Content, new ContentType("image", "png"));
            attachment.ContentId = image.ContentId;
        }
        mail.Body = body.ToMessageBody();

        using var client = new MailKit.Net.Smtp.SmtpClient { Timeout = settings.Timeout * 1000 };
        await client.ConnectAsync(settings.Host, settings.Port, settings.SecurityMode, ct);
        await client.AuthenticateAsync(string.IsNullOrWhiteSpace(settings.Username) ? settings.FromAddress : settings.Username, settings.Password, ct);
        await client.SendAsync(FormatOptions.Default, new MailKit.SendRequest(mail), ct);
        // A resposta de SendAsync confirma a aceitação mesmo se a sessão cair antes de QUIT.
    }
}
