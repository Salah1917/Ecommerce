namespace NotificationService.Api.Options;

/// <summary>
/// SMTP settings shared by the MailKit sender and operational alerts.
/// </summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = "localhost";

    public int Port { get; set; } = 1025;

    public string Username { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string From { get; set; } = "no-reply@ecommerce.local";

    public string FromName { get; set; } = "Ecommerce";

    public bool UseSsl { get; set; }

    /// <summary>Recipient for operational alerts such as out-of-stock notices.</summary>
    public string OpsRecipient { get; set; } = string.Empty;
}
