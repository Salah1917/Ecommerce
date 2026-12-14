namespace Ecommerce.Contracts.Events;

/// <summary>
/// Published by the Payment Service after a verified Stripe webhook confirms a successful payment.
/// </summary>
public sealed record PaymentSucceeded(
    Guid PaymentId,
    Guid OrderId,
    string PaymentIntentId,
    decimal Amount,
    string Currency,
    DateTimeOffset SucceededAt);

/// <summary>
/// Published by the Payment Service after a verified Stripe webhook reports a failed payment.
/// </summary>
public sealed record PaymentFailed(
    Guid PaymentId,
    Guid OrderId,
    string PaymentIntentId,
    string Reason,
    DateTimeOffset FailedAt);

/// <summary>
/// Published by the Payment Service when a refund is confirmed by Stripe.
/// </summary>
public sealed record PaymentRefunded(
    Guid PaymentId,
    Guid OrderId,
    string RefundId,
    decimal Amount,
    string Currency,
    DateTimeOffset RefundedAt);
