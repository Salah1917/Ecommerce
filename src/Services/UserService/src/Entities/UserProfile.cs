using Ecommerce.Contracts.Enums;

namespace UserService.Api.Entities;

/// <summary>
/// Profile data owned by the User Service. The id is the Auth Service user id.
/// </summary>
public sealed class UserProfile
{
    public Guid Id { get; set; }

    public string Email { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string Role { get; set; } = "customer";

    public UserStatus Status { get; set; } = UserStatus.Active;

    public string? Phone { get; set; }

    public string? AvatarUrl { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<Address> Addresses { get; set; } = new List<Address>();
}
