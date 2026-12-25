namespace OrderService.Api.Entities;

/// <summary>
/// Saga/compensation bookkeeping for the checkout flow. The order is created in
/// <see cref="OrderSagaStatus.AwaitingPayment"/> with a deadline; payment consumers
/// complete or fail it, while the timeout sweeper expires abandoned checkouts.
/// </summary>
public sealed class OrderSagaState
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OrderId { get; set; }

    public Order? Order { get; set; }

    public OrderSagaStatus State { get; set; } = OrderSagaStatus.AwaitingPayment;

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? CompletedAt { get; set; }

    public string? FailureReason { get; set; }
}

public enum OrderSagaStatus
{
    AwaitingPayment = 0,
    Completed = 1,
    Failed = 2,
    Expired = 3
}
