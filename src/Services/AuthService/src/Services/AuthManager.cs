using AuthService.Api.Contracts;
using AuthService.Api.Data;
using AuthService.Api.Entities;
using AuthService.Api.Security;
using Ecommerce.Contracts.Enums;
using Ecommerce.Contracts.Events;
using Ecommerce.ServiceDefaults.Options;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AuthService.Api.Services;

/// <summary>
/// Result of an auth operation, mapped to an HTTP response by the controller.
/// </summary>
public sealed record AuthResult<T>(
    bool Succeeded,
    int StatusCode,
    T? Value,
    string? Error,
    TimeSpan? RetryAfter)
{
    public static AuthResult<T> Ok(int statusCode, T value) =>
        new(true, statusCode, value, null, null);

    public static AuthResult<T> Fail(int statusCode, string error, TimeSpan? retryAfter = null) =>
        new(false, statusCode, default, error, retryAfter);
}

public sealed record LoginResult(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    UserSummary User);

public sealed record RefreshResult(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt);

/// <summary>
/// Owns registration, login, refresh-token rotation, OTP verification, and
/// password reset. Publishes integration events through the MassTransit outbox.
/// </summary>
public sealed class AuthManager
{
    public const int BcryptWorkFactor = 12;
    public const int MaxFailedLoginAttempts = 5;
    public const int MaxOtpAttempts = 5;
    public const int MaxOtpSendsPerHour = 3;

    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan OtpLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan PasswordResetLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan OtpResendWindow = TimeSpan.FromHours(1);

    // Verified against unknown emails so timing does not reveal account existence.
    private static readonly string DummyPasswordHash =
        BCrypt.Net.BCrypt.HashPassword("timing-equalizer-not-a-real-password", BcryptWorkFactor);

    private readonly AuthDbContext _db;
    private readonly IPublishEndpoint _publisher;
    private readonly TokenHasher _hasher;
    private readonly AccessTokenService _accessTokens;
    private readonly JwtOptions _jwtOptions;
    private readonly ILogger<AuthManager> _logger;

    public AuthManager(
        AuthDbContext db,
        IPublishEndpoint publisher,
        TokenHasher hasher,
        AccessTokenService accessTokens,
        IOptions<JwtOptions> jwtOptions,
        ILogger<AuthManager> logger)
    {
        _db = db;
        _publisher = publisher;
        _hasher = hasher;
        _accessTokens = accessTokens;
        _jwtOptions = jwtOptions.Value;
        _logger = logger;
    }

    public async Task<AuthResult<RegisterResponse>> RegisterAsync(
        RegisterRequest request,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);

        if (await _db.Users.AnyAsync(user => user.Email == email, cancellationToken))
        {
            return AuthResult<RegisterResponse>.Fail(409, "Email already registered");
        }

        var now = DateTimeOffset.UtcNow;
        var user = new UserIdentity
        {
            Email = email,
            FullName = request.FullName.Trim(),
            PasswordHash = HashPassword(request.Password),
            Role = "customer",
            Status = UserStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Users.Add(user);

        var otp = IssueOtp(user.Id, now);
        _db.OtpCodes.Add(otp.Entity);

        await _publisher.Publish(
            new UserRegistered(user.Id, user.Email, user.FullName, now),
            cancellationToken);

        await _publisher.Publish(
            new OtpRequested(user.Id, user.Email, otp.RawCode, otp.ExpiresAt),
            cancellationToken);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            if (await _db.Users.AsNoTracking().AnyAsync(u => u.Email == email, cancellationToken))
            {
                return AuthResult<RegisterResponse>.Fail(409, "Email already registered");
            }

            throw;
        }

        _logger.LogInformation(
            "Registered identity {UserId} from {IpAddress}",
            user.Id,
            ipAddress ?? "unknown");

        return AuthResult<RegisterResponse>.Ok(
            201,
            new RegisterResponse(user.Id, user.Email, FormatStatus(user.Status)));
    }

    public async Task<AuthResult<LoginResult>> LoginAsync(
        LoginRequest request,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var email = NormalizeEmail(request.Email);
        var user = await _db.Users.SingleOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (user is null)
        {
            BCrypt.Net.BCrypt.Verify(request.Password, DummyPasswordHash);
            RecordAttempt(
                null, email, ipAddress, userAgent, LoginOutcomes.InvalidCredentials, cancellationToken);

            return AuthResult<LoginResult>.Fail(401, "Invalid email or password");
        }

        if (user.LockoutUntil is { } lockoutUntil && lockoutUntil > now)
        {
            RecordAttempt(
                user.Id, email, ipAddress, userAgent, LoginOutcomes.LockedOut, cancellationToken);

            return AuthResult<LoginResult>.Fail(
                429,
                "Too many failed login attempts. Try again later.",
                lockoutUntil - now);
        }

        if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            user.FailedLoginAttempts++;
            user.UpdatedAt = now;

            if (user.FailedLoginAttempts >= MaxFailedLoginAttempts)
            {
                user.LockoutUntil = now.Add(LockoutDuration);
                user.FailedLoginAttempts = 0;

                RecordAttempt(
                    user.Id, email, ipAddress, userAgent, LoginOutcomes.LockedOut, cancellationToken);
                await _db.SaveChangesAsync(cancellationToken);

                _logger.LogWarning(
                    "Locked account {UserId} after repeated failed logins", user.Id);

                return AuthResult<LoginResult>.Fail(
                    429,
                    "Too many failed login attempts. Account locked for 15 minutes.",
                    LockoutDuration);
            }

            RecordAttempt(
                user.Id, email, ipAddress, userAgent, LoginOutcomes.InvalidCredentials, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);

            _logger.LogWarning(
                "Failed login for user {UserId} from {IpAddress} ({Attempts} consecutive failures)",
                user.Id,
                ipAddress ?? "unknown",
                user.FailedLoginAttempts);

            return AuthResult<LoginResult>.Fail(401, "Invalid email or password");
        }

        user.FailedLoginAttempts = 0;
        user.LockoutUntil = null;

        if (user.Status == UserStatus.Pending)
        {
            RecordAttempt(
                user.Id, email, ipAddress, userAgent, LoginOutcomes.Unverified, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);

            return AuthResult<LoginResult>.Fail(403, "Account not verified");
        }

        if (user.Status is UserStatus.Suspended or UserStatus.Banned)
        {
            var outcome = user.Status == UserStatus.Suspended
                ? LoginOutcomes.Suspended
                : LoginOutcomes.Banned;

            RecordAttempt(
                user.Id, email, ipAddress, userAgent, outcome, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);

            return AuthResult<LoginResult>.Fail(
                403,
                $"Account {user.Status.ToString().ToLowerInvariant()}");
        }

        user.LastLoginAt = now;
        user.UpdatedAt = now;

        var (accessToken, accessExpiresAt) = _accessTokens.Create(user);
        var refreshToken = IssueRefreshToken(user.Id, Guid.NewGuid(), ipAddress, now);

        _db.RefreshTokens.Add(refreshToken.Entity);

        RecordAttempt(
            user.Id, email, ipAddress, userAgent, LoginOutcomes.Success, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "User {UserId} logged in from {IpAddress}",
            user.Id,
            ipAddress ?? "unknown");

        return AuthResult<LoginResult>.Ok(
            200,
            new LoginResult(
                accessToken,
                accessExpiresAt,
                refreshToken.RawToken,
                refreshToken.Entity.ExpiresAt,
                ToSummary(user)));
    }

    public async Task<AuthResult<RefreshResult>> RefreshAsync(
        string? rawRefreshToken,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return AuthResult<RefreshResult>.Fail(401, "Refresh token missing");
        }

        var now = DateTimeOffset.UtcNow;
        var hash = _hasher.Hash(rawRefreshToken);
        var token = await _db.RefreshTokens
            .Include(t => t.User)
            .SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (token is null)
        {
            return AuthResult<RefreshResult>.Fail(401, "Invalid refresh token");
        }

        // A rotated/revoked token being presented again means the cookie was stolen.
        if (token.RevokedAt is not null || token.ReplacedByTokenId is not null)
        {
            await RevokeAllForUserAsync(token.UserId, "reuse_detected", cancellationToken);

            _logger.LogWarning(
                "Refresh token reuse detected for user {UserId}; revoked all active tokens",
                token.UserId);

            return AuthResult<RefreshResult>.Fail(401, "Refresh token has already been used");
        }

        if (token.ExpiresAt <= now)
        {
            token.RevokedAt = now;
            token.RevokedReason = "expired";
            await _db.SaveChangesAsync(cancellationToken);

            return AuthResult<RefreshResult>.Fail(401, "Refresh token expired");
        }

        var user = token.User
            ?? await _db.Users.SingleAsync(u => u.Id == token.UserId, cancellationToken);

        if (user.Status != UserStatus.Active)
        {
            await RevokeAllForUserAsync(user.Id, "inactive_account", cancellationToken);

            return user.Status == UserStatus.Pending
                ? AuthResult<RefreshResult>.Fail(403, "Account not verified")
                : AuthResult<RefreshResult>.Fail(403, $"Account {FormatStatus(user.Status)}");
        }

        var rotated = IssueRefreshToken(user.Id, token.FamilyId, ipAddress, now);

        token.RevokedAt = now;
        token.RevokedReason = "rotated";
        token.ReplacedByTokenId = rotated.Entity.Id;

        _db.RefreshTokens.Add(rotated.Entity);

        var (accessToken, accessExpiresAt) = _accessTokens.Create(user);

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Rotated refresh token for user {UserId}", user.Id);

        return AuthResult<RefreshResult>.Ok(
            200,
            new RefreshResult(
                accessToken,
                accessExpiresAt,
                rotated.RawToken,
                rotated.Entity.ExpiresAt));
    }

    public async Task LogoutAsync(string? rawRefreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return;
        }

        var hash = _hasher.Hash(rawRefreshToken);
        var token = await _db.RefreshTokens
            .SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (token is null || token.RevokedAt is not null)
        {
            return;
        }

        token.RevokedAt = DateTimeOffset.UtcNow;
        token.RevokedReason = "logout";

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Logged out user {UserId}; refresh token revoked", token.UserId);
    }

    public async Task<int> LogoutAllAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await RevokeAllForUserAsync(userId, "logout_all", cancellationToken);
    }

    public async Task<AuthResult<MessageResponse>> VerifyOtpAsync(
        VerifyOtpRequest request,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var email = NormalizeEmail(request.Email);
        var user = await _db.Users.SingleOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (user is null)
        {
            return AuthResult<MessageResponse>.Fail(400, "Invalid or expired OTP");
        }

        if (user.Status == UserStatus.Active)
        {
            return AuthResult<MessageResponse>.Ok(200, new MessageResponse("Account already verified"));
        }

        var otp = await _db.OtpCodes
            .Where(code => code.UserId == user.Id && code.ConsumedAt == null)
            .OrderByDescending(code => code.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (otp is null)
        {
            return AuthResult<MessageResponse>.Fail(400, "Invalid or expired OTP");
        }

        if (otp.ExpiresAt <= now)
        {
            return AuthResult<MessageResponse>.Fail(400, "OTP expired");
        }

        if (otp.AttemptCount >= MaxOtpAttempts)
        {
            return AuthResult<MessageResponse>.Fail(
                429, "Too many OTP attempts. Request a new code.");
        }

        if (!FixedTimeEquals(otp.CodeHash, _hasher.Hash(request.OtpCode)))
        {
            otp.AttemptCount++;
            await _db.SaveChangesAsync(cancellationToken);

            _logger.LogWarning(
                "Failed OTP verification for user {UserId} ({Attempts} attempts)",
                user.Id,
                otp.AttemptCount);

            return AuthResult<MessageResponse>.Fail(400, "Invalid OTP");
        }

        otp.ConsumedAt = now;
        user.Status = UserStatus.Active;
        user.UpdatedAt = now;

        await _publisher.Publish(
            new UserStatusChanged(user.Id, user.Status, now),
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Verified email for user {UserId}", user.Id);

        return AuthResult<MessageResponse>.Ok(200, new MessageResponse("Account verified"));
    }

    public async Task<AuthResult<MessageResponse>> ResendOtpAsync(
        ResendOtpRequest request,
        CancellationToken cancellationToken)
    {
        const string genericMessage = "If the account requires verification, a new code has been sent.";

        var now = DateTimeOffset.UtcNow;
        var email = NormalizeEmail(request.Email);
        var user = await _db.Users.SingleOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (user is null || user.Status != UserStatus.Pending)
        {
            return AuthResult<MessageResponse>.Ok(200, new MessageResponse(genericMessage));
        }

        var windowStart = now.Subtract(OtpResendWindow);
        var recentSends = await _db.OtpCodes
            .CountAsync(code => code.UserId == user.Id && code.CreatedAt >= windowStart, cancellationToken);

        if (recentSends >= MaxOtpSendsPerHour)
        {
            return AuthResult<MessageResponse>.Fail(
                429,
                "Too many OTP requests. Try again later.",
                OtpResendWindow);
        }

        var activeCodes = await _db.OtpCodes
            .Where(code => code.UserId == user.Id && code.ConsumedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var activeCode in activeCodes)
        {
            activeCode.ConsumedAt = now;
        }

        var otp = IssueOtp(user.Id, now);
        _db.OtpCodes.Add(otp.Entity);

        await _publisher.Publish(
            new OtpRequested(user.Id, user.Email, otp.RawCode, otp.ExpiresAt),
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Re-issued OTP for user {UserId}", user.Id);

        return AuthResult<MessageResponse>.Ok(200, new MessageResponse(genericMessage));
    }

    public async Task<AuthResult<MessageResponse>> ForgotPasswordAsync(
        ForgotPasswordRequest request,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        const string genericMessage =
            "If an account exists for that email, a password reset link has been sent.";

        var now = DateTimeOffset.UtcNow;
        var email = NormalizeEmail(request.Email);
        var user = await _db.Users.SingleOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (user is null)
        {
            return AuthResult<MessageResponse>.Ok(200, new MessageResponse(genericMessage));
        }

        var outstanding = await _db.PasswordResetTokens
            .Where(token => token.UserId == user.Id && token.UsedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in outstanding)
        {
            token.UsedAt = now;
        }

        var rawToken = TokenGenerator.CreatePasswordResetToken();
        var resetToken = new PasswordResetToken
        {
            UserId = user.Id,
            TokenHash = _hasher.Hash(rawToken),
            CreatedAt = now,
            ExpiresAt = now.Add(PasswordResetLifetime),
            RequestedByIp = ipAddress
        };

        _db.PasswordResetTokens.Add(resetToken);

        await _publisher.Publish(
            new PasswordResetRequested(user.Id, user.Email, rawToken, resetToken.ExpiresAt),
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Issued password reset for user {UserId}", user.Id);

        return AuthResult<MessageResponse>.Ok(200, new MessageResponse(genericMessage));
    }

    public async Task<AuthResult<MessageResponse>> ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var hash = _hasher.Hash(request.Token);
        var token = await _db.PasswordResetTokens
            .SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (token is null || token.UsedAt is not null || token.ExpiresAt <= now)
        {
            return AuthResult<MessageResponse>.Fail(400, "Token invalid or expired");
        }

        var user = await _db.Users
            .SingleOrDefaultAsync(u => u.Id == token.UserId, cancellationToken);

        if (user is null)
        {
            return AuthResult<MessageResponse>.Fail(400, "Token invalid or expired");
        }

        user.PasswordHash = HashPassword(request.NewPassword);
        user.FailedLoginAttempts = 0;
        user.LockoutUntil = null;
        user.UpdatedAt = now;

        token.UsedAt = now;

        await RevokeActiveRefreshTokensAsync(
            user.Id, "password_reset", now, cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Password reset completed for user {UserId}", user.Id);

        return AuthResult<MessageResponse>.Ok(200, new MessageResponse("Password updated"));
    }

    public async Task<int> RevokeAllForUserAsync(
        Guid userId,
        string reason,
        CancellationToken cancellationToken)
    {
        var count = await RevokeActiveRefreshTokensAsync(
            userId, reason, DateTimeOffset.UtcNow, cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);

        if (count > 0)
        {
            _logger.LogInformation(
                "Revoked {Count} refresh token(s) for user {UserId} ({Reason})",
                count, userId, reason);
        }

        return count;
    }

    private async Task<int> RevokeActiveRefreshTokensAsync(
        Guid userId,
        string reason,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var tokens = await _db.RefreshTokens
            .Where(token => token.UserId == userId && token.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in tokens)
        {
            token.RevokedAt = now;
            token.RevokedReason = reason;
        }

        return tokens.Count;
    }

    private void RecordAttempt(
        Guid? userId,
        string email,
        string? ipAddress,
        string? userAgent,
        string outcome,
        CancellationToken cancellationToken)
    {
        _db.LoginAttempts.Add(new LoginAttempt
        {
            UserId = userId,
            Email = email,
            IpAddress = ipAddress ?? "unknown",
            UserAgent = userAgent,
            Outcome = outcome,
            AttemptedAt = DateTimeOffset.UtcNow
        });
    }

    private (OtpCode Entity, string RawCode, DateTimeOffset ExpiresAt) IssueOtp(
        Guid userId,
        DateTimeOffset now)
    {
        var rawCode = TokenGenerator.CreateOtp();
        var expiresAt = now.Add(OtpLifetime);

        var entity = new OtpCode
        {
            UserId = userId,
            CodeHash = _hasher.Hash(rawCode),
            Purpose = "email_verification",
            CreatedAt = now,
            ExpiresAt = expiresAt
        };

        return (entity, rawCode, expiresAt);
    }

    private (RefreshToken Entity, string RawToken) IssueRefreshToken(
        Guid userId,
        Guid familyId,
        string? ipAddress,
        DateTimeOffset now)
    {
        var rawToken = TokenGenerator.CreateRefreshToken();

        var entity = new RefreshToken
        {
            UserId = userId,
            FamilyId = familyId,
            TokenHash = _hasher.Hash(rawToken),
            CreatedAt = now,
            ExpiresAt = now.AddDays(_jwtOptions.RefreshTokenExpiryDays),
            CreatedByIp = ipAddress
        };

        return (entity, rawToken);
    }

    private static string HashPassword(string password) =>
        BCrypt.Net.BCrypt.HashPassword(password, BcryptWorkFactor);

    private static bool FixedTimeEquals(string left, string right)
    {
        var leftBytes = System.Text.Encoding.UTF8.GetBytes(left);
        var rightBytes = System.Text.Encoding.UTF8.GetBytes(right);

        return leftBytes.Length == rightBytes.Length &&
            System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static string FormatStatus(UserStatus status) =>
        status.ToString().ToLowerInvariant();

    private static UserSummary ToSummary(UserIdentity user) =>
        new(user.Id, user.Email, user.FullName, user.Role, FormatStatus(user.Status));
}
