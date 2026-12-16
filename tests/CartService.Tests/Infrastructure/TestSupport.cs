using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CartService.Api.Services;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CartService.Tests.Infrastructure;

public static class TestTokens
{
    public const string Secret =
        "integration-test-secret-that-is-at-least-32-characters";

    public static string Create(Guid userId, string role = "customer")
    {
        var claims = new[]
        {
            new Claim("user_id", userId.ToString()),
            new Claim("sub", userId.ToString()),
            new Claim("email", $"user-{userId:N}@example.com"),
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

public sealed record CartItemBody(
    Guid VariantId,
    Guid ProductId,
    string ProductName,
    string ProductSlug,
    string Sku,
    string? Size,
    string? Color,
    int Quantity,
    decimal UnitPrice,
    decimal PriceSnapshot,
    decimal Subtotal,
    bool Available,
    int Stock,
    bool PriceChanged,
    string? ThumbnailUrl);

public sealed record CartBody(
    List<CartItemBody> Items,
    decimal Total,
    int ItemCount);

public sealed record InternalCartItemBody(
    Guid VariantId,
    Guid ProductId,
    int Quantity,
    decimal UnitPrice,
    DateTimeOffset AddedAt);

public sealed record InternalCartBody(
    Guid UserId,
    List<InternalCartItemBody> Items,
    decimal Total,
    int ItemCount);

public sealed record ProblemBody(string? Title, int? Status, string? Detail);

public static class TestVariants
{
    public static VariantInfo Create(
        Guid variantId,
        Guid? productId = null,
        decimal price = 100m,
        int stock = 10,
        string status = "active",
        string name = "Runner",
        string slug = "runner",
        string sku = "RUN-1") =>
        new(
            variantId,
            productId ?? Guid.NewGuid(),
            name,
            slug,
            sku,
            "M",
            "black",
            price,
            stock,
            status,
            "https://cdn.example.com/product.png");
}
