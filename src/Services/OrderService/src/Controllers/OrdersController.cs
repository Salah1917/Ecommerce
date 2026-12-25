using Ecommerce.Contracts.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrderService.Api.Contracts;
using OrderService.Api.Services;

namespace OrderService.Api.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize]
public sealed class OrdersController : ControllerBase
{
    private const string IdempotencyHeader = "Idempotency-Key";

    private readonly OrderManager _orders;

    public OrdersController(OrderManager orders)
    {
        _orders = orders;
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId)
        {
            return Unauthorized();
        }

        var idempotencyKey = Request.Headers.TryGetValue(
            IdempotencyHeader, out var header)
            ? header.ToString()
            : null;

        var result = await _orders.CreateAsync(
            userId, request, idempotencyKey, cancellationToken);

        if (result.Succeeded)
        {
            return StatusCode(result.StatusCode, result.Value);
        }

        if (result.StatusCode == StatusCodes.Status409Conflict)
        {
            return Conflict(new StockUnavailableResponse(
                result.UnavailableItems ?? []));
        }

        return Problem(statusCode: result.StatusCode, detail: result.Error);
    }

    [HttpGet]
    public async Task<IActionResult> GetHistory(
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery(Name = "per_page")] int perPage = 20,
        CancellationToken cancellationToken = default)
    {
        if (User.GetUserId() is not { } userId)
        {
            return Unauthorized();
        }

        OrderStatus? filter = null;

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!OrderQueryParser.TryParseStatus(status, out var parsed))
            {
                return this.InvalidStatus();
            }

            filter = parsed;
        }

        var result = await _orders.GetHistoryAsync(
            userId, filter, page, perPage, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : Problem(statusCode: result.StatusCode, detail: result.Error);
    }

    [HttpGet("{orderId:guid}")]
    public async Task<IActionResult> GetById(
        Guid orderId,
        CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId)
        {
            return Unauthorized();
        }

        var isAdmin = User.IsInRole("admin");

        var result = await _orders.GetDetailAsync(
            userId, orderId, isAdmin, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : Problem(statusCode: result.StatusCode, detail: result.Error);
    }
}
