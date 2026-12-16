using System.Security.Claims;
using System.Text;
using AuthService.Api.Entities;
using Ecommerce.ServiceDefaults.Options;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AuthService.Api.Security;

/// <summary>
/// Issues short-lived HS256 access tokens carrying <c>user_id</c>, <c>role</c>,
/// and the standard <c>exp</c> claim.
/// </summary>
public sealed class AccessTokenService
{
    private readonly JwtOptions _options;
    private readonly JsonWebTokenHandler _handler = new();

    public AccessTokenService(IOptions<JwtOptions> options)
    {
        _options = options.Value;
    }

    public (string Token, DateTimeOffset ExpiresAt) Create(UserIdentity user)
    {
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(_options.AccessTokenExpiryMinutes);

        var claims = new[]
        {
            new Claim("sub", user.Id.ToString()),
            new Claim("user_id", user.Id.ToString()),
            new Claim("email", user.Email),
            new Claim("full_name", user.FullName),
            new Claim("role", user.Role),
            new Claim("jti", Guid.NewGuid().ToString())
        };

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Secret)),
                SecurityAlgorithms.HmacSha256)
        };

        return (_handler.CreateToken(descriptor), expiresAt);
    }
}
