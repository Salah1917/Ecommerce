using Ecommerce.Contracts.Events;
using Ecommerce.ServiceDefaults.Observability;
using MassTransit;
using NotificationService.Api.Services;

namespace NotificationService.Api.Consumers;

public sealed class PasswordResetRequestedConsumer
    : IConsumer<PasswordResetRequested>
{
    private readonly NotificationManager _notifications;
    private readonly ILogger<PasswordResetRequestedConsumer> _logger;

    public PasswordResetRequestedConsumer(
        NotificationManager notifications,
        ILogger<PasswordResetRequestedConsumer> logger)
    {
        _notifications = notifications;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<PasswordResetRequested> context)
    {
        using var scope = context.BeginConsumerScope(_logger);

        // The reset token and email address in the payload are never logged.
        await _notifications.HandlePasswordResetRequestedAsync(
            context.Message, context.MessageId?.ToString(), context.CancellationToken);

        _logger.LogInformation(
            "Consumed {EventType} for user {UserId}",
            nameof(PasswordResetRequested),
            context.Message.UserId);
    }
}
