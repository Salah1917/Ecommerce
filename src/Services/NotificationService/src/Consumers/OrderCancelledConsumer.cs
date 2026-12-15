using Ecommerce.Contracts.Events;
using MassTransit;
using NotificationService.Api.Services;

namespace NotificationService.Api.Consumers;

public sealed class OrderCancelledConsumer : IConsumer<OrderCancelled>
{
    private readonly NotificationManager _notifications;

    public OrderCancelledConsumer(NotificationManager notifications)
    {
        _notifications = notifications;
    }

    public Task Consume(ConsumeContext<OrderCancelled> context) =>
        _notifications.HandleOrderCancelledAsync(
            context.Message, context.MessageId?.ToString(), context.CancellationToken);
}
