using Ecommerce.Contracts.Enums;

namespace PaymentService.Api.Entities;

/// <summary>
/// One payment attempt for an order. Only Stripe's identifiers and a card
/// <see cref="Last4"/> are persisted; card numbers and CVVs never reach this service.
/// </summary>
public sealed class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OrderId { get; set; }

    public Guid UserId { get; set; }

    public decimal Amount { get; set; }

    public string Currency { get; set; } = "USD";

    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

    /// <summary><c>stripe</c> for card payments, <c>free</c> for zero-total orders.</summary>
    public string Provider { get; set; } = "stripe";

    public string? PaymentIntentId { get; set; }

    public string? ClientSecret { get; set; }

    public string? Last4 { get; set; }

    public string? FailureReason { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? SucceededAt { get; set; }

    public DateTimeOffset? FailedAt { get; set; }

    public ICollection<Refund> Refunds { get; set; } = new List<Refund>();
}
