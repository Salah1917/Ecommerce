using System.ComponentModel.DataAnnotations;

namespace CartService.Api.Contracts;

public sealed class AddCartItemRequest
{
    [Required]
    public Guid ProductId { get; set; }

    [Required]
    public Guid VariantId { get; set; }

    [Range(1, 1000, ErrorMessage = "quantity must be between 1 and 1000.")]
    public int Quantity { get; set; }
}

public sealed class UpdateCartItemRequest
{
    [Range(0, 1000, ErrorMessage = "quantity must be between 0 and 1000.")]
    public int Quantity { get; set; }
}

public sealed record CartItemResponse(
    Guid VariantId,
    Guid ProductId,
    string ProductName,
    string ProductSlug,
    string Sku,
    string? Size,
    string? Color,
    int Quantity,
    decimal UnitPrice,
    decimal PriceSnapshot,
    decimal Subtotal,
    bool Available,
    int Stock,
    bool PriceChanged,
    string? ThumbnailUrl);

public sealed record CartResponse(
    IReadOnlyList<CartItemResponse> Items,
    decimal Total,
    int ItemCount);

public sealed record InternalCartItemResponse(
    Guid VariantId,
    Guid ProductId,
    int Quantity,
    decimal UnitPrice,
    DateTimeOffset AddedAt);

public sealed record InternalCartResponse(
    Guid UserId,
    IReadOnlyList<InternalCartItemResponse> Items,
    decimal Total,
    int ItemCount);

public sealed record MessageResponse(string Message);
