namespace ProductService.Api.Entities;

/// <summary>
/// One variant/quantity line in a stock reservation.
/// </summary>
public sealed class StockReservationItem
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ReservationId { get; set; }

    public StockReservation? Reservation { get; set; }

    public Guid VariantId { get; set; }

    public Guid ProductId { get; set; }

    public int Quantity { get; set; }

    public decimal UnitPrice { get; set; }
}
