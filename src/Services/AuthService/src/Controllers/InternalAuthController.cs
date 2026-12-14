using AuthService.Api.Contracts;
using AuthService.Api.Services;
using Ecommerce.ServiceDefaults.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Api.Controllers;

/// <summary>
/// Service-to-service endpoints. Protected by <c>X-Internal-Api-Key</c> and never
/// routed through the public gateway.
/// </summary>
[ApiController]
[Route("api/internal/auth")]
[Authorize(
    Policy = InternalApiKeyDefaults.Policy,
    AuthenticationSchemes = InternalApiKeyDefaults.Scheme)]
public sealed class InternalAuthController : ControllerBase
{
    private readonly AuthManager _auth;

    public InternalAuthController(AuthManager auth)
    {
        _auth = auth;
    }

    [HttpPost("users/{userId:guid}/revoke-tokens")]
    public async Task<IActionResult> RevokeTokens(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var revoked = await _auth.RevokeAllForUserAsync(
            userId, "internal_revoke", cancellationToken);

        return Ok(new RevokedTokensResponse(revoked));
    }
}
