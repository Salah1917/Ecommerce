namespace NotificationService.Api.Entities;

/// <summary>
/// Per-user delivery preferences. Transactional order, security, and payment
/// notifications ignore these values; only promotional mail is toggleable.
/// </summary>
public sealed class NotificationPreference
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    /// <summary>
    /// Last known email address, captured from identity events. Order events do
    /// not carry an address, so this acts as the notification address book.
    /// </summary>
    public string? RecipientEmail { get; set; }

    public bool EmailOrderUpdates { get; set; } = true;

    public bool EmailPromotions { get; set; } = true;

    public bool SmsAlerts { get; set; }

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
