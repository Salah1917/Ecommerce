using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NotificationService.Api.Contracts;
using NotificationService.Api.Services;

namespace NotificationService.Api.Controllers;

/// <summary>
/// Notification preferences live in the Notification Service but are exposed under
/// the public user path; the gateway routes this more specific path before
/// <c>/api/users</c>.
/// </summary>
[ApiController]
[Route("api/users/me/notification-settings")]
[Authorize]
public sealed class NotificationSettingsController : ControllerBase
{
    private readonly NotificationPreferencesManager _preferences;

    public NotificationSettingsController(NotificationPreferencesManager preferences)
    {
        _preferences = preferences;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        return Ok(await _preferences.GetAsync(userId, cancellationToken));
    }

    [HttpPut]
    public async Task<IActionResult> Update(
        [FromBody] UpdateNotificationSettingsRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await _preferences.UpdateAsync(
            userId, request, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : Problem(statusCode: result.StatusCode, detail: result.Error);
    }

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue("user_id"), out userId);
}
