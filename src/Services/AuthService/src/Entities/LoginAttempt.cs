namespace AuthService.Api.Entities;

/// <summary>
/// Audit trail for login attempts, successful or not.
/// </summary>
public sealed class LoginAttempt
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid? UserId { get; set; }

    public string Email { get; set; } = string.Empty;

    public string IpAddress { get; set; } = string.Empty;

    public string? UserAgent { get; set; }

    public string Outcome { get; set; } = LoginOutcomes.InvalidCredentials;

    public DateTimeOffset AttemptedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Outcomes recorded in <see cref="LoginAttempt.Outcome"/>.
/// </summary>
public static class LoginOutcomes
{
    public const string Success = "success";
    public const string InvalidCredentials = "invalid_credentials";
    public const string LockedOut = "locked_out";
    public const string Unverified = "unverified";
    public const string Suspended = "suspended";
    public const string Banned = "banned";
}
