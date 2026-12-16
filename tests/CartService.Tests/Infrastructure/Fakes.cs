using System.Collections.Concurrent;
using CartService.Api.Services;

namespace CartService.Tests.Infrastructure;

/// <summary>
/// In-memory cart store standing in for Redis so cart flows stay container-free.
/// </summary>
public sealed class InMemoryCartStore : ICartStore
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, CartLine>>
        _carts = new();

    public Task<IReadOnlyList<CartLine>> GetAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (!_carts.TryGetValue(userId, out var cart))
        {
            return Task.FromResult<IReadOnlyList<CartLine>>([]);
        }

        var lines = cart.Values
            .OrderBy(line => line.AddedAt)
            .ThenBy(line => line.VariantId)
            .ToList();

        return Task.FromResult<IReadOnlyList<CartLine>>(lines);
    }

    public Task SetAsync(
        Guid userId,
        CartLine line,
        CancellationToken cancellationToken)
    {
        var cart = _carts.GetOrAdd(userId, _ => new ConcurrentDictionary<Guid, CartLine>());
        cart[line.VariantId] = line;

        return Task.CompletedTask;
    }

    public Task RemoveAsync(
        Guid userId,
        Guid variantId,
        CancellationToken cancellationToken)
    {
        if (_carts.TryGetValue(userId, out var cart))
        {
            cart.TryRemove(variantId, out _);
        }

        return Task.CompletedTask;
    }

    public Task ClearAsync(Guid userId, CancellationToken cancellationToken)
    {
        _carts.TryRemove(userId, out _);

        return Task.CompletedTask;
    }
}

/// <summary>
/// Stub Product Service batch lookup. Tests seed variants and may simulate an outage.
/// </summary>
public sealed class FakeProductCatalogClient : IProductCatalogClient
{
    private readonly ConcurrentDictionary<Guid, VariantInfo> _variants = new();

    public bool Unavailable { get; set; }

    public int CallCount { get; private set; }

    public IReadOnlyCollection<Guid> LastRequestedIds { get; private set; } = [];

    public FakeProductCatalogClient Add(VariantInfo variant)
    {
        _variants[variant.VariantId] = variant;
        return this;
    }

    public void Update(Guid variantId, decimal? price = null, int? stock = null)
    {
        if (!_variants.TryGetValue(variantId, out var variant))
        {
            return;
        }

        _variants[variantId] = variant with
        {
            Price = price ?? variant.Price,
            Stock = stock ?? variant.Stock
        };
    }

    public void Remove(Guid variantId) => _variants.TryRemove(variantId, out _);

    public Task<IReadOnlyDictionary<Guid, VariantInfo>> GetVariantsAsync(
        IReadOnlyCollection<Guid> variantIds,
        CancellationToken cancellationToken)
    {
        CallCount++;
        LastRequestedIds = variantIds;

        if (Unavailable)
        {
            throw new ProductCatalogUnavailableException(
                "Simulated Product Service outage.");
        }

        var found = variantIds
            .Where(_variants.ContainsKey)
            .Select(id => _variants[id])
            .GroupBy(variant => variant.VariantId)
            .ToDictionary(group => group.Key, group => group.First());

        return Task.FromResult<IReadOnlyDictionary<Guid, VariantInfo>>(found);
    }
}
