using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserService.Api.Contracts;
using UserService.Api.Services;

namespace UserService.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
public sealed class UsersController : ControllerBase
{
    private readonly UserManager _users;

    public UsersController(UserManager users)
    {
        _users = users;
    }

    [HttpGet("me")]
    public async Task<IActionResult> GetMe(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var profile = await _users.GetOrCreateProfileAsync(
            userId,
            User.FindFirstValue("email"),
            User.FindFirstValue("full_name"),
            User.FindFirstValue("role"),
            cancellationToken);

        return Ok(profile);
    }

    [HttpPut("me")]
    public async Task<IActionResult> UpdateMe(
        [FromBody] UpdateProfileRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        await _users.GetOrCreateProfileAsync(
            userId,
            User.FindFirstValue("email"),
            User.FindFirstValue("full_name"),
            User.FindFirstValue("role"),
            cancellationToken);

        var result = await _users.UpdateProfileAsync(userId, request, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ProblemFor(result);
    }

    [HttpPost("me/addresses")]
    public async Task<IActionResult> CreateAddress(
        [FromBody] AddressRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        await _users.GetOrCreateProfileAsync(
            userId,
            User.FindFirstValue("email"),
            User.FindFirstValue("full_name"),
            User.FindFirstValue("role"),
            cancellationToken);

        var result = await _users.CreateAddressAsync(userId, request, cancellationToken);

        return result.Succeeded
            ? StatusCode(result.StatusCode, result.Value)
            : ProblemFor(result);
    }

    [HttpPut("me/addresses/{addressId:guid}")]
    public async Task<IActionResult> UpdateAddress(
        Guid addressId,
        [FromBody] AddressRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await _users.UpdateAddressAsync(
            userId, addressId, request, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ProblemFor(result);
    }

    [HttpDelete("me/addresses/{addressId:guid}")]
    public async Task<IActionResult> DeleteAddress(
        Guid addressId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await _users.DeleteAddressAsync(userId, addressId, cancellationToken);

        return result.Succeeded ? NoContent() : ProblemFor(result);
    }

    private IActionResult ProblemFor<T>(ServiceResult<T> result) =>
        Problem(statusCode: result.StatusCode, detail: result.Error);

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue("user_id"), out userId);
}
