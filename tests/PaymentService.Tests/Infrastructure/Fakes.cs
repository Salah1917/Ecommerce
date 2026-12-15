using PaymentService.Api.Services;

namespace PaymentService.Tests.Infrastructure;

/// <summary>
/// Stripe stand-in. Tests can force an outage and choose the immediate refund
/// status; no network calls are made.
/// </summary>
public sealed class FakeStripeGateway : IStripeGateway
{
    public bool Unavailable { get; set; }

    public int InitiateCalls { get; private set; }

    public int RefundCalls { get; private set; }

    public string RefundStatus { get; set; } = "pending";

    public decimal? LastRefundAmount { get; private set; }

    public string LastRefundId { get; private set; } = string.Empty;

    public Task<StripeIntentResult> CreatePaymentIntentAsync(
        Guid orderId,
        Guid? userId,
        decimal amount,
        string currency,
        string? paymentMethodId,
        CancellationToken cancellationToken)
    {
        InitiateCalls++;

        if (Unavailable)
        {
            throw new StripeGatewayException("Simulated Stripe outage.");
        }

        return Task.FromResult(new StripeIntentResult(
            $"pi_{Guid.NewGuid():N}",
            $"cs_test_{Guid.NewGuid():N}",
            "4242"));
    }

    public Task<StripeRefundResult> CreateRefundAsync(
        string paymentIntentId,
        decimal amount,
        string currency,
        string? reason,
        CancellationToken cancellationToken)
    {
        RefundCalls++;
        LastRefundAmount = amount;

        if (Unavailable)
        {
            throw new StripeGatewayException("Simulated Stripe outage.");
        }

        LastRefundId = $"re_{Guid.NewGuid():N}";

        return Task.FromResult(new StripeRefundResult(LastRefundId, RefundStatus));
    }
}

/// <summary>
/// Signature verifier stand-in. Any request carrying
/// <see cref="ValidSignature"/> returns <see cref="NextEvent"/>.
/// </summary>
public sealed class FakeStripeWebhookVerifier : IStripeWebhookVerifier
{
    public const string ValidSignature = "t=1,v1=integration-test-signature";

    public StripeEventEnvelope? NextEvent { get; set; }

    public string? LastPayload { get; private set; }

    public StripeEventEnvelope Verify(string payload, string? signature)
    {
        LastPayload = payload;

        if (!string.Equals(signature, ValidSignature, StringComparison.Ordinal))
        {
            throw new StripeSignatureException("Invalid signature.");
        }

        return NextEvent ?? throw new StripeSignatureException(
            "No event configured for this test.");
    }
}
