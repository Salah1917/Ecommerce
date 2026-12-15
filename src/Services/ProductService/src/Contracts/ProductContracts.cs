using System.ComponentModel.DataAnnotations;

namespace ProductService.Api.Contracts;

public sealed class VariantRequest
{
    [StringLength(80)]
    public string? Sku { get; set; }

    [StringLength(40)]
    public string? Size { get; set; }

    [StringLength(40)]
    public string? Color { get; set; }

    [Range(0.01, 1_000_000, ErrorMessage = "Price must be a positive number.")]
    public decimal? Price { get; set; }

    [Range(0, 1_000_000)]
    public int Stock { get; set; }
}

public sealed class ProductWriteRequest : IValidatableObject
{
    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [StringLength(4000)]
    public string? Description { get; set; }

    [Range(0.01, 1_000_000, ErrorMessage = "Price must be a positive number.")]
    public decimal Price { get; set; }

    [Required]
    public Guid? CategoryId { get; set; }

    public List<VariantRequest> Variants { get; set; } = [];

    public List<string> Images { get; set; } = [];

    public List<string> Tags { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CategoryId is null || CategoryId == Guid.Empty)
        {
            yield return new ValidationResult(
                "category_id is required.",
                [nameof(CategoryId)]);
        }

        if (Variants.Count == 0)
        {
            yield return new ValidationResult(
                "At least one variant is required.",
                [nameof(Variants)]);
        }

        if (Variants.Count > 50)
        {
            yield return new ValidationResult(
                "A product may have at most 50 variants.",
                [nameof(Variants)]);
        }

        if (Images.Count > 20)
        {
            yield return new ValidationResult(
                "A product may have at most 20 images.",
                [nameof(Images)]);
        }

        for (var index = 0; index < Images.Count; index++)
        {
            if (!TryValidateImageUrl(Images[index]))
            {
                yield return new ValidationResult(
                    "images must contain absolute http or https URLs.",
                    [nameof(Images)]);
                break;
            }
        }

        if (Tags.Count > 20)
        {
            yield return new ValidationResult(
                "A product may have at most 20 tags.",
                [nameof(Tags)]);
        }

        foreach (var tag in Tags)
        {
            if (string.IsNullOrWhiteSpace(tag) || tag.Length > 40)
            {
                yield return new ValidationResult(
                    "Tags must be between 1 and 40 characters.",
                    [nameof(Tags)]);
                break;
            }
        }
    }

    private static bool TryValidateImageUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}

public sealed class CategoryWriteRequest
{
    [Required]
    [StringLength(120, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [StringLength(140)]
    [RegularExpression(
        "^[a-z0-9]+(?:-[a-z0-9]+)*$",
        ErrorMessage = "slug must be lowercase kebab-case.")]
    public string? Slug { get; set; }

    public Guid? ParentId { get; set; }

    [Range(0, 10_000)]
    public int SortOrder { get; set; }
}

public sealed class StockLineRequest
{
    [Required]
    public Guid VariantId { get; set; }

    [Range(1, 1_000)]
    public int Quantity { get; set; }
}

public sealed class StockReserveRequest
{
    [Required]
    public Guid OrderId { get; set; }

    public List<StockLineRequest> Items { get; set; } = [];
}

public sealed class StockReleaseRequest
{
    [Required]
    public Guid OrderId { get; set; }

    [Required]
    public Guid ReservationId { get; set; }

    [StringLength(200)]
    public string? Reason { get; set; }
}

public sealed class StockCommitRequest
{
    [Required]
    public Guid OrderId { get; set; }

    [Required]
    public Guid ReservationId { get; set; }
}

public sealed class StockRestockRequest
{
    [Required]
    public Guid OrderId { get; set; }

    [Required]
    public Guid ReservationId { get; set; }
}

public sealed record ProductListItemResponse(
    Guid Id,
    string Name,
    string Slug,
    decimal Price,
    string? ThumbnailUrl,
    decimal AvgRating,
    string StockStatus,
    string CategorySlug);

public sealed record PagedProductsResponse(
    IReadOnlyList<ProductListItemResponse> Items,
    int Total,
    int Page,
    int PerPage);

public sealed record VariantResponse(
    Guid Id,
    string Sku,
    string? Size,
    string? Color,
    decimal Price,
    int Stock);

public sealed record CategorySummaryResponse(
    Guid Id,
    string Name,
    string Slug);

public sealed record ProductDetailResponse(
    Guid Id,
    string Name,
    string Slug,
    string Description,
    decimal Price,
    string Status,
    CategorySummaryResponse Category,
    IReadOnlyList<VariantResponse> Variants,
    IReadOnlyList<string> Images,
    IReadOnlyList<string> Tags,
    decimal AvgRating,
    int ReviewCount,
    int Stock,
    string? ThumbnailUrl,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record CategoryTreeNodeResponse(
    Guid Id,
    string Name,
    string Slug,
    IReadOnlyList<CategoryTreeNodeResponse> Children);

public sealed record CategoryResponse(
    Guid Id,
    string Name,
    string Slug,
    Guid? ParentId,
    int SortOrder,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record StockReservationResponse(
    Guid ReservationId,
    Guid OrderId,
    string Status,
    DateTimeOffset ExpiresAt);

public sealed record UnavailableItemResponse(
    Guid VariantId,
    int RequestedQuantity,
    int AvailableQuantity);

public sealed record StockConflictResponse(
    IReadOnlyList<UnavailableItemResponse> UnavailableItems);

public sealed record VariantLookupResponse(
    Guid VariantId,
    Guid ProductId,
    string ProductName,
    string ProductSlug,
    string Sku,
    string? Size,
    string? Color,
    decimal Price,
    int Stock,
    string ProductStatus,
    string? ThumbnailUrl);

public sealed record MessageResponse(string Message);
