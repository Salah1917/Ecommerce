using System.Text;
using Ecommerce.ServiceDefaults.Options;
using Ecommerce.ServiceDefaults.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Ecommerce.ServiceDefaults.Extensions;

/// <summary>
/// Registers JWT bearer authentication using the shared <c>Jwt</c> configuration section.
/// </summary>
public static class AuthenticationExtensions
{
    public static IServiceCollection AddEcommerceJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var options = configuration
            .GetSection(JwtOptions.SectionName)
            .Get<JwtOptions>() ?? new JwtOptions();

        if (string.IsNullOrWhiteSpace(options.Secret) || options.Secret.Length < 32)
        {
            throw new InvalidOperationException(
                "Jwt:Secret is missing or shorter than 32 characters. " +
                "Set the Jwt__Secret environment variable.");
        }

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(jwt =>
            {
                jwt.MapInboundClaims = false;
                jwt.SaveToken = false;
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = options.Issuer,
                    ValidAudience = options.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(options.Secret)),
                    NameClaimType = "user_id",
                    RoleClaimType = "role",
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

        services.AddAuthorization();

        return services;
    }

    /// <summary>
    /// Adds the <c>X-Internal-Api-Key</c> authentication scheme and the
    /// <see cref="InternalApiKeyDefaults.Policy"/> authorization policy used by
    /// <c>/api/internal/*</c> endpoints. Internal endpoints are never exposed by the gateway.
    /// </summary>
    public static IServiceCollection AddEcommerceInternalApiKey(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<InternalApiOptions>(
            configuration.GetSection(InternalApiOptions.SectionName));

        services
            .AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, InternalApiKeyAuthenticationHandler>(
                InternalApiKeyDefaults.Scheme,
                _ => { });

        services.AddAuthorization(options =>
        {
            options.AddPolicy(InternalApiKeyDefaults.Policy, policy =>
            {
                policy
                    .AddAuthenticationSchemes(InternalApiKeyDefaults.Scheme)
                    .RequireAuthenticatedUser()
                    .RequireClaim(InternalApiKeyDefaults.ClaimType, "true");
            });
        });

        return services;
    }
}
