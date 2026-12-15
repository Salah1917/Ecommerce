using Ecommerce.Contracts.Enums;

namespace Ecommerce.Contracts.Events;

/// <summary>
/// Published by the Auth Service after a new identity is created in <see cref="UserStatus.Pending"/> state.
/// </summary>
public sealed record UserRegistered(
    Guid UserId,
    string Email,
    string FullName,
    DateTimeOffset RegisteredAt);

/// <summary>
/// Published by the Auth Service when an OTP code must be delivered to the user.
/// </summary>
public sealed record OtpRequested(
    Guid UserId,
    string Email,
    string OtpCode,
    DateTimeOffset ExpiresAt,
    string Purpose = "email_verification");

/// <summary>
/// Published by the Auth Service when a password reset link/code must be delivered.
/// </summary>
public sealed record PasswordResetRequested(
    Guid UserId,
    string Email,
    string ResetToken,
    DateTimeOffset ExpiresAt);

/// <summary>
/// Published when an account status changes so downstream services can react (for example, revoke sessions).
/// </summary>
public sealed record UserStatusChanged(
    Guid UserId,
    UserStatus Status,
    DateTimeOffset ChangedAt);
