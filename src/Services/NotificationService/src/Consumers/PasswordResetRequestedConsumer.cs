using Ecommerce.Contracts.Events;
using MassTransit;
using NotificationService.Api.Services;

namespace NotificationService.Api.Consumers;

public sealed class PasswordResetRequestedConsumer
    : IConsumer<PasswordResetRequested>
{
    private readonly NotificationManager _notifications;

    public PasswordResetRequestedConsumer(NotificationManager notifications)
    {
        _notifications = notifications;
    }

    public Task Consume(ConsumeContext<PasswordResetRequested> context) =>
        _notifications.HandlePasswordResetRequestedAsync(
            context.Message, context.MessageId?.ToString(), context.CancellationToken);
}
