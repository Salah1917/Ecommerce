using CartService.Api.Contracts;

namespace CartService.Api.Services;

/// <summary>
/// Cart use cases. Every mutation and view revalidates price and stock against the
/// Product Service; the stored price snapshot is only used to flag price changes.
/// </summary>
public sealed class CartManager
{
    private const string UnavailableMessage =
        "Product service is temporarily unavailable. Please retry.";

    private static readonly CartResponse Empty = new([], 0m, 0);

    private readonly ICartStore _store;
    private readonly IProductCatalogClient _catalog;
    private readonly ILogger<CartManager> _logger;

    public CartManager(
        ICartStore store,
        IProductCatalogClient catalog,
        ILogger<CartManager> logger)
    {
        _store = store;
        _catalog = catalog;
        _logger = logger;
    }

    public async Task<ServiceResult<CartResponse>> GetAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var lines = await _store.GetAsync(userId, cancellationToken);

        if (lines.Count == 0)
        {
            return ServiceResult<CartResponse>.Ok(Empty);
        }

        var variants = await TryLoadVariantsAsync(lines, cancellationToken);

        return variants is null
            ? ServiceResult<CartResponse>.Fail(503, UnavailableMessage)
            : ServiceResult<CartResponse>.Ok(BuildResponse(lines, variants));
    }

    public async Task<ServiceResult<CartResponse>> AddAsync(
        Guid userId,
        AddCartItemRequest request,
        CancellationToken cancellationToken)
    {
        if (request.VariantId == Guid.Empty)
        {
            return ServiceResult<CartResponse>.Fail(422, "variant_id is required.");
        }

        if (request.Quantity is < 1 or > 1000)
        {
            return ServiceResult<CartResponse>.Fail(
                422, "quantity must be between 1 and 1000.");
        }

        var lines = await _store.GetAsync(userId, cancellationToken);
        var existing = lines.FirstOrDefault(line => line.VariantId == request.VariantId);

        var variants = await TryLoadVariantsAsync(
            lines
                .Select(line => line.VariantId)
                .Append(request.VariantId)
                .Distinct()
                .ToList(),
            cancellationToken);

        if (variants is null)
        {
            return ServiceResult<CartResponse>.Fail(503, UnavailableMessage);
        }

        if (!variants.TryGetValue(request.VariantId, out var variant))
        {
            return ServiceResult<CartResponse>.Fail(404, "Variant not found.");
        }

        if (!variant.IsActive)
        {
            return ServiceResult<CartResponse>.Fail(409, "Product is unavailable.");
        }

        var requestedTotal = (existing?.Quantity ?? 0) + request.Quantity;

        var rejection = ValidateStock(variant, requestedTotal);

        if (rejection is not null)
        {
            return ServiceResult<CartResponse>.Fail(409, rejection);
        }

        var line = new CartLine(
            variant.ProductId,
            variant.VariantId,
            requestedTotal,
            existing?.PriceSnapshot ?? variant.Price,
            existing?.AddedAt ?? DateTimeOffset.UtcNow);

        await _store.SetAsync(userId, line, cancellationToken);

        var updated = lines
            .Where(item => item.VariantId != line.VariantId)
            .Append(line)
            .OrderBy(item => item.AddedAt)
            .ThenBy(item => item.VariantId)
            .ToList();

        _logger.LogInformation(
            "Cart {UserId} now holds {Quantity} x variant {VariantId}",
            userId,
            line.Quantity,
            line.VariantId);

        return ServiceResult<CartResponse>.Ok(BuildResponse(updated, variants));
    }

    public async Task<ServiceResult<CartResponse>> UpdateAsync(
        Guid userId,
        Guid variantId,
        UpdateCartItemRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Quantity is < 0 or > 1000)
        {
            return ServiceResult<CartResponse>.Fail(
                422, "quantity must be between 0 and 1000.");
        }

        var lines = await _store.GetAsync(userId, cancellationToken);
        var existing = lines.FirstOrDefault(line => line.VariantId == variantId);

        if (existing is null)
        {
            return ServiceResult<CartResponse>.Fail(404, "Item is not in the cart.");
        }

        if (request.Quantity == 0)
        {
            await _store.RemoveAsync(userId, variantId, cancellationToken);

            return await GetAsync(userId, cancellationToken);
        }

        var variants = await TryLoadVariantsAsync(
            lines.Select(line => line.VariantId).ToList(), cancellationToken);

        if (variants is null)
        {
            return ServiceResult<CartResponse>.Fail(503, UnavailableMessage);
        }

        if (!variants.TryGetValue(variantId, out var variant) || !variant.IsActive)
        {
            return ServiceResult<CartResponse>.Fail(409, "Product is unavailable.");
        }

        var rejection = ValidateStock(variant, request.Quantity);

        if (rejection is not null)
        {
            return ServiceResult<CartResponse>.Fail(409, rejection);
        }

        var line = existing with { Quantity = request.Quantity };
        await _store.SetAsync(userId, line, cancellationToken);

        var updated = lines
            .Select(item => item.VariantId == variantId ? line : item)
            .ToList();

        return ServiceResult<CartResponse>.Ok(BuildResponse(updated, variants));
    }

    public async Task<ServiceResult<CartResponse>> RemoveAsync(
        Guid userId,
        Guid variantId,
        CancellationToken cancellationToken)
    {
        await _store.RemoveAsync(userId, variantId, cancellationToken);

        return await GetAsync(userId, cancellationToken);
    }

    public async Task<ServiceResult<CartResponse>> ClearAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await _store.ClearAsync(userId, cancellationToken);

        _logger.LogInformation("Cleared cart for user {UserId}", userId);

        return ServiceResult<CartResponse>.Ok(Empty);
    }

    /// <summary>
    /// Checkout snapshot for the Order Service: stored quantities and price
    /// snapshots only, no enrichment, so the cart can be read without the catalog.
    /// </summary>
    public async Task<InternalCartResponse> GetForCheckoutAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var lines = await _store.GetAsync(userId, cancellationToken);

        var items = lines
            .Select(line => new InternalCartItemResponse(
                line.VariantId,
                line.ProductId,
                line.Quantity,
                line.PriceSnapshot,
                line.AddedAt))
            .ToList();

        var total = items.Sum(item => item.UnitPrice * item.Quantity);

        return new InternalCartResponse(
            userId,
            items,
            Math.Round(total, 2, MidpointRounding.AwayFromZero),
            items.Sum(item => item.Quantity));
    }

    /// <summary>Cart-cleared events arrive after checkout, so drop Redis state.</summary>
    public async Task ClearForEventAsync(Guid userId, CancellationToken cancellationToken)
    {
        await _store.ClearAsync(userId, cancellationToken);

        _logger.LogInformation(
            "Cleared cart {UserId} after checkout", userId);
    }

    private async Task<IReadOnlyDictionary<Guid, VariantInfo>?> TryLoadVariantsAsync(
        IReadOnlyCollection<CartLine> lines,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _catalog.GetVariantsAsync(
                lines.Select(line => line.VariantId).ToList(),
                cancellationToken);
        }
        catch (ProductCatalogUnavailableException exception)
        {
            _logger.LogWarning(
                exception,
                "Cart revalidation failed for {Count} variants", lines.Count);

            return null;
        }
    }

    private async Task<IReadOnlyDictionary<Guid, VariantInfo>?> TryLoadVariantsAsync(
        IReadOnlyCollection<Guid> variantIds,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _catalog.GetVariantsAsync(variantIds, cancellationToken);
        }
        catch (ProductCatalogUnavailableException exception)
        {
            _logger.LogWarning(
                exception,
                "Cart revalidation failed for variant {VariantId}",
                string.Join(',', variantIds));

            return null;
        }
    }

    private static string? ValidateStock(VariantInfo variant, int quantity)
    {
        if (variant.Stock <= 0)
        {
            return "Product out of stock";
        }

        return quantity > variant.Stock
            ? $"Only {variant.Stock} units available"
            : null;
    }

    private static CartResponse BuildResponse(
        IReadOnlyList<CartLine> lines,
        IReadOnlyDictionary<Guid, VariantInfo> variants)
    {
        var items = new List<CartItemResponse>(lines.Count);

        foreach (var line in lines)
        {
            if (!variants.TryGetValue(line.VariantId, out var variant))
            {
                // The variant has been removed from the catalog. Keep the line so the
                // customer can see and delete it, but flag it as unavailable.
                items.Add(new CartItemResponse(
                    line.VariantId,
                    line.ProductId,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    null,
                    null,
                    line.Quantity,
                    line.PriceSnapshot,
                    line.PriceSnapshot,
                    Round(line.PriceSnapshot * line.Quantity),
                    false,
                    0,
                    false,
                    null));

                continue;
            }

            var available = variant.IsActive && variant.Stock >= line.Quantity;

            items.Add(new CartItemResponse(
                variant.VariantId,
                variant.ProductId,
                variant.ProductName,
                variant.ProductSlug,
                variant.Sku,
                variant.Size,
                variant.Color,
                line.Quantity,
                variant.Price,
                line.PriceSnapshot,
                Round(variant.Price * line.Quantity),
                available,
                variant.Stock,
                variant.Price != line.PriceSnapshot,
                variant.ThumbnailUrl));
        }

        return new CartResponse(
            items,
            Round(items.Sum(item => item.Subtotal)),
            items.Sum(item => item.Quantity));
    }

    private static decimal Round(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
