namespace Ecommerce.ServiceDefaults.Options;

/// <summary>
/// JWT settings shared by every service that issues or validates access tokens.
/// Bind from the <c>Jwt</c> configuration section.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Secret { get; set; } = string.Empty;

    public string Issuer { get; set; } = "ecommerce-auth";

    public string Audience { get; set; } = "ecommerce-api";

    public int AccessTokenExpiryMinutes { get; set; } = 15;

    public int RefreshTokenExpiryDays { get; set; } = 7;
}
