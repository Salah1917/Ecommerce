using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace SearchService.Tests.Infrastructure;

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
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
    };
}

public sealed record SearchVariantBody(
    Guid VariantId,
    string Sku,
    string? Size,
    string? Color,
    decimal Price,
    int Stock);

public sealed record SearchProductBody(
    Guid ProductId,
    string Slug,
    string Name,
    string Description,
    Guid CategoryId,
    string CategorySlug,
    decimal Price,
    IReadOnlyList<string> Tags,
    IReadOnlyList<SearchVariantBody> Variants,
    double? Score);

public sealed record SearchFacetValueBody(string Value, long Count);

public sealed record SearchPriceRangeBody(
    string Key,
    decimal? From,
    decimal? To,
    long Count);

public sealed record SearchFacetsBody(
    IReadOnlyList<SearchFacetValueBody> Categories,
    IReadOnlyList<SearchPriceRangeBody> PriceRanges);

public sealed record SearchResponseBody(
    IReadOnlyList<SearchProductBody> Results,
    long Total,
    int Page,
    int PerPage,
    SearchFacetsBody Facets,
    IReadOnlyList<string> Suggestions);

public sealed record SuggestResponseBody(IReadOnlyList<string> Suggestions);

public sealed record ReindexResponseBody(string Index, long Documents, string Status);

public sealed record ProblemBody(string? Title, int? Status, string? Detail);
