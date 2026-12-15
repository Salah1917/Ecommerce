using Ecommerce.Contracts.Events;
using MassTransit;
using SearchService.Api.Services;

namespace SearchService.Api.Consumers;

public sealed class ProductUpdatedConsumer : IConsumer<ProductUpdated>
{
    private readonly IProductSearchIndex _index;

    public ProductUpdatedConsumer(IProductSearchIndex index)
    {
        _index = index;
    }

    public Task Consume(ConsumeContext<ProductUpdated> context) =>
        _index.IndexAsync(
            ProductSearchDocumentFactory.FromUpdated(context.Message),
            context.CancellationToken);
}
