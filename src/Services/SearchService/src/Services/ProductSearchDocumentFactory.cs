using Ecommerce.Contracts.Events;
using SearchService.Api.Models;

namespace SearchService.Api.Services;

/// <summary>
/// Maps integration events to index documents. ProductDeleted carries no version,
/// so the deletion timestamp is used to ignore stale delete events.
/// </summary>
public static class ProductSearchDocumentFactory
{
    public static ProductSearchDocument FromCreated(ProductCreated message) =>
        new()
        {
            ProductId = message.ProductId,
            Slug = message.Slug,
            Name = message.Name,
            Description = message.Description,
            CategoryId = message.CategoryId,
            CategorySlug = message.CategorySlug,
            Price = message.Price,
            Tags = message.Tags.ToList(),
            Variants = MapVariants(message.Variants),
            Version = 1,
            CreatedAt = message.CreatedAt,
            UpdatedAt = message.CreatedAt
        };

    public static ProductSearchDocument FromUpdated(ProductUpdated message) =>
        new()
        {
            ProductId = message.ProductId,
            Slug = message.Slug,
            Name = message.Name,
            Description = message.Description,
            CategoryId = message.CategoryId,
            CategorySlug = message.CategorySlug,
            Price = message.Price,
            Tags = message.Tags.ToList(),
            Variants = MapVariants(message.Variants),
            Version = message.Version,
            CreatedAt = message.UpdatedAt,
            UpdatedAt = message.UpdatedAt
        };

    private static List<SearchVariant> MapVariants(
        IReadOnlyList<ProductVariantContract> variants) =>
        variants
            .Select(variant => new SearchVariant
            {
                VariantId = variant.VariantId,
                Sku = variant.Sku,
                Size = variant.Size,
                Color = variant.Color,
                Price = variant.Price,
                Stock = variant.Stock
            })
            .ToList();
}
