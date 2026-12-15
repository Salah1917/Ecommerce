using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Ecommerce.Contracts.Enums;

namespace UserService.Api.Contracts;

public sealed class UpdateProfileRequest : IValidatableObject
{
    [StringLength(200, MinimumLength = 1)]
    public string? FullName { get; set; }

    [Phone]
    [StringLength(40)]
    public string? Phone { get; set; }

    [Url]
    [StringLength(2048)]
    public string? AvatarUrl { get; set; }

    /// <summary>Present only so an attempted email change can be rejected.</summary>
    [JsonPropertyName("email")]
    public string? Email { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Email is not null)
        {
            yield return new ValidationResult(
                "Email cannot be changed via this endpoint.",
                [nameof(Email)]);
        }
    }
}

public sealed class AddressRequest
{
    [Required]
    [StringLength(60)]
    public string Label { get; set; } = string.Empty;

    [Required]
    [StringLength(300)]
    public string Street { get; set; } = string.Empty;

    [Required]
    [StringLength(120)]
    public string City { get; set; } = string.Empty;

    [Required]
    [StringLength(120)]
    public string State { get; set; } = string.Empty;

    [Required]
    [StringLength(30)]
    public string Zip { get; set; } = string.Empty;

    [Required]
    [StringLength(120)]
    public string Country { get; set; } = string.Empty;

    public bool IsDefault { get; set; }
}

public sealed class UpdateUserStatusRequest
{
    [Required]
    public UserStatus? Status { get; set; }
}

public sealed record AddressResponse(
    Guid Id,
    string Label,
    string Street,
    string City,
    string State,
    string Zip,
    string Country,
    bool IsDefault,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record ProfileResponse(
    Guid Id,
    string Email,
    string FullName,
    string Role,
    string Status,
    string? Phone,
    string? AvatarUrl,
    IReadOnlyList<AddressResponse> Addresses,
    DateTimeOffset CreatedAt);

public sealed record AdminUserResponse(
    Guid Id,
    string Email,
    string FullName,
    string Role,
    string Status,
    string? Phone,
    string? AvatarUrl,
    DateTimeOffset CreatedAt);

public sealed record PagedUsersResponse(
    IReadOnlyList<AdminUserResponse> Items,
    int Total,
    int Page,
    int PerPage);

public sealed record MessageResponse(string Message);
