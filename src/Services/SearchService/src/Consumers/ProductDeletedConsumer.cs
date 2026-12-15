using Ecommerce.Contracts.Events;
using MassTransit;
using SearchService.Api.Services;

namespace SearchService.Api.Consumers;

public sealed class ProductDeletedConsumer : IConsumer<ProductDeleted>
{
    private readonly IProductSearchIndex _index;

    public ProductDeletedConsumer(IProductSearchIndex index)
    {
        _index = index;
    }

    public Task Consume(ConsumeContext<ProductDeleted> context) =>
        _index.DeleteAsync(
            context.Message.ProductId,
            context.Message.DeletedAt,
            context.CancellationToken);
}
