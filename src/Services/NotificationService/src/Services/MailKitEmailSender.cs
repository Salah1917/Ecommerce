using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using NotificationService.Api.Options;

namespace NotificationService.Api.Services;

/// <summary>
/// MailKit SMTP sender. Connections are short-lived per message so a transient
/// SMTP outage surfaces as an exception and triggers MassTransit retry.
/// </summary>
public sealed class MailKitEmailSender : IEmailSender
{
    private readonly SmtpOptions _options;
    private readonly ILogger<MailKitEmailSender> _logger;

    public MailKitEmailSender(
        IOptions<SmtpOptions> options,
        ILogger<MailKitEmailSender> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<string?> SendAsync(
        EmailMessage message,
        CancellationToken cancellationToken)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(_options.FromName, _options.From));
        mime.To.Add(MailboxAddress.Parse(message.To));
        mime.Subject = message.Subject;

        mime.Body = new BodyBuilder
        {
            HtmlBody = message.HtmlBody,
            TextBody = message.TextBody
        }.ToMessageBody();

        using var client = new SmtpClient();

        var secureSocketOptions = _options.UseSsl
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTlsWhenAvailable;

        await client.ConnectAsync(
            _options.Host,
            _options.Port,
            secureSocketOptions,
            cancellationToken);

        if (!string.IsNullOrWhiteSpace(_options.Username))
        {
            await client.AuthenticateAsync(
                _options.Username,
                _options.Password,
                cancellationToken);
        }

        await client.SendAsync(
            new SmtpSendRequest(mime), cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);

        // The recipient address is PII and is intentionally not logged.
        _logger.LogInformation(
            "Sent notification email {MessageId}",
            mime.MessageId);

        return mime.MessageId;
    }
}
