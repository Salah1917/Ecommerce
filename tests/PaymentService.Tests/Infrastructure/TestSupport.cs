using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace PaymentService.Tests.Infrastructure;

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

public sealed record InitiatePaymentBody(
    Guid PaymentId,
    string Status,
    string? PaymentIntentId,
    string? ClientSecret,
    decimal Amount,
    string Currency,
    string? Last4);

public sealed record RefundPaymentBody(
    Guid RefundId,
    string Status,
    decimal Amount,
    string Currency);

public sealed record WebhookBody(string Status);

public sealed record ProblemBody(string? Title, int? Status, string? Detail);
