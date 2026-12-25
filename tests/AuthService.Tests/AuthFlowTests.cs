using System.Net;
using AuthService.Api.Security;
using AuthService.Tests.Infrastructure;
using Ecommerce.Contracts.Enums;
using Ecommerce.Contracts.Events;
using Xunit;

namespace AuthService.Tests;

public sealed class AuthFlowTests : IClassFixture<AuthApiFactory>
{
    private readonly AuthApiFactory _factory;

    public AuthFlowTests(AuthApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Register_creates_pending_user_and_publishes_events()
    {
        var client = new AuthTestClient(_factory);
        var email = NewEmail();

        var response = await client.RegisterAsync(email, fullName: "Ada Lovelace");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.ReadAsync<RegisterBody>();
        Assert.NotNull(body);
        Assert.NotEqual(Guid.Empty, body!.UserId);
        Assert.Equal(email, body.Email);
        Assert.Equal("pending", body.Status);

        var registered = Assert.Single(
            client.Publisher.MessagesOf<UserRegistered>(), m => m.Email == email);
        Assert.Equal(body.UserId, registered.UserId);
        Assert.Equal("Ada Lovelace", registered.FullName);

        var otp = Assert.Single(
            client.Publisher.MessagesOf<OtpRequested>(), m => m.Email == email);
        Assert.Equal(6, otp.OtpCode.Length);
        Assert.True(otp.OtpCode.All(char.IsDigit));
        Assert.True(otp.ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(9));
    }

    [Fact]
    public async Task Register_rejects_duplicate_email_with_conflict()
    {
        var client = new AuthTestClient(_factory);
        var email = NewEmail();

        Assert.Equal(HttpStatusCode.Created, (await client.RegisterAsync(email)).StatusCode);

        var duplicate = await client.RegisterAsync(email);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var problem = await duplicate.ReadAsync<ProblemBody>();
        Assert.Equal("Email already registered", problem!.Detail);
    }

    [Fact]
    public async Task Register_rejects_weak_password_with_422()
    {
        var client = new AuthTestClient(_factory);

        var response = await client.RegisterAsync(NewEmail(), password: "weakpass");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Login_blocks_unverified_account()
    {
        var client = new AuthTestClient(_factory);
        var email = NewEmail();

        Assert.Equal(HttpStatusCode.Created, (await client.RegisterAsync(email)).StatusCode);

        var login = await client.LoginAsync(email);

        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        var problem = await login.ReadAsync<ProblemBody>();
        Assert.Equal("Account not verified", problem!.Detail);
    }

    [Fact]
    public async Task Login_locks_account_after_five_failed_attempts()
    {
        var (client, email) = await RegisterAndVerifyAsync();

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            var failed = await client.LoginAsync(email, password: "WrongPassword1!");
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        var locked = await client.LoginAsync(email, password: "WrongPassword1!");
        Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
        Assert.True(locked.Headers.RetryAfter is not null);

        var correctButLocked = await client.LoginAsync(email);
        Assert.Equal(HttpStatusCode.TooManyRequests, correctButLocked.StatusCode);
    }

    [Fact]
    public async Task Verify_otp_activates_account_and_login_succeeds()
    {
        var (client, email) = await RegisterAndVerifyAsync();

        var login = await client.LoginAsync(email);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var tokens = await login.ReadAsync<TokenBody>();
        Assert.NotNull(tokens);
        Assert.False(string.IsNullOrWhiteSpace(tokens!.AccessToken));
        Assert.Equal("Bearer", tokens.TokenType);
        Assert.True(tokens.ExpiresIn > 0);
        Assert.Equal("active", tokens.User!.Status);

        var refreshToken = login.RefreshTokenCookie();
        Assert.False(string.IsNullOrWhiteSpace(refreshToken));
        Assert.Contains("httponly", login.Headers.GetValues("Set-Cookie").First(), StringComparison.OrdinalIgnoreCase);

        var statusEvent = Assert.Single(
            client.Publisher.MessagesOf<UserStatusChanged>(), m => m.UserId == tokens.User.UserId);
        Assert.Equal(UserStatus.Active, statusEvent.Status);
    }

    [Fact]
    public async Task Refresh_rotates_tokens_and_revokes_family_on_reuse()
    {
        var (client, email) = await RegisterAndVerifyAsync();
        var login = await client.LoginAsync(email);
        var firstToken = login.RefreshTokenCookie();
        Assert.NotNull(firstToken);

        var refresh = await client.PostAsync("/api/auth/refresh", refreshToken: firstToken);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);

        var secondToken = refresh.RefreshTokenCookie();
        Assert.NotNull(secondToken);
        Assert.NotEqual(firstToken, secondToken);

        var replay = await client.PostAsync("/api/auth/refresh", refreshToken: firstToken);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);

        var familyRevoked = await client.PostAsync("/api/auth/refresh", refreshToken: secondToken);
        Assert.Equal(HttpStatusCode.Unauthorized, familyRevoked.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_refresh_token()
    {
        var (client, email) = await RegisterAndVerifyAsync();
        var login = await client.LoginAsync(email);
        var refreshToken = login.RefreshTokenCookie();

        var logout = await client.PostAsync("/api/auth/logout", refreshToken: refreshToken);
        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);

        var refresh = await client.PostAsync("/api/auth/refresh", refreshToken: refreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Password_reset_updates_password_and_revokes_sessions()
    {
        var (client, email) = await RegisterAndVerifyAsync();
        var login = await client.LoginAsync(email);
        var refreshToken = login.RefreshTokenCookie();

        var forgot = await client.PostAsync("/api/auth/forgot-password", new { email });
        Assert.Equal(HttpStatusCode.OK, forgot.StatusCode);

        var resetToken = client.LatestPasswordResetToken(email);

        var reset = await client.PostAsync(
            "/api/auth/reset-password",
            new { token = resetToken, new_password = "NewPassword1!" });
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);

        var refresh = await client.PostAsync("/api/auth/refresh", refreshToken: refreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);

        var oldPassword = await client.LoginAsync(email);
        Assert.Equal(HttpStatusCode.Unauthorized, oldPassword.StatusCode);

        var newPassword = await client.LoginAsync(email, password: "NewPassword1!");
        Assert.Equal(HttpStatusCode.OK, newPassword.StatusCode);

        var reuse = await client.PostAsync(
            "/api/auth/reset-password",
            new { token = resetToken, new_password = "AnotherPassword1!" });
        Assert.Equal(HttpStatusCode.BadRequest, reuse.StatusCode);

        var problem = await reuse.ReadAsync<ProblemBody>();
        Assert.Equal("Token invalid or expired", problem!.Detail);
    }

    [Fact]
    public async Task Forgot_password_does_not_reveal_missing_accounts()
    {
        var client = new AuthTestClient(_factory);

        var response = await client.PostAsync(
            "/api/auth/forgot-password", new { email = NewEmail() });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Resend_otp_is_limited_per_hour()
    {
        var client = new AuthTestClient(_factory);
        var email = NewEmail();
        Assert.Equal(HttpStatusCode.Created, (await client.RegisterAsync(email)).StatusCode);

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PostAsync("/api/auth/resend-otp", new { email })).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PostAsync("/api/auth/resend-otp", new { email })).StatusCode);

        var limited = await client.PostAsync("/api/auth/resend-otp", new { email });
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }

    [Fact]
    public async Task Internal_revoke_requires_api_key_and_revokes_tokens()
    {
        var (client, email) = await RegisterAndVerifyAsync();
        var login = await client.LoginAsync(email);
        var refreshToken = login.RefreshTokenCookie();
        var userId = (await login.ReadAsync<TokenBody>())!.User!.UserId;

        var anonymized = await client.PostAsync(
            $"/api/internal/auth/users/{userId}/revoke-tokens");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymized.StatusCode);

        var wrongKey = await client.PostAsync(
            $"/api/internal/auth/users/{userId}/revoke-tokens",
            internalApiKey: "wrong-key");
        Assert.Equal(HttpStatusCode.Unauthorized, wrongKey.StatusCode);

        var revoked = await client.PostAsync(
            $"/api/internal/auth/users/{userId}/revoke-tokens",
            internalApiKey: AuthTestClient.InternalApiKey);
        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);

        var body = await revoked.ReadAsync<RevokedBody>();
        Assert.True(body!.RevokedCount >= 1);

        var refresh = await client.PostAsync("/api/auth/refresh", refreshToken: refreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    private async Task<(AuthTestClient Client, string Email)> RegisterAndVerifyAsync()
    {
        var client = new AuthTestClient(_factory);
        var email = NewEmail();

        var register = await client.RegisterAsync(email);
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var verify = await client.VerifyAsync(email);
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);

        return (client, email);
    }

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";
}
