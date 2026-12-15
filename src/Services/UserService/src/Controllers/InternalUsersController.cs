using Ecommerce.ServiceDefaults.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserService.Api.Services;

namespace UserService.Api.Controllers;

/// <summary>
/// Service-to-service endpoints. Never routed through the public gateway.
/// </summary>
[ApiController]
[Route("api/internal/users")]
[Authorize(
    Policy = InternalApiKeyDefaults.Policy,
    AuthenticationSchemes = InternalApiKeyDefaults.Scheme)]
public sealed class InternalUsersController : ControllerBase
{
    private readonly UserManager _users;

    public InternalUsersController(UserManager users)
    {
        _users = users;
    }

    [HttpGet("{userId:guid}/addresses/{addressId:guid}")]
    public async Task<IActionResult> GetAddress(
        Guid userId,
        Guid addressId,
        CancellationToken cancellationToken)
    {
        var address = await _users.GetAddressAsync(
            userId, addressId, cancellationToken);

        return address is null ? NotFound() : Ok(address);
    }
}
