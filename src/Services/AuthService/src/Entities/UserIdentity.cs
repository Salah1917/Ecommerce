using Ecommerce.Contracts.Enums;

namespace AuthService.Api.Entities;

/// <summary>
/// Credentials and lifecycle state for one account. Owned exclusively by the Auth Service.
/// </summary>
public sealed class UserIdentity
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Normalized (lower-case) email address. Unique.</summary>
    public string Email { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string Role { get; set; } = "customer";

    public UserStatus Status { get; set; } = UserStatus.Pending;

    public int FailedLoginAttempts { get; set; }

    public DateTimeOffset? LockoutUntil { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? LastLoginAt { get; set; }
}
