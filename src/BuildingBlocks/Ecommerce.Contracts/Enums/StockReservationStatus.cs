namespace Ecommerce.Contracts.Enums;

/// <summary>
/// Lifecycle of a stock reservation held by the Product Service.
/// </summary>
public enum StockReservationStatus
{
    Reserved = 0,
    Committed = 1,
    Released = 2,
    Expired = 3
}
