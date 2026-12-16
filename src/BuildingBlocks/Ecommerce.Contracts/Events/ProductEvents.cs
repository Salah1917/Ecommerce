namespace Ecommerce.Contracts.Events;

/// <summary>
/// Minimal variant projection carried by product integration events.
/// </summary>
public sealed record ProductVariantContract(
    Guid VariantId,
    string Sku,
    string? Size,
    string? Color,
    decimal Price,
    int Stock);

/// <summary>
/// Published by the Product Service when a product becomes visible to the storefront.
/// Consumed by the Search Service to index the product.
/// </summary>
public sealed record ProductCreated(
    Guid ProductId,
    string Slug,
    string Name,
    string Description,
    Guid CategoryId,
    string CategorySlug,
    decimal Price,
    IReadOnlyList<string> Tags,
    IReadOnlyList<ProductVariantContract> Variants,
    DateTimeOffset CreatedAt);

/// <summary>
/// Published by the Product Service when a catalog-visible product changes.
/// </summary>
public sealed record ProductUpdated(
    Guid ProductId,
    string Slug,
    string Name,
    string Description,
    Guid CategoryId,
    string CategorySlug,
    decimal Price,
    IReadOnlyList<string> Tags,
    IReadOnlyList<ProductVariantContract> Variants,
    DateTimeOffset UpdatedAt,
    int Version);

/// <summary>
/// Published by the Product Service when a product is soft-deleted.
/// </summary>
public sealed record ProductDeleted(
    Guid ProductId,
    DateTimeOffset DeletedAt);

/// <summary>
/// Published by the Product Service when a variant stock level reaches zero.
/// </summary>
public sealed record ProductOutOfStock(
    Guid ProductId,
    Guid VariantId,
    string ProductName,
    DateTimeOffset OccurredAt);

/// <summary>
/// Published when stock has been reserved for an order.
/// </summary>
public sealed record StockReserved(
    Guid OrderId,
    Guid ReservationId,
    DateTimeOffset ExpiresAt);

/// <summary>
/// Published when one or more requested items could not be reserved.
/// </summary>
public sealed record StockReservationFailed(
    Guid OrderId,
    IReadOnlyList<UnavailableItem> UnavailableItems);

/// <summary>
/// Details about an item that could not be reserved.
/// </summary>
public sealed record UnavailableItem(
    Guid VariantId,
    int RequestedQuantity,
    int AvailableQuantity);
