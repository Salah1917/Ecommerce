using Ecommerce.Contracts.Events;
using MassTransit;
using NotificationService.Api.Services;

namespace NotificationService.Api.Consumers;

public sealed class OrderPaidConsumer : IConsumer<OrderPaid>
{
    private readonly NotificationManager _notifications;

    public OrderPaidConsumer(NotificationManager notifications)
    {
        _notifications = notifications;
    }

    public Task Consume(ConsumeContext<OrderPaid> context) =>
        _notifications.HandleOrderPaidAsync(
            context.Message, context.MessageId?.ToString(), context.CancellationToken);
}
