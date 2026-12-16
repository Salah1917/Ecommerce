namespace ProductService.Api.Entities;

/// <summary>
/// A concrete SKU with its own price and stock level.
/// </summary>
public sealed class ProductVariant
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ProductId { get; set; }

    public Product? Product { get; set; }

    public string Sku { get; set; } = string.Empty;

    public string? Size { get; set; }

    public string? Color { get; set; }

    public decimal Price { get; set; }

    public int Stock { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
