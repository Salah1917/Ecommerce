using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Ecommerce.ServiceDefaults.Options;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ecommerce.ServiceDefaults.Security;

/// <summary>
/// Validates the <c>X-Internal-Api-Key</c> header against <c>InternalApi:Key</c>.
/// The comparison is constant-time and fails closed when no key is configured.
/// </summary>
public sealed class InternalApiKeyAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly InternalApiOptions _internalApiOptions;

    public InternalApiKeyAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IOptions<InternalApiOptions> internalApiOptions)
        : base(options, logger, encoder)
    {
        _internalApiOptions = internalApiOptions.Value;
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (string.IsNullOrWhiteSpace(_internalApiOptions.Key))
        {
            Logger.LogError(
                "InternalApi:Key is not configured; all internal endpoints are closed.");
            return Task.FromResult(AuthenticateResult.Fail("Internal API key is not configured."));
        }

        if (!Request.Headers.TryGetValue(_internalApiOptions.HeaderName, out var provided) ||
            provided.Count != 1 ||
            string.IsNullOrEmpty(provided[0]))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var expected = Encoding.UTF8.GetBytes(_internalApiOptions.Key);
        var actual = Encoding.UTF8.GetBytes(provided[0]!);

        if (!CryptographicOperations.FixedTimeEquals(expected, actual))
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid internal API key."));
        }

        var identity = new ClaimsIdentity(
            [new Claim(InternalApiKeyDefaults.ClaimType, "true")],
            Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
