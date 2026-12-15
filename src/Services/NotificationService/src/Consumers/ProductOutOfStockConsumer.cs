using Ecommerce.Contracts.Events;
using Ecommerce.ServiceDefaults.Observability;
using MassTransit;
using NotificationService.Api.Services;

namespace NotificationService.Api.Consumers;

public sealed class ProductOutOfStockConsumer : IConsumer<ProductOutOfStock>
{
    private readonly NotificationManager _notifications;
    private readonly ILogger<ProductOutOfStockConsumer> _logger;

    public ProductOutOfStockConsumer(
        NotificationManager notifications,
        ILogger<ProductOutOfStockConsumer> logger)
    {
        _notifications = notifications;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<ProductOutOfStock> context)
    {
        using var scope = context.BeginConsumerScope(_logger);

        await _notifications.HandleProductOutOfStockAsync(
            context.Message, context.MessageId?.ToString(), context.CancellationToken);

        _logger.LogInformation(
            "Consumed {EventType} for product {ProductId} variant {VariantId}",
            nameof(ProductOutOfStock),
            context.Message.ProductId,
            context.Message.VariantId);
    }
}
