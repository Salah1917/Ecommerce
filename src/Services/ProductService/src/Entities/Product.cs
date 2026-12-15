using Ecommerce.Contracts.Enums;

namespace ProductService.Api.Entities;

/// <summary>
/// A sellable catalog product. Deletion is always soft (status <see cref="ProductStatus.Deleted"/>).
/// </summary>
public sealed class Product
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public Guid CategoryId { get; set; }

    public Category? Category { get; set; }

    public ProductStatus Status { get; set; } = ProductStatus.Draft;

    public decimal AvgRating { get; set; }

    public int ReviewCount { get; set; }

    public List<string> Tags { get; set; } = [];

    /// <summary>Optimistic version used by downstream indexers to ignore stale events.</summary>
    public int Version { get; set; } = 1;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? DeletedAt { get; set; }

    public ICollection<ProductVariant> Variants { get; set; } = new List<ProductVariant>();

    public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();
}
