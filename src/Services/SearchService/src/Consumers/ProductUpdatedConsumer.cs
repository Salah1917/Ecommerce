using Ecommerce.Contracts.Events;
using Ecommerce.ServiceDefaults.Observability;
using MassTransit;
using SearchService.Api.Services;

namespace SearchService.Api.Consumers;

public sealed class ProductUpdatedConsumer : IConsumer<ProductUpdated>
{
    private readonly IProductSearchIndex _index;
    private readonly ILogger<ProductUpdatedConsumer> _logger;

    public ProductUpdatedConsumer(
        IProductSearchIndex index,
        ILogger<ProductUpdatedConsumer> logger)
    {
        _index = index;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<ProductUpdated> context)
    {
        using var scope = context.BeginConsumerScope(_logger);

        await _index.IndexAsync(
            ProductSearchDocumentFactory.FromUpdated(context.Message),
            context.CancellationToken);

        _logger.LogInformation(
            "Consumed {EventType} for product {ProductId} (version {Version})",
            nameof(ProductUpdated),
            context.Message.ProductId,
            context.Message.Version);
    }
}
