using Ecommerce.Contracts.Events;
using MassTransit;
using NotificationService.Api.Services;

namespace NotificationService.Api.Consumers;

public sealed class OrderShippedConsumer : IConsumer<OrderShipped>
{
    private readonly NotificationManager _notifications;

    public OrderShippedConsumer(NotificationManager notifications)
    {
        _notifications = notifications;
    }

    public Task Consume(ConsumeContext<OrderShipped> context) =>
        _notifications.HandleOrderShippedAsync(
            context.Message, context.MessageId?.ToString(), context.CancellationToken);
}
