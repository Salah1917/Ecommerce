using System.Collections.Concurrent;
using OrderService.Api.Clients;

namespace OrderService.Tests.Infrastructure;

/// <summary>
/// Cart checkout snapshot stand-in. Tests seed cart lines and may simulate an outage.
/// </summary>
public sealed class FakeCartClient : ICartClient
{
    private readonly List<CartLineSnapshot> _lines = new();

    public bool Unavailable { get; set; }

    public IReadOnlyList<CartLineSnapshot> Lines => _lines;

    public void SetLines(
        params (Guid VariantId, Guid ProductId, int Quantity, decimal UnitPrice)[] lines)
    {
        _lines.Clear();

        foreach (var line in lines)
        {
            _lines.Add(new CartLineSnapshot(
                line.VariantId,
                line.ProductId,
                line.Quantity,
                line.UnitPrice,
                DateTimeOffset.UtcNow));
        }
    }

    public Task<CartSnapshot> GetAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (Unavailable)
        {
            throw new ServiceUnavailableException("Simulated Cart Service outage.");
        }

        var items = _lines.ToList();

        return Task.FromResult(new CartSnapshot(
            items,
            Math.Round(
                items.Sum(line => line.UnitPrice * line.Quantity),
                2,
                MidpointRounding.AwayFromZero),
            items.Sum(line => line.Quantity)));
    }
}

public sealed class FakeAddressClient : IAddressClient
{
    private readonly Dictionary<(Guid UserId, Guid AddressId), AddressSnapshot> _addresses =
        new();

    public bool Unavailable { get; set; }

    public void Add(Guid userId, AddressSnapshot address) =>
        _addresses[(userId, address.Id)] = address;

    public Task<AddressSnapshot?> GetAsync(
        Guid userId,
        Guid addressId,
        CancellationToken cancellationToken)
    {
        if (Unavailable)
        {
            throw new ServiceUnavailableException("Simulated User Service outage.");
        }

        _addresses.TryGetValue((userId, addressId), out var address);

        return Task.FromResult(address);
    }
}

/// <summary>
/// Catalog and stock stand-in. Records every stock operation so compensation can be
/// asserted, and can be told to reject reservations.
/// </summary>
public sealed class FakeProductClient : IProductClient
{
    private readonly Dictionary<Guid, VariantSnapshot> _variants = new();

    public bool Unavailable { get; set; }

    public IReadOnlyList<UnavailableItemSnapshot>? ReserveConflict { get; set; }

    public ConcurrentBag<Guid> ReservedOrders { get; } = new();

    public ConcurrentBag<Guid> ReleasedOrders { get; } = new();

    public ConcurrentBag<Guid> CommittedOrders { get; } = new();

    public ConcurrentBag<Guid> RestockedOrders { get; } = new();

    public List<(Guid VariantId, int Quantity)> LastReservedItems { get; private set; } = [];

    public void AddVariant(VariantSnapshot variant) =>
        _variants[variant.VariantId] = variant;

    public Task<IReadOnlyDictionary<Guid, VariantSnapshot>> GetVariantsAsync(
        IReadOnlyCollection<Guid> variantIds,
        CancellationToken cancellationToken)
    {
        if (Unavailable)
        {
            throw new ServiceUnavailableException("Simulated Product Service outage.");
        }

        IReadOnlyDictionary<Guid, VariantSnapshot> found = variantIds
            .Where(_variants.ContainsKey)
            .Select(id => _variants[id])
            .GroupBy(variant => variant.VariantId)
            .ToDictionary(group => group.Key, group => group.First());

        return Task.FromResult(found);
    }

    public Task<StockReservationOutcome> ReserveAsync(
        Guid orderId,
        IReadOnlyList<(Guid VariantId, int Quantity)> items,
        CancellationToken cancellationToken)
    {
        if (Unavailable)
        {
            throw new ServiceUnavailableException("Simulated Product Service outage.");
        }

        if (ReserveConflict is not null)
        {
            return Task.FromResult(new StockReservationOutcome(
                false, null, ReserveConflict));
        }

        ReservedOrders.Add(orderId);
        LastReservedItems = items.ToList();

        return Task.FromResult(new StockReservationOutcome(
            true, Guid.NewGuid(), []));
    }

    public Task<bool> ReleaseAsync(
        Guid orderId,
        Guid reservationId,
        string reason,
        CancellationToken cancellationToken)
    {
        if (Unavailable)
        {
            throw new ServiceUnavailableException("Simulated Product Service outage.");
        }

        ReleasedOrders.Add(orderId);
        return Task.FromResult(true);
    }

    public Task<bool> CommitAsync(
        Guid orderId,
        Guid reservationId,
        CancellationToken cancellationToken)
    {
        if (Unavailable)
        {
            throw new ServiceUnavailableException("Simulated Product Service outage.");
        }

        CommittedOrders.Add(orderId);
        return Task.FromResult(true);
    }

    public Task<bool> RestockAsync(
        Guid orderId,
        Guid reservationId,
        CancellationToken cancellationToken)
    {
        if (Unavailable)
        {
            throw new ServiceUnavailableException("Simulated Product Service outage.");
        }

        RestockedOrders.Add(orderId);
        return Task.FromResult(true);
    }
}

/// <summary>
/// Payment stand-in. Tests choose the returned status (including <c>free</c>),
/// simulate an outage, and inspect refund requests.
/// </summary>
public sealed class FakePaymentClient : IPaymentClient
{
    public bool Unavailable { get; set; }

    public string Status { get; set; } = "pending";

    public string PaymentIntentId { get; set; } = "pi_integration";

    public string? ClientSecret { get; set; } = "cs_integration";

    public int InitiateCalls { get; private set; }

    public List<(string PaymentIntentId, decimal Amount, string Reason)> Refunds
        { get; } = new();

    public Task<PaymentInitiation> InitiateAsync(
        Guid orderId,
        decimal amount,
        string currency,
        Guid customerId,
        CancellationToken cancellationToken)
    {
        InitiateCalls++;

        if (Unavailable)
        {
            throw new ServiceUnavailableException("Simulated Payment Service outage.");
        }

        return Task.FromResult(new PaymentInitiation(
            Status, PaymentIntentId, ClientSecret));
    }

    public Task<bool> RefundAsync(
        string paymentIntentId,
        decimal amount,
        string reason,
        CancellationToken cancellationToken)
    {
        if (Unavailable)
        {
            throw new ServiceUnavailableException("Simulated Payment Service outage.");
        }

        Refunds.Add((paymentIntentId, amount, reason));
        return Task.FromResult(true);
    }
}
