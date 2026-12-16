using Ecommerce.Contracts.Enums;

namespace OrderService.Api.Entities;

/// <summary>
/// A customer order. Status changes only happen through <c>OrderStateMachine</c>.
/// Shipping address fields are a snapshot taken at checkout.
/// </summary>
public sealed class Order
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    public OrderStatus Status { get; set; } = OrderStatus.PendingPayment;

    public decimal Subtotal { get; set; }

    public decimal Discount { get; set; }

    public decimal Total { get; set; }

    public string Currency { get; set; } = "USD";

    public string? CouponCode { get; set; }

    public Guid? ReservationId { get; set; }

    public string? PaymentIntentId { get; set; }

    public string? TrackingNumber { get; set; }

    public string? Carrier { get; set; }

    public string? CancelReason { get; set; }

    public Guid AddressId { get; set; }

    public string AddressLabel { get; set; } = string.Empty;

    public string Street { get; set; } = string.Empty;

    public string City { get; set; } = string.Empty;

    public string State { get; set; } = string.Empty;

    public string Zip { get; set; } = string.Empty;

    public string Country { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? PaidAt { get; set; }

    public DateTimeOffset? ShippedAt { get; set; }

    public DateTimeOffset? DeliveredAt { get; set; }

    public DateTimeOffset? CancelledAt { get; set; }

    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();

    public ICollection<OrderStatusHistory> StatusHistory { get; set; } =
        new List<OrderStatusHistory>();
}
