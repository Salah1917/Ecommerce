using Ecommerce.Contracts.Events;
using Ecommerce.ServiceDefaults.Observability;
using MassTransit;
using SearchService.Api.Services;

namespace SearchService.Api.Consumers;

public sealed class ProductDeletedConsumer : IConsumer<ProductDeleted>
{
    private readonly IProductSearchIndex _index;
    private readonly ILogger<ProductDeletedConsumer> _logger;

    public ProductDeletedConsumer(
        IProductSearchIndex index,
        ILogger<ProductDeletedConsumer> logger)
    {
        _index = index;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<ProductDeleted> context)
    {
        using var scope = context.BeginConsumerScope(_logger);

        await _index.DeleteAsync(
            context.Message.ProductId,
            context.Message.DeletedAt,
            context.CancellationToken);

        _logger.LogInformation(
            "Consumed {EventType} for product {ProductId}",
            nameof(ProductDeleted),
            context.Message.ProductId);
    }
}
