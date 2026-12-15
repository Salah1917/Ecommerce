namespace PaymentService.Api.Entities;

public enum RefundStatus
{
    Pending = 0,
    Succeeded = 1,
    Failed = 2
}

/// <summary>
/// A full or partial refund. Completion is confirmed asynchronously by the
/// <c>charge.refunded</c> webhook, so records start in <see cref="RefundStatus.Pending"/>.
/// </summary>
public sealed class Refund
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid PaymentId { get; set; }

    public Payment? Payment { get; set; }

    public string? ProviderRefundId { get; set; }

    public decimal Amount { get; set; }

    public string Currency { get; set; } = "USD";

    public string? Reason { get; set; }

    public RefundStatus Status { get; set; } = RefundStatus.Pending;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? CompletedAt { get; set; }
}
