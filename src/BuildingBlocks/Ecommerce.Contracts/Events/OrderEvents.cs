namespace Ecommerce.Contracts.Events;

/// <summary>
/// Immutable snapshot of a line item at the time an order was placed.
/// </summary>
public sealed record OrderItemContract(
    Guid ProductId,
    Guid VariantId,
    string ProductName,
    string VariantLabel,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);

/// <summary>
/// Published by the Order Service after the order row is persisted and stock has been reserved.
/// </summary>
public sealed record OrderCreated(
    Guid OrderId,
    Guid UserId,
    decimal Total,
    IReadOnlyList<OrderItemContract> Items,
    DateTimeOffset CreatedAt);

/// <summary>
/// Published when payment for an order has been confirmed.
/// </summary>
public sealed record OrderPaid(
    Guid OrderId,
    Guid UserId,
    decimal Total,
    string PaymentIntentId,
    DateTimeOffset PaidAt);

/// <summary>
/// Published when an order is handed to the carrier.
/// </summary>
public sealed record OrderShipped(
    Guid OrderId,
    Guid UserId,
    string TrackingNumber,
    string Carrier,
    DateTimeOffset ShippedAt);

/// <summary>
/// Published when delivery has been confirmed.
/// </summary>
public sealed record OrderDelivered(
    Guid OrderId,
    Guid UserId,
    DateTimeOffset DeliveredAt);

/// <summary>
/// Published when an order is cancelled, whether by the customer, admin, or compensation flow.
/// </summary>
public sealed record OrderCancelled(
    Guid OrderId,
    Guid UserId,
    string Reason,
    DateTimeOffset CancelledAt);
