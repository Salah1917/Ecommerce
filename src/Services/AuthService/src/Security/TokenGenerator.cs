using System.Security.Cryptography;
using System.Text;

namespace AuthService.Api.Security;

/// <summary>
/// Cryptographically random refresh tokens, reset tokens, and 6-digit OTP codes.
/// </summary>
public static class TokenGenerator
{
    public static string CreateRefreshToken() => Base64Url(RandomNumberGenerator.GetBytes(32));

    public static string CreatePasswordResetToken() => Base64Url(RandomNumberGenerator.GetBytes(32));

    public static string CreateOtp() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
