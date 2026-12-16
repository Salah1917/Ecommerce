namespace UserService.Api.Services;

/// <summary>
/// Calls the Auth Service internal endpoint that revokes every refresh token for a user.
/// </summary>
public interface IAuthTokenRevoker
{
    Task<int> RevokeAllAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed class AuthTokenRevoker : IAuthTokenRevoker
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<AuthTokenRevoker> _logger;

    public AuthTokenRevoker(HttpClient httpClient, ILogger<AuthTokenRevoker> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<int> RevokeAllAsync(Guid userId, CancellationToken cancellationToken)
    {
        using var response = await _httpClient.PostAsync(
            $"api/internal/auth/users/{userId}/revoke-tokens",
            content: null,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError(
                "Auth Service returned {StatusCode} while revoking tokens for {UserId}",
                (int)response.StatusCode,
                userId);

            throw new HttpRequestException(
                $"Failed to revoke tokens for user {userId}.",
                inner: null,
                response.StatusCode);
        }

        var payload = await response.Content.ReadAsStringAsync(cancellationToken);

        var revoked = 0;

        if (!string.IsNullOrWhiteSpace(payload))
        {
            using var document = System.Text.Json.JsonDocument.Parse(payload);

            revoked = document.RootElement.TryGetProperty("revoked_count", out var count)
                ? count.GetInt32()
                : 0;
        }

        _logger.LogInformation(
            "Revoked {Count} token(s) for user {UserId} via Auth Service",
            revoked,
            userId);

        return revoked;
    }
}
