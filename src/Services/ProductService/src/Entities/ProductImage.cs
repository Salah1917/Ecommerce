namespace ProductService.Api.Entities;

/// <summary>
/// A product image hosted by the Media Service.
/// </summary>
public sealed class ProductImage
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ProductId { get; set; }

    public Product? Product { get; set; }

    public string Url { get; set; } = string.Empty;

    public string? AltText { get; set; }

    public int SortOrder { get; set; }
}
