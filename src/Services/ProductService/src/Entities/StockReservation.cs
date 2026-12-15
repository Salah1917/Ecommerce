using Ecommerce.Contracts.Enums;

namespace ProductService.Api.Entities;

/// <summary>
/// A time-limited hold on variant stock while an order awaits payment.
/// </summary>
public sealed class StockReservation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OrderId { get; set; }

    public StockReservationStatus Status { get; set; } = StockReservationStatus.Reserved;

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<StockReservationItem> Items { get; set; } =
        new List<StockReservationItem>();
}
