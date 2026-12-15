using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using UserService.Api.Services;

namespace UserService.Tests.Infrastructure;

public sealed class FakeAuthTokenRevoker : IAuthTokenRevoker
{
    public ConcurrentBag<Guid> RevokedUsers { get; } = new();

    public bool Fail { get; set; }

    public Task<int> RevokeAllAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (Fail)
        {
            throw new HttpRequestException("Simulated Auth Service failure.");
        }

        RevokedUsers.Add(userId);
        return Task.FromResult(1);
    }
}

public static class TestTokens
{
    public const string Secret = "local-development-secret-change-me-at-least-32-characters";
    public const string Issuer = "ecommerce-auth";
    public const string Audience = "ecommerce-api";

    public static string Create(
        Guid userId,
        string role = "customer",
        string? email = null,
        string fullName = "Test User")
    {
        var claims = new[]
        {
            new Claim("user_id", userId.ToString()),
            new Claim("sub", userId.ToString()),
            new Claim("email", email ?? $"user-{userId:N}@example.com"),
            new Claim("full_name", fullName),
            new Claim("role", role)
        };

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = Issuer,
            Audience = Audience,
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
        DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower
    };
}

public sealed record ProfileBody(
    Guid Id,
    string Email,
    string FullName,
    string Role,
    string Status,
    string? Phone,
    string? AvatarUrl,
    List<AddressBody> Addresses,
    DateTimeOffset CreatedAt);

public sealed record AddressBody(
    Guid Id,
    string Label,
    string Street,
    string City,
    string State,
    string Zip,
    string Country,
    bool IsDefault,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record AdminUserBody(
    Guid Id,
    string Email,
    string FullName,
    string Role,
    string Status,
    string? Phone,
    string? AvatarUrl,
    DateTimeOffset CreatedAt);

public sealed record PagedBody(
    List<AdminUserBody> Items,
    int Total,
    int Page,
    int PerPage);

public sealed record ProblemBody(string? Title, int? Status, string? Detail);

public sealed record MessageBody(string Message);
