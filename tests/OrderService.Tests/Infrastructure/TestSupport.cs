using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace OrderService.Tests.Infrastructure;

public static class TestTokens
{
    public const string Secret =
        "integration-test-secret-that-is-at-least-32-characters";

    public static string Create(
        Guid userId,
        string role = "customer",
        string? email = null)
    {
        var claims = new[]
        {
            new Claim("user_id", userId.ToString()),
            new Claim("sub", userId.ToString()),
            new Claim("email", email ?? $"user-{userId:N}@example.com"),
            new Claim("full_name", "Test User"),
            new Claim("role", role)
        };

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = "ecommerce-auth",
            Audience = "ecommerce-api",
            Expires = DateTime.UtcNow.AddMinutes(15),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret)),
                SecurityAlgorithms.HmacSha256)
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }
}

public static class TestJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
    };
}

public sealed record CreateOrderBody(
    Guid OrderId,
    string Status,
    decimal Total,
    string PaymentStatus,
    string? PaymentIntentId,
    string? PaymentClientSecret);

public sealed record OrderItemBody(
    Guid ProductId,
    Guid VariantId,
    string ProductName,
    string VariantLabel,
    string? Sku,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record OrderAddressBody(
    Guid AddressId,
    string Label,
    string Street,
    string City,
    string State,
    string Zip,
    string Country);

public sealed record PaymentSummaryBody(string? PaymentIntentId, string Status);

public sealed record OrderDetailBody(
    Guid OrderId,
    string Status,
    decimal Subtotal,
    decimal Discount,
    decimal Total,
    string Currency,
    string? CouponCode,
    List<OrderItemBody> Items,
    OrderAddressBody Address,
    PaymentSummaryBody PaymentSummary,
    string? TrackingNumber,
    string? Carrier,
    string? CancelReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? PaidAt,
    DateTimeOffset? ShippedAt,
    DateTimeOffset? DeliveredAt,
    DateTimeOffset? CancelledAt);

public sealed record OrderListItemBody(
    Guid OrderId,
    string Status,
    decimal Total,
    int ItemCount,
    DateTimeOffset CreatedAt);

public sealed record PagedOrdersBody(
    List<OrderListItemBody> Items,
    int Total,
    int Page,
    int PerPage);

public sealed record PagedAdminOrdersBody(
    List<OrderListItemBody> Items,
    int Total,
    int Page,
    int PerPage,
    decimal TotalRevenue);

public sealed record UnavailableItemBody(
    Guid VariantId,
    int RequestedQuantity,
    int AvailableQuantity);

public sealed record StockConflictBody(List<UnavailableItemBody> UnavailableItems);

public sealed record ProblemBody(string? Title, int? Status, string? Detail);
