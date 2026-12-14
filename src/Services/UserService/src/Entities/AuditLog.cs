namespace UserService.Api.Entities;

/// <summary>
/// Append-only audit trail for administrative actions.
/// </summary>
public sealed class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>The user affected by the action.</summary>
    public Guid UserId { get; set; }

    /// <summary>The administrator who performed the action.</summary>
    public Guid ActorId { get; set; }

    public string Action { get; set; } = string.Empty;

    public string? Details { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
