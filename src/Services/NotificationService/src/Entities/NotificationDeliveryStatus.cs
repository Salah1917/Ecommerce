namespace NotificationService.Api.Entities;

/// <summary>
/// Lifecycle of an outbound notification. Failures are persisted before the
/// consumer rethrows so MassTransit can retry or dead-letter the message.
/// </summary>
public enum NotificationDeliveryStatus
{
    Pending,
    Sent,
    Failed,
    Skipped
}
