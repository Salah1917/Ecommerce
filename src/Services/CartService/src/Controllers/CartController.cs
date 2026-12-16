using System.Security.Claims;
using CartService.Api.Contracts;
using CartService.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CartService.Api.Controllers;

[ApiController]
[Route("api/cart")]
[Authorize]
public sealed class CartController : ControllerBase
{
    private readonly CartManager _cart;

    public CartController(CartManager cart)
    {
        _cart = cart;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await _cart.GetAsync(userId, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ProblemFor(result);
    }

    [HttpPost("items")]
    public async Task<IActionResult> Add(
        [FromBody] AddCartItemRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await _cart.AddAsync(userId, request, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ProblemFor(result);
    }

    [HttpPut("items/{variantId:guid}")]
    public async Task<IActionResult> Update(
        Guid variantId,
        [FromBody] UpdateCartItemRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await _cart.UpdateAsync(
            userId, variantId, request, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ProblemFor(result);
    }

    [HttpDelete("items/{variantId:guid}")]
    public async Task<IActionResult> Remove(
        Guid variantId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await _cart.RemoveAsync(userId, variantId, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ProblemFor(result);
    }

    [HttpDelete]
    public async Task<IActionResult> Clear(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await _cart.ClearAsync(userId, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ProblemFor(result);
    }

    private bool TryGetUserId(out Guid userId)
    {
        var value = User.FindFirstValue("user_id") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);

        return Guid.TryParse(value, out userId);
    }

    private ObjectResult ProblemFor<T>(ServiceResult<T> result) =>
        Problem(statusCode: result.StatusCode, detail: result.Error);
}
