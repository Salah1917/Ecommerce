using System.ComponentModel.DataAnnotations;

namespace AuthService.Api.Contracts;

public sealed record RegisterRequest(
    [Required, EmailAddress, StringLength(320)] string Email,
    [Required, StringLength(200, MinimumLength = 1)] string FullName,
    [Required, PasswordPolicy] string Password);

public sealed record LoginRequest(
    [Required, EmailAddress, StringLength(320)] string Email,
    [Required] string Password);

public sealed record VerifyOtpRequest(
    [Required, EmailAddress, StringLength(320)] string Email,
    [Required, RegularExpression(@"^\d{6}$", ErrorMessage = "otp_code must be 6 digits.")] string OtpCode);

public sealed record ResendOtpRequest(
    [Required, EmailAddress, StringLength(320)] string Email);

public sealed record ForgotPasswordRequest(
    [Required, EmailAddress, StringLength(320)] string Email);

public sealed record ResetPasswordRequest(
    [Required, StringLength(256, MinimumLength = 16)] string Token,
    [Required, PasswordPolicy] string NewPassword);

public sealed record RegisterResponse(
    Guid UserId,
    string Email,
    string Status);

public sealed record UserSummary(
    Guid UserId,
    string Email,
    string FullName,
    string Role,
    string Status);

public sealed record AccessTokenResponse(
    string AccessToken,
    string TokenType,
    int ExpiresIn,
    UserSummary? User = null);

public sealed record MessageResponse(string Message);

public sealed record RevokedTokensResponse(int RevokedCount);
