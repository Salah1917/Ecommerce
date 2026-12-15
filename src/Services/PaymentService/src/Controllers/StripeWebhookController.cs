using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PaymentService.Api.Services;

namespace PaymentService.Api.Controllers;

/// <summary>
/// Public Stripe webhook. Authentication is Stripe's signature over the raw body,
/// so no JWT or internal API key is required.
/// </summary>
[ApiController]
[Route("api/payments")]
[AllowAnonymous]
public sealed class StripeWebhookController : ControllerBase
{
    private const string SignatureHeader = "Stripe-Signature";

    private readonly PaymentManager _payments;

    public StripeWebhookController(PaymentManager payments)
    {
        _payments = payments;
    }

    [HttpPost("webhook")]
    public async Task<IActionResult> Receive(CancellationToken cancellationToken)
    {
        string payload;

        using (var reader = new StreamReader(Request.Body))
        {
            payload = await reader.ReadToEndAsync(cancellationToken);
        }

        var signature = Request.Headers.TryGetValue(SignatureHeader, out var header)
            ? header.ToString()
            : null;

        var result = await _payments.HandleWebhookAsync(
            payload, signature, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : Problem(statusCode: result.StatusCode, detail: result.Error);
    }
}
