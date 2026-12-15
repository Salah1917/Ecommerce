namespace Ecommerce.Contracts.Commands;

/// <summary>
/// A single line item included in a stock reservation request.
/// </summary>
public sealed record StockRequestItem(
    Guid VariantId,
    int Quantity);

/// <summary>
/// Sent by the Order Service to the Product Service to atomically reserve stock.
/// </summary>
public sealed record ReserveStock(
    Guid OrderId,
    IReadOnlyList<StockRequestItem> Items,
    DateTimeOffset RequestedAt);

/// <summary>
/// Sent by the Order Service to undo a reservation after a failed payment or cancellation.
/// </summary>
public sealed record ReleaseStock(
    Guid OrderId,
    Guid ReservationId,
    string Reason);

/// <summary>
/// Sent by the Order Service to permanently consume a reservation after payment succeeds.
/// </summary>
public sealed record CommitStock(
    Guid OrderId,
    Guid ReservationId);
