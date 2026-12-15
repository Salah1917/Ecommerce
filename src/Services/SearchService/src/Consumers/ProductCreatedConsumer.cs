using Ecommerce.Contracts.Events;
using Ecommerce.ServiceDefaults.Observability;
using MassTransit;
using SearchService.Api.Services;

namespace SearchService.Api.Consumers;

public sealed class ProductCreatedConsumer : IConsumer<ProductCreated>
{
    private readonly IProductSearchIndex _index;
    private readonly ILogger<ProductCreatedConsumer> _logger;

    public ProductCreatedConsumer(
        IProductSearchIndex index,
        ILogger<ProductCreatedConsumer> logger)
    {
        _index = index;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<ProductCreated> context)
    {
        using var scope = context.BeginConsumerScope(_logger);

        await _index.IndexAsync(
            ProductSearchDocumentFactory.FromCreated(context.Message),
            context.CancellationToken);

        _logger.LogInformation(
            "Consumed {EventType} for product {ProductId}",
            nameof(ProductCreated),
            context.Message.ProductId);
    }
}
