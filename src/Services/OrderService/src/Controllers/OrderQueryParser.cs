using System.Security.Claims;
using Ecommerce.Contracts.Enums;
using Microsoft.AspNetCore.Mvc;

namespace OrderService.Api.Controllers;

/// <summary>
/// Query-string helpers shared by the customer and admin order controllers.
/// </summary>
public static class OrderQueryParser
{
    public static bool TryParseStatus(string? value, out OrderStatus status)
    {
        status = default;

        return !string.IsNullOrWhiteSpace(value) &&
            Enum.TryParse(value.Replace("_", string.Empty), true, out status) &&
            Enum.IsDefined(status);
    }

    public static ObjectResult InvalidStatus(this ControllerBase controller) =>
        controller.Problem(
            statusCode: StatusCodes.Status422UnprocessableEntity,
            detail:
                "status must be one of pending_payment, paid, shipped, " +
                "delivered, cancelled, disputed.");

    public static ObjectResult InvalidDate(this ControllerBase controller) =>
        controller.Problem(
            statusCode: StatusCodes.Status422UnprocessableEntity,
            detail: "date_from and date_to must be ISO-8601 timestamps.");

    public static Guid? GetUserId(this ClaimsPrincipal user)
    {
        var value = user.FindFirstValue("user_id") ??
            user.FindFirstValue(ClaimTypes.NameIdentifier);

        return Guid.TryParse(value, out var userId) ? userId : null;
    }
}
