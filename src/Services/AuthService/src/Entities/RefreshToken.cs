namespace AuthService.Api.Entities;

/// <summary>
/// One refresh token in a rotation family. Only the token hash is persisted.
/// </summary>
public sealed class RefreshToken
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    /// <summary>All tokens rotated from the same login share a family id.</summary>
    public Guid FamilyId { get; set; } = Guid.NewGuid();

    public string TokenHash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset ExpiresAt { get; set; }

    public string? CreatedByIp { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public string? RevokedReason { get; set; }

    /// <summary>Set on the previous token when it is rotated into a new one.</summary>
    public Guid? ReplacedByTokenId { get; set; }

    public UserIdentity? User { get; set; }
}
