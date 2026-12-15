using System.ComponentModel.DataAnnotations;
using Ecommerce.Contracts.Enums;

namespace OrderService.Api.Contracts;

public sealed class CreateOrderRequest
{
    [Required]
    public Guid? AddressId { get; set; }

    /// <summary>Stripe payment method reference; card data never reaches this service.</summary>
    [StringLength(120)]
    public string? PaymentMethodId { get; set; }

    [StringLength(40)]
    public string? CouponCode { get; set; }

    /// <summary>Optional body-level alternative to the <c>Idempotency-Key</c> header.</summary>
    [StringLength(120)]
    public string? IdempotencyKey { get; set; }
}

public sealed class UpdateOrderStatusRequest
{
    [Required]
    public OrderStatus? Status { get; set; }

    [StringLength(120)]
    public string? TrackingNumber { get; set; }

    [StringLength(60)]
    public string? Carrier { get; set; }

    [StringLength(300)]
    public string? Reason { get; set; }
}

public sealed record CreateOrderResponse(
    Guid OrderId,
    string Status,
    decimal Total,
    string PaymentStatus,
    string? PaymentIntentId,
    string? PaymentClientSecret);

public sealed record OrderListItemResponse(
    Guid OrderId,
    string Status,
    decimal Total,
    int ItemCount,
    DateTimeOffset CreatedAt);

public sealed record PagedOrdersResponse(
    IReadOnlyList<OrderListItemResponse> Items,
    int Total,
    int Page,
    int PerPage);

public sealed record PagedAdminOrdersResponse(
    IReadOnlyList<OrderListItemResponse> Items,
    int Total,
    int Page,
    int PerPage,
    decimal TotalRevenue);

public sealed record OrderItemResponse(
    Guid ProductId,
    Guid VariantId,
    string ProductName,
    string VariantLabel,
    string? Sku,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record OrderAddressResponse(
    Guid AddressId,
    string Label,
    string Street,
    string City,
    string State,
    string Zip,
    string Country);

public sealed record PaymentSummaryResponse(
    string? PaymentIntentId,
    string Status);

public sealed record OrderDetailResponse(
    Guid OrderId,
    string Status,
    decimal Subtotal,
    decimal Discount,
    decimal Total,
    string Currency,
    string? CouponCode,
    IReadOnlyList<OrderItemResponse> Items,
    OrderAddressResponse Address,
    PaymentSummaryResponse PaymentSummary,
    string? TrackingNumber,
    string? Carrier,
    string? CancelReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? PaidAt,
    DateTimeOffset? ShippedAt,
    DateTimeOffset? DeliveredAt,
    DateTimeOffset? CancelledAt);

public sealed record UnavailableItemResponse(
    Guid VariantId,
    int RequestedQuantity,
    int AvailableQuantity);

public sealed record StockUnavailableResponse(
    IReadOnlyList<UnavailableItemResponse> UnavailableItems);

public sealed record MessageResponse(string Message);
