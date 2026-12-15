using System.Security.Claims;
using Ecommerce.Contracts.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserService.Api.Contracts;
using UserService.Api.Services;

namespace UserService.Api.Controllers;

[ApiController]
[Route("api/admin/users")]
[Authorize(Roles = "admin")]
public sealed class AdminUsersController : ControllerBase
{
    private readonly UserManager _users;

    public AdminUsersController(UserManager users)
    {
        _users = users;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? role,
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery(Name = "per_page")] int perPage = 20,
        CancellationToken cancellationToken = default)
    {
        UserStatus? statusFilter = null;

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<UserStatus>(status, ignoreCase: true, out var parsed))
            {
                return Problem(
                    statusCode: StatusCodes.Status422UnprocessableEntity,
                    detail: "Invalid status filter.");
            }

            statusFilter = parsed;
        }

        var response = await _users.ListUsersAsync(
            role, statusFilter, search, page, perPage, cancellationToken);

        return Ok(response);
    }

    [HttpPut("{userId:guid}/status")]
    public async Task<IActionResult> UpdateStatus(
        Guid userId,
        [FromBody] UpdateUserStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue("user_id"), out var actorId))
        {
            return Unauthorized();
        }

        var result = await _users.UpdateStatusAsync(
            userId, actorId, request.Status!.Value, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : Problem(statusCode: result.StatusCode, detail: result.Error);
    }
}
