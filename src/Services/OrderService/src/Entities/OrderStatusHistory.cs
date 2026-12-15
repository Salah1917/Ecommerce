using Ecommerce.Contracts.Enums;

namespace OrderService.Api.Entities;

/// <summary>
/// Audit trail entry for every order status transition, including admin actions.
/// </summary>
public sealed class OrderStatusHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OrderId { get; set; }

    public Order? Order { get; set; }

    public OrderStatus? FromStatus { get; set; }

    public OrderStatus ToStatus { get; set; }

    public Guid? AdminUserId { get; set; }

    public string? Reason { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
