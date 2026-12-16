using System.Security.Cryptography;
using System.Text;
using Ecommerce.ServiceDefaults.Options;
using Microsoft.Extensions.Options;

namespace AuthService.Api.Security;

/// <summary>
/// HMAC-SHA256 hashing for refresh tokens, reset tokens, and OTP codes. The key
/// comes from <c>Security:TokenHashKey</c>, falling back to the JWT secret.
/// </summary>
public sealed class TokenHasher
{
    private readonly byte[] _key;

    public TokenHasher(IConfiguration configuration, IOptions<JwtOptions> jwtOptions)
    {
        var keyMaterial = configuration["Security:TokenHashKey"];

        if (string.IsNullOrWhiteSpace(keyMaterial))
        {
            keyMaterial = jwtOptions.Value.Secret;
        }

        _key = SHA256.HashData(Encoding.UTF8.GetBytes(keyMaterial));
    }

    public string Hash(string value) =>
        Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(value)));
}
