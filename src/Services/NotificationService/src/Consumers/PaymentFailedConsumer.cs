using Ecommerce.Contracts.Events;
using MassTransit;
using NotificationService.Api.Services;

namespace NotificationService.Api.Consumers;

public sealed class PaymentFailedConsumer : IConsumer<PaymentFailed>
{
    private readonly NotificationManager _notifications;

    public PaymentFailedConsumer(NotificationManager notifications)
    {
        _notifications = notifications;
    }

    public Task Consume(ConsumeContext<PaymentFailed> context) =>
        _notifications.HandlePaymentFailedAsync(
            context.Message, context.MessageId?.ToString(), context.CancellationToken);
}
