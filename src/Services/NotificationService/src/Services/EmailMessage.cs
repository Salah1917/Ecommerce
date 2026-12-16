namespace NotificationService.Api.Services;

/// <summary>
/// One outbound email. Kept provider-agnostic so tests and local runs can swap
/// MailKit for a fake without touching templates or consumers.
/// </summary>
public sealed record EmailMessage(
    string To,
    string Subject,
    string HtmlBody,
    string TextBody);
