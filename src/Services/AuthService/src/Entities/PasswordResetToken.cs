namespace AuthService.Api.Entities;

/// <summary>
/// A single-use password reset token. Only the token hash is persisted.
/// </summary>
public sealed class PasswordResetToken
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset ExpiresAt { get; set; }

    public string? RequestedByIp { get; set; }

    public DateTimeOffset? UsedAt { get; set; }
}
