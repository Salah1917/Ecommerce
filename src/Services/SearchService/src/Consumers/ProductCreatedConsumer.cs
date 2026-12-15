using Ecommerce.Contracts.Events;
using MassTransit;
using SearchService.Api.Services;

namespace SearchService.Api.Consumers;

public sealed class ProductCreatedConsumer : IConsumer<ProductCreated>
{
    private readonly IProductSearchIndex _index;

    public ProductCreatedConsumer(IProductSearchIndex index)
    {
        _index = index;
    }

    public Task Consume(ConsumeContext<ProductCreated> context) =>
        _index.IndexAsync(
            ProductSearchDocumentFactory.FromCreated(context.Message),
            context.CancellationToken);
}
