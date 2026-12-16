namespace AuthService.Api.Entities;

/// <summary>
/// A hashed one-time code sent by email. Raw codes are never persisted.
/// </summary>
public sealed class OtpCode
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    public string CodeHash { get; set; } = string.Empty;

    public string Purpose { get; set; } = "email_verification";

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset ExpiresAt { get; set; }

    public int AttemptCount { get; set; }

    public DateTimeOffset? ConsumedAt { get; set; }
}
