namespace NotificationService.Api.Services;

/// <summary>
/// SMTP boundary. Implementations return the provider message id when available.
/// </summary>
public interface IEmailSender
{
    Task<string?> SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
