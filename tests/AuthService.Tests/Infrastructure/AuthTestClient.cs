using System.Net.Http.Json;
using System.Text.Json;
using AuthService.Api.Security;
using AuthService.Tests.Infrastructure;
using Ecommerce.Contracts.Events;

namespace AuthService.Tests.Infrastructure;

public sealed class AuthTestClient
{
    public const string DefaultPassword = "Password1!";
    public const string InternalApiKey = "integration-test-internal-key";

    private readonly HttpClient _client;

    public AuthTestClient(AuthApiFactory factory)
    {
        _client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = false
        });

        Publisher = factory.Publisher;
    }

    public CapturingPublishEndpoint Publisher { get; }

    public Task<HttpResponseMessage> PostAsync(
        string url,
        object? body = null,
        string? refreshToken = null,
        string? internalApiKey = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: TestJson.Options);
        }

        if (refreshToken is not null)
        {
            request.Headers.Add("Cookie", $"{RefreshTokenCookie.Name}={refreshToken}");
        }

        if (internalApiKey is not null)
        {
            request.Headers.Add("X-Internal-Api-Key", internalApiKey);
        }

        return _client.SendAsync(request);
    }

    public Task<HttpResponseMessage> RegisterAsync(
        string email,
        string password = DefaultPassword,
        string fullName = "Test User") =>
        PostAsync("/api/auth/register", new { email, password, full_name = fullName });

    public Task<HttpResponseMessage> LoginAsync(
        string email,
        string password = DefaultPassword) =>
        PostAsync("/api/auth/login", new { email, password });

    public async Task<HttpResponseMessage> VerifyAsync(string email)
    {
        var otp = LatestOtp(email);
        return await PostAsync("/api/auth/verify-otp", new { email, otp_code = otp });
    }

    public string LatestOtp(string email) =>
        Publisher.MessagesOf<OtpRequested>()
            .Where(message => message.Email == email)
            .OrderByDescending(message => message.ExpiresAt)
            .First()
            .OtpCode;

    public string LatestPasswordResetToken(string email) =>
        Publisher.MessagesOf<PasswordResetRequested>()
            .Where(message => message.Email == email)
            .OrderByDescending(message => message.ExpiresAt)
            .First()
            .ResetToken;
}

public static class HttpResponseExtensions
{
    public static async Task<T?> ReadAsync<T>(this HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<T>(json, TestJson.Options);
    }

    public static string? RefreshTokenCookie(this HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            return null;
        }

        foreach (var header in values)
        {
            const string prefix = "refresh_token=";

            if (!header.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            var value = header[prefix.Length..].Split(';', 2)[0];
            return string.IsNullOrEmpty(value) ? null : value;
        }

        return null;
    }
}

public sealed record RegisterBody(Guid UserId, string Email, string Status);

public sealed record TokenBody(
    string AccessToken,
    string TokenType,
    int ExpiresIn,
    UserBody? User);

public sealed record UserBody(
    Guid UserId,
    string Email,
    string FullName,
    string Role,
    string Status);

public sealed record MessageBody(string Message);

public sealed record ProblemBody(string? Title, int? Status, string? Detail);

public sealed record RevokedBody(int RevokedCount);
