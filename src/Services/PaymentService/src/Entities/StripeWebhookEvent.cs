namespace PaymentService.Api.Entities;

/// <summary>
/// Idempotency ledger of processed Stripe webhook events, keyed by Stripe's
/// globally unique event id. A duplicate delivery finds the row and returns 200.
/// </summary>
public sealed class StripeWebhookEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string StripeEventId { get; set; } = string.Empty;

    public string EventType { get; set; } = string.Empty;

    public DateTimeOffset ProcessedAt { get; set; } = DateTimeOffset.UtcNow;
}
