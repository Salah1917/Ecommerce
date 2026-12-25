namespace Ecommerce.Contracts.Enums;

/// <summary>
/// Payment lifecycle status owned by the Payment Service.
/// </summary>
public enum PaymentStatus
{
    Pending = 0,
    Succeeded = 1,
    Failed = 2,
    PartiallyRefunded = 3,
    Refunded = 4
}
