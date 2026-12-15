using Ecommerce.ServiceDefaults.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PaymentService.Api.Contracts;
using PaymentService.Api.Services;

namespace PaymentService.Api.Controllers;

/// <summary>
/// Internal payment endpoints called by the Order Service. Never exposed by the gateway.
/// </summary>
[ApiController]
[Route("api/payments")]
[Authorize(
    Policy = InternalApiKeyDefaults.Policy,
    AuthenticationSchemes = InternalApiKeyDefaults.Scheme)]
public sealed class PaymentsController : ControllerBase
{
    private readonly PaymentManager _payments;

    public PaymentsController(PaymentManager payments)
    {
        _payments = payments;
    }

    [HttpPost("initiate")]
    public async Task<IActionResult> Initiate(
        [FromBody] InitiatePaymentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _payments.InitiateAsync(request, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : Problem(statusCode: result.StatusCode, detail: result.Error);
    }

    [HttpPost("refund")]
    public async Task<IActionResult> Refund(
        [FromBody] RefundPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _payments.RefundAsync(request, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : Problem(statusCode: result.StatusCode, detail: result.Error);
    }
}
