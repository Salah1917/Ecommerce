namespace Ecommerce.Contracts.Enums;

/// <summary>
/// Order lifecycle status owned by the Order Service.
/// </summary>
public enum OrderStatus
{
    PendingPayment = 0,
    Paid = 1,
    Shipped = 2,
    Delivered = 3,
    Cancelled = 4,
    Disputed = 5
}
