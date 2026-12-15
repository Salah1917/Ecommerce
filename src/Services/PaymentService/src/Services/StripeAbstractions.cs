namespace PaymentService.Api.Services;

/// <summary>
/// Raised when Stripe cannot be reached or rejects a request. Callers map it to 503.
/// </summary>
public sealed class StripeGatewayException : Exception
{
    public StripeGatewayException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}

/// <summary>
/// Raised when a webhook payload fails Stripe signature verification. Callers map
/// it to 400 without processing the event.
/// </summary>
public sealed class StripeSignatureException : Exception
{
    public StripeSignatureException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}

public sealed record StripeIntentResult(
    string PaymentIntentId,
    string? ClientSecret,
    string? Last4);

public sealed record StripeRefundResult(string RefundId, string Status);

public sealed record StripeRefundEnvelope(
    string RefundId,
    decimal Amount,
    string Currency);

/// <summary>
/// Verified projection of a Stripe webhook payload. Only the fields the Payment
/// Manager needs are retained; raw payloads are never persisted.
/// </summary>
public sealed record StripeEventEnvelope(
    string EventId,
    string EventType,
    string? PaymentIntentId,
    decimal Amount,
    string? Currency,
    string? FailureReason,
    IReadOnlyList<StripeRefundEnvelope> Refunds);

/// <summary>
/// The subset of Stripe the service uses. Abstracted so integration tests can run
/// without network access.
/// </summary>
public interface IStripeGateway
{
    Task<StripeIntentResult> CreatePaymentIntentAsync(
        Guid orderId,
        Guid? userId,
        decimal amount,
        string currency,
        string? paymentMethodId,
        CancellationToken cancellationToken);

    Task<StripeRefundResult> CreateRefundAsync(
        string paymentIntentId,
        decimal amount,
        string currency,
        string? reason,
        CancellationToken cancellationToken);
}

public interface IStripeWebhookVerifier
{
    /// <summary>
    /// Verifies the signature and returns the decoded event.
    /// </summary>
    /// <exception cref="StripeSignatureException">Signature is missing or invalid.</exception>
    StripeEventEnvelope Verify(string payload, string? signature);
}
