using System.Globalization;
using Ecommerce.Contracts.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrderService.Api.Contracts;
using OrderService.Api.Services;

namespace OrderService.Api.Controllers;

[ApiController]
[Route("api/admin/orders")]
[Authorize(Roles = "admin")]
public sealed class AdminOrdersController : ControllerBase
{
    private readonly OrderManager _orders;

    public AdminOrdersController(OrderManager orders)
    {
        _orders = orders;
    }

    [HttpGet]
    public async Task<IActionResult> GetOrders(
        [FromQuery] string? status,
        [FromQuery(Name = "user_id")] Guid? userId,
        [FromQuery(Name = "date_from")] string? dateFrom,
        [FromQuery(Name = "date_to")] string? dateTo,
        [FromQuery] int page = 1,
        [FromQuery(Name = "per_page")] int perPage = 20,
        CancellationToken cancellationToken = default)
    {
        OrderStatus? filter = null;

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!OrderQueryParser.TryParseStatus(status, out var parsed))
            {
                return this.InvalidStatus();
            }

            filter = parsed;
        }

        if (!TryParseDate(dateFrom, out var from))
        {
            return this.InvalidDate();
        }

        if (!TryParseDate(dateTo, out var to))
        {
            return this.InvalidDate();
        }

        var result = await _orders.GetAdminListAsync(
            filter, userId, from, to, page, perPage, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : Problem(statusCode: result.StatusCode, detail: result.Error);
    }

    [HttpPut("{orderId:guid}/status")]
    public async Task<IActionResult> UpdateStatus(
        Guid orderId,
        [FromBody] UpdateOrderStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } adminUserId)
        {
            return Unauthorized();
        }

        var result = await _orders.UpdateStatusAsync(
            orderId, adminUserId, request, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : Problem(statusCode: result.StatusCode, detail: result.Error);
    }

    private static bool TryParseDate(string? value, out DateTimeOffset? parsed)
    {
        parsed = null;

        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        if (DateTimeOffset.TryParse(
                value,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out var date))
        {
            parsed = date;
            return true;
        }

        return false;
    }
}
