namespace NotificationService.Api.Entities;

/// <summary>
/// Delivery record for one integration event. <see cref="EventId"/> is unique so
/// redelivered messages never send the same email twice.
/// </summary>
public sealed class NotificationLog
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Stable idempotency key, normally the MassTransit message id.</summary>
    public string EventId { get; set; } = string.Empty;

    /// <summary>Template key, for example <c>order_paid</c>.</summary>
    public string NotificationType { get; set; } = string.Empty;

    public Guid? UserId { get; set; }

    public string Recipient { get; set; } = string.Empty;

    public string Subject { get; set; } = string.Empty;

    public string Channel { get; set; } = "email";

    public bool IsPromotional { get; set; }

    public NotificationDeliveryStatus Status { get; set; } =
        NotificationDeliveryStatus.Pending;

    public string? ProviderMessageId { get; set; }

    public string? Error { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? SentAt { get; set; }
}
