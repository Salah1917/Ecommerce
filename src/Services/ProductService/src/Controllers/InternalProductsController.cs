using Ecommerce.ServiceDefaults.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductService.Api.Contracts;
using ProductService.Api.Services;

namespace ProductService.Api.Controllers;

/// <summary>
/// Service-to-service catalog and stock endpoints. Never routed through the gateway.
/// </summary>
[ApiController]
[Route("api/internal/products")]
[Authorize(
    Policy = InternalApiKeyDefaults.Policy,
    AuthenticationSchemes = InternalApiKeyDefaults.Scheme)]
public sealed class InternalProductsController : ControllerBase
{
    private readonly StockManager _stock;

    public InternalProductsController(StockManager stock)
    {
        _stock = stock;
    }

    [HttpPost("stock/reserve")]
    public async Task<IActionResult> Reserve(
        [FromBody] StockReserveRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _stock.ReserveAsync(request, cancellationToken);

        if (result.StatusCode == StatusCodes.Status201Created)
        {
            return StatusCode(
                StatusCodes.Status201Created, result.Reservation);
        }

        if (result.StatusCode == StatusCodes.Status409Conflict)
        {
            return Conflict(new StockConflictResponse(
                result.UnavailableItems ?? []));
        }

        return Problem(statusCode: result.StatusCode, detail: result.Error);
    }

    [HttpPost("stock/release")]
    public async Task<IActionResult> Release(
        [FromBody] StockReleaseRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _stock.ReleaseAsync(
            request.OrderId, request.ReservationId, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : Problem(statusCode: result.StatusCode, detail: result.Error);
    }

    [HttpPost("stock/commit")]
    public async Task<IActionResult> Commit(
        [FromBody] StockCommitRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _stock.CommitAsync(
            request.OrderId, request.ReservationId, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : Problem(statusCode: result.StatusCode, detail: result.Error);
    }

    [HttpPost("stock/restock")]
    public async Task<IActionResult> Restock(
        [FromBody] StockRestockRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _stock.RestockAsync(
            request.OrderId, request.ReservationId, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : Problem(statusCode: result.StatusCode, detail: result.Error);
    }

    [HttpGet("variants")]
    public async Task<IActionResult> LookupVariants(
        [FromQuery] string? ids,
        CancellationToken cancellationToken)
    {
        var parsed = new List<Guid>();

        if (!string.IsNullOrWhiteSpace(ids))
        {
            foreach (var value in ids.Split(
                         [',', ';'],
                         StringSplitOptions.RemoveEmptyEntries |
                         StringSplitOptions.TrimEntries))
            {
                if (!Guid.TryParse(value, out var id))
                {
                    return Problem(
                        statusCode: StatusCodes.Status422UnprocessableEntity,
                        detail: "ids must be a comma-separated list of GUIDs.");
                }

                parsed.Add(id);
            }
        }

        if (parsed.Count > 100)
        {
            return Problem(
                statusCode: StatusCodes.Status422UnprocessableEntity,
                detail: "At most 100 variant ids may be requested.");
        }

        return Ok(await _stock.LookupVariantsAsync(parsed, cancellationToken));
    }
}
