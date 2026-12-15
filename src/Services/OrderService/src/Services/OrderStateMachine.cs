using Ecommerce.Contracts.Enums;

namespace OrderService.Api.Services;

/// <summary>
/// Explicit order lifecycle. Every status change must be checked here; direct
/// writes to <c>Order.Status</c> outside a transition are forbidden by convention.
/// </summary>
public static class OrderStateMachine
{
    private static readonly IReadOnlyDictionary<OrderStatus, OrderStatus[]> Allowed =
        new Dictionary<OrderStatus, OrderStatus[]>
        {
            [OrderStatus.PendingPayment] =
            [
                OrderStatus.Paid,
                OrderStatus.Cancelled,
                OrderStatus.Disputed
            ],
            [OrderStatus.Paid] =
            [
                OrderStatus.Shipped,
                OrderStatus.Cancelled,
                OrderStatus.Disputed
            ],
            [OrderStatus.Shipped] =
            [
                OrderStatus.Delivered,
                OrderStatus.Cancelled,
                OrderStatus.Disputed
            ],
            [OrderStatus.Delivered] = [OrderStatus.Disputed],
            [OrderStatus.Cancelled] = [OrderStatus.Disputed],
            [OrderStatus.Disputed] = []
        };

    public static bool CanTransition(OrderStatus from, OrderStatus to) =>
        Allowed.TryGetValue(from, out var targets) && targets.Contains(to);

    public static IReadOnlyCollection<OrderStatus> NextStates(OrderStatus from) =>
        Allowed.TryGetValue(from, out var targets) ? targets : [];

    /// <summary>Transitions an admin may perform via the status endpoint.</summary>
    public static bool IsAdminTransition(OrderStatus target) =>
        target is OrderStatus.Shipped
            or OrderStatus.Delivered
            or OrderStatus.Cancelled
            or OrderStatus.Disputed;
}
