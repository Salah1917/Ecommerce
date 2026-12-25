using Ecommerce.Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NotificationService.Api.Data;
using NotificationService.Api.Entities;
using NotificationService.Api.Options;

namespace NotificationService.Api.Services;

/// <summary>
/// Central dispatch point for every notification. Persists an idempotency record
/// before contacting SMTP, honours promotional preferences, and records the final
/// delivery status so redelivered events are observable and safe.
/// </summary>
public sealed class NotificationManager
{
    private readonly NotificationDbContext _db;
    private readonly IEmailSender _sender;
    private readonly NotificationPreferencesManager _preferences;
    private readonly SmtpOptions _smtp;
    private readonly ILogger<NotificationManager> _logger;

    public NotificationManager(
        NotificationDbContext db,
        IEmailSender sender,
        NotificationPreferencesManager preferences,
        IOptions<SmtpOptions> smtp,
        ILogger<NotificationManager> logger)
    {
        _db = db;
        _sender = sender;
        _preferences = preferences;
        _smtp = smtp.Value;
        _logger = logger;
    }

    public async Task<bool> HandleUserRegisteredAsync(
        UserRegistered message,
        string? eventId,
        CancellationToken cancellationToken)
    {
        await _preferences.RememberEmailAsync(
            message.UserId, message.Email, cancellationToken);

        return await SendTransactionalAsync(
            "user_registered",
            message.UserId,
            message.Email,
            NotificationTemplates.Welcome(message),
            eventId ?? $"user_registered:{message.UserId:N}",
            cancellationToken);
    }

    public async Task<bool> HandleOtpRequestedAsync(
        OtpRequested message,
        string? eventId,
        CancellationToken cancellationToken)
    {
        await _preferences.RememberEmailAsync(
            message.UserId, message.Email, cancellationToken);

        return await SendTransactionalAsync(
            "otp_requested",
            message.UserId,
            message.Email,
            NotificationTemplates.Otp(message),
            // The fallback key must never embed the OTP code itself: it is
            // persisted and logged as the idempotency key.
            eventId ?? $"otp_requested:{message.UserId:N}:{message.ExpiresAt:O}",
            cancellationToken);
    }

    public async Task<bool> HandlePasswordResetRequestedAsync(
        PasswordResetRequested message,
        string? eventId,
        CancellationToken cancellationToken)
    {
        await _preferences.RememberEmailAsync(
            message.UserId, message.Email, cancellationToken);

        return await SendTransactionalAsync(
            "password_reset_requested",
            message.UserId,
            message.Email,
            NotificationTemplates.PasswordReset(message),
            // As above: never embed the reset token in an idempotency key.
            eventId ?? $"password_reset:{message.UserId:N}:{message.ExpiresAt:O}",
            cancellationToken);
    }

    public async Task<bool> HandleOrderPaidAsync(
        OrderPaid message,
        string? eventId,
        CancellationToken cancellationToken) =>
        await SendTransactionalAsync(
            "order_paid",
            message.UserId,
            await ResolveRecipientAsync(message.UserId, cancellationToken),
            NotificationTemplates.OrderPaid(message),
            eventId ?? $"order_paid:{message.OrderId:N}",
            cancellationToken);

    public async Task<bool> HandleOrderShippedAsync(
        OrderShipped message,
        string? eventId,
        CancellationToken cancellationToken) =>
        await SendTransactionalAsync(
            "order_shipped",
            message.UserId,
            await ResolveRecipientAsync(message.UserId, cancellationToken),
            NotificationTemplates.OrderShipped(message),
            eventId ?? $"order_shipped:{message.OrderId:N}:{message.TrackingNumber}",
            cancellationToken);

    public async Task<bool> HandleOrderCancelledAsync(
        OrderCancelled message,
        string? eventId,
        CancellationToken cancellationToken) =>
        await SendTransactionalAsync(
            "order_cancelled",
            message.UserId,
            await ResolveRecipientAsync(message.UserId, cancellationToken),
            NotificationTemplates.OrderCancelled(message),
            eventId ?? $"order_cancelled:{message.OrderId:N}:{message.CancelledAt:O}",
            cancellationToken);

    public async Task<bool> HandlePaymentFailedAsync(
        PaymentFailed message,
        string? eventId,
        CancellationToken cancellationToken) =>
        await SendTransactionalAsync(
            "payment_failed",
            null,
            await ResolveRecipientAsync(null, cancellationToken),
            NotificationTemplates.PaymentFailed(message),
            eventId ?? $"payment_failed:{message.PaymentId:N}",
            cancellationToken);

    public Task<bool> HandleProductOutOfStockAsync(
        ProductOutOfStock message,
        string? eventId,
        CancellationToken cancellationToken) =>
        SendTransactionalAsync(
            "product_out_of_stock",
            null,
            string.IsNullOrWhiteSpace(_smtp.OpsRecipient)
                ? "ops@ecommerce.local"
                : _smtp.OpsRecipient,
            NotificationTemplates.OutOfStock(message),
            eventId ?? $"product_out_of_stock:{message.VariantId:N}:{message.OccurredAt:O}",
            cancellationToken);

    /// <summary>
    /// Promotional mail path. Returns <c>false</c> and records a skipped delivery
    /// when the user has opted out of promotional email.
    /// </summary>
    public async Task<bool> SendPromotionalAsync(
        Guid userId,
        string recipient,
        NotificationContent content,
        string eventId,
        CancellationToken cancellationToken)
    {
        var preferences = await _preferences.GetAsync(userId, cancellationToken);

        return await DeliverAsync(
            notificationType: "promotion",
            userId,
            recipient,
            content,
            eventId,
            isPromotional: true,
            promotionalAllowed: preferences.EmailPromotions,
            cancellationToken);
    }

    private Task<bool> SendTransactionalAsync(
        string notificationType,
        Guid? userId,
        string recipient,
        NotificationContent content,
        string eventId,
        CancellationToken cancellationToken) =>
        DeliverAsync(
            notificationType,
            userId,
            recipient,
            content,
            eventId,
            isPromotional: false,
            promotionalAllowed: true,
            cancellationToken);

    private async Task<bool> DeliverAsync(
        string notificationType,
        Guid? userId,
        string recipient,
        NotificationContent content,
        string eventId,
        bool isPromotional,
        bool promotionalAllowed,
        CancellationToken cancellationToken)
    {
        var log = await _db.NotificationLogs
            .SingleOrDefaultAsync(item => item.EventId == eventId, cancellationToken);

        if (log is { Status: NotificationDeliveryStatus.Sent } or
            { Status: NotificationDeliveryStatus.Skipped })
        {
            _logger.LogInformation(
                "Skipping duplicate notification {EventId} ({Type})",
                eventId,
                notificationType);

            return false;
        }

        if (isPromotional && !promotionalAllowed)
        {
            log ??= NewLog(
                eventId, notificationType, userId, recipient, content, isPromotional);

            if (_db.Entry(log).State == EntityState.Detached)
            {
                _db.NotificationLogs.Add(log);
            }

            log.Status = NotificationDeliveryStatus.Skipped;
            log.Error = "email_promotions_disabled";
            log.SentAt = null;

            await _db.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Skipped promotional notification {EventId}: user opted out",
                eventId);

            return false;
        }

        if (log is null)
        {
            log = NewLog(
                eventId, notificationType, userId, recipient, content, isPromotional);

            _db.NotificationLogs.Add(log);
        }
        else
        {
            log.Status = NotificationDeliveryStatus.Pending;
            log.Error = null;
        }

        await _db.SaveChangesAsync(cancellationToken);

        try
        {
            var providerMessageId = await _sender.SendAsync(
                new EmailMessage(recipient, content.Subject, content.Html, content.Text),
                cancellationToken);

            log.Status = NotificationDeliveryStatus.Sent;
            log.ProviderMessageId = providerMessageId;
            log.SentAt = DateTimeOffset.UtcNow;
            log.Error = null;

            await _db.SaveChangesAsync(cancellationToken);

            // Recipient/subject are deliberately omitted: addresses are PII
            // and subjects can embed codes or personal data.
            _logger.LogInformation(
                "Sent {NotificationType} notification for user {UserId}",
                notificationType,
                userId);

            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            log.Status = NotificationDeliveryStatus.Failed;
            log.Error = Truncate(exception.Message, 2000);

            await _db.SaveChangesAsync(CancellationToken.None);

            _logger.LogError(
                exception,
                "Failed to send notification {EventId} ({Type})",
                eventId,
                notificationType);

            throw;
        }
    }

    private static NotificationLog NewLog(
        string eventId,
        string notificationType,
        Guid? userId,
        string recipient,
        NotificationContent content,
        bool isPromotional) =>
        new()
        {
            EventId = eventId,
            NotificationType = notificationType,
            UserId = userId,
            Recipient = recipient,
            Subject = content.Subject,
            IsPromotional = isPromotional,
            Status = NotificationDeliveryStatus.Pending,
            CreatedAt = DateTimeOffset.UtcNow
        };

    /// <summary>
    /// Order events do not carry an email address. Identity events populate the
    /// address book on <see cref="NotificationPreference"/>; when it is missing the
    /// operational fallback is used so the alert is still delivered.
    /// </summary>
    private async Task<string> ResolveRecipientAsync(
        Guid? userId,
        CancellationToken cancellationToken)
    {
        if (userId is { } id)
        {
            var known = await _preferences.FindEmailAsync(id, cancellationToken);

            if (!string.IsNullOrWhiteSpace(known))
            {
                return known;
            }
        }

        return string.IsNullOrWhiteSpace(_smtp.OpsRecipient)
            ? "orders@ecommerce.local"
            : _smtp.OpsRecipient;
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
