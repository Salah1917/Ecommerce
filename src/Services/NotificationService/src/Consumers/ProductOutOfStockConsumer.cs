using Ecommerce.Contracts.Events;
using MassTransit;
using NotificationService.Api.Services;

namespace NotificationService.Api.Consumers;

public sealed class ProductOutOfStockConsumer : IConsumer<ProductOutOfStock>
{
    private readonly NotificationManager _notifications;

    public ProductOutOfStockConsumer(NotificationManager notifications)
    {
        _notifications = notifications;
    }

    public Task Consume(ConsumeContext<ProductOutOfStock> context) =>
        _notifications.HandleProductOutOfStockAsync(
            context.Message, context.MessageId?.ToString(), context.CancellationToken);
}
