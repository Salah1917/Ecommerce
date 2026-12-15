using CartService.Api.Services;
using Ecommerce.ServiceDefaults.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CartService.Api.Controllers;

/// <summary>
/// Checkout snapshot for the Order Service. Never routed through the gateway.
/// </summary>
[ApiController]
[Route("api/internal/carts")]
[Authorize(
    Policy = InternalApiKeyDefaults.Policy,
    AuthenticationSchemes = InternalApiKeyDefaults.Scheme)]
public sealed class InternalCartsController : ControllerBase
{
    private readonly CartManager _cart;

    public InternalCartsController(CartManager cart)
    {
        _cart = cart;
    }

    [HttpGet("{userId:guid}")]
    public async Task<IActionResult> Get(
        Guid userId,
        CancellationToken cancellationToken) =>
        Ok(await _cart.GetForCheckoutAsync(userId, cancellationToken));
}
