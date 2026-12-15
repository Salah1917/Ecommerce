using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ProductService.Tests.Infrastructure;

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

public sealed record ProductListBody(
    List<ProductListItemBody> Items,
    int Total,
    int Page,
    int PerPage);

public sealed record ProductListItemBody(
    Guid Id,
    string Name,
    string Slug,
    decimal Price,
    string? ThumbnailUrl,
    decimal AvgRating,
    string StockStatus,
    string CategorySlug);

public sealed record VariantBody(
    Guid Id,
    string Sku,
    string? Size,
    string? Color,
    decimal Price,
    int Stock);

public sealed record CategorySummaryBody(Guid Id, string Name, string Slug);

public sealed record ProductDetailBody(
    Guid Id,
    string Name,
    string Slug,
    string Description,
    decimal Price,
    string Status,
    CategorySummaryBody Category,
    List<VariantBody> Variants,
    List<string> Images,
    List<string> Tags,
    decimal AvgRating,
    int ReviewCount,
    int Stock,
    string? ThumbnailUrl,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record CategoryTreeBody(
    Guid Id,
    string Name,
    string Slug,
    List<CategoryTreeBody> Children);

public sealed record CategoryBody(
    Guid Id,
    string Name,
    string Slug,
    Guid? ParentId,
    int SortOrder,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record StockReservationBody(
    Guid ReservationId,
    Guid OrderId,
    string Status,
    DateTimeOffset ExpiresAt);

public sealed record UnavailableItemBody(
    Guid VariantId,
    int RequestedQuantity,
    int AvailableQuantity);

public sealed record StockConflictBody(List<UnavailableItemBody> UnavailableItems);

public sealed record VariantLookupBody(
    Guid VariantId,
    Guid ProductId,
    string ProductName,
    string ProductSlug,
    string Sku,
    string? Size,
    string? Color,
    decimal Price,
    int Stock,
    string ProductStatus,
    string? ThumbnailUrl);

public sealed record ProblemBody(string? Title, int? Status, string? Detail);

public sealed record MessageBody(string Message);
