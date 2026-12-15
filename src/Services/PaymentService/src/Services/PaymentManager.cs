using Ecommerce.Contracts.Enums;
using Ecommerce.Contracts.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using PaymentService.Api.Contracts;
using PaymentService.Api.Data;
using PaymentService.Api.Entities;

namespace PaymentService.Api.Services;

/// <summary>
/// Payment use cases: initiation, verified Stripe webhook processing with dedupe,
/// and full/partial refunds. Card data is never stored; only Stripe identifiers
/// and the card's last four digits are retained.
/// </summary>
public sealed class PaymentManager
{
    private readonly PaymentDbContext _db;
    private readonly IPublishEndpoint _publisher;
    private readonly IStripeGateway _stripe;
    private readonly IStripeWebhookVerifier _verifier;
    private readonly ILogger<PaymentManager> _logger;

    public PaymentManager(
        PaymentDbContext db,
        IPublishEndpoint publisher,
        IStripeGateway stripe,
        IStripeWebhookVerifier verifier,
        ILogger<PaymentManager> logger)
    {
        _db = db;
        _publisher = publisher;
        _stripe = stripe;
        _verifier = verifier;
        _logger = logger;
    }

    public async Task<ServiceResult<InitiatePaymentResponse>> InitiateAsync(
        InitiatePaymentRequest request,
        CancellationToken cancellationToken)
    {
        var orderId = request.OrderId!.Value;
        var currency = (request.Currency ?? "USD").Trim().ToUpperInvariant();
        var amount = Math.Round(
            Math.Max(0m, request.Amount), 2, MidpointRounding.AwayFromZero);

        var existing = await _db.Payments
            .Where(payment =>
                payment.OrderId == orderId &&
                payment.Status != PaymentStatus.Failed)
            .OrderByDescending(payment => payment.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (existing is not null)
        {
            // Retried initiation returns the same intent so the client can finish paying.
            return ServiceResult<InitiatePaymentResponse>.Ok(ToInitiate(existing));
        }

        var now = DateTimeOffset.UtcNow;

        var payment = new Payment
        {
            OrderId = orderId,
            UserId = request.CustomerId ?? Guid.Empty,
            Amount = amount,
            Currency = currency,
            CreatedAt = now,
            UpdatedAt = now
        };

        if (amount == 0m)
        {
            // Fully discounted order: nothing to charge, so Stripe is never called.
            payment.Status = PaymentStatus.Succeeded;
            payment.Provider = "free";
            payment.SucceededAt = now;

            _db.Payments.Add(payment);
            await _db.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Recorded free payment {PaymentId} for order {OrderId}",
                payment.Id,
                orderId);

            return ServiceResult<InitiatePaymentResponse>.Ok(ToInitiate(payment));
        }

        StripeIntentResult intent;

        try
        {
            intent = await _stripe.CreatePaymentIntentAsync(
                orderId,
                request.CustomerId,
                amount,
                currency,
                request.PaymentMethodId,
                cancellationToken);
        }
        catch (StripeGatewayException exception)
        {
            _logger.LogWarning(
                exception,
                "Payment initiation failed for order {OrderId}",
                orderId);

            return ServiceResult<InitiatePaymentResponse>.Fail(
                503, "Stripe is unavailable. Please retry.");
        }

        payment.PaymentIntentId = intent.PaymentIntentId;
        payment.ClientSecret = intent.ClientSecret;
        payment.Last4 = intent.Last4;

        _db.Payments.Add(payment);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Initiated payment {PaymentId} ({PaymentIntentId}) for order {OrderId}",
            payment.Id,
            payment.PaymentIntentId,
            orderId);

        return ServiceResult<InitiatePaymentResponse>.Ok(ToInitiate(payment));
    }

    public async Task<ServiceResult<WebhookResponse>> HandleWebhookAsync(
        string payload,
        string? signature,
        CancellationToken cancellationToken)
    {
        StripeEventEnvelope envelope;

        try
        {
            envelope = _verifier.Verify(payload, signature);
        }
        catch (StripeSignatureException exception)
        {
            _logger.LogWarning(exception, "Rejected Stripe webhook");
            return ServiceResult<WebhookResponse>.Fail(400, "Invalid Stripe signature.");
        }

        var alreadyProcessed = await _db.StripeWebhookEvents
            .AnyAsync(
                item => item.StripeEventId == envelope.EventId,
                cancellationToken);

        if (alreadyProcessed)
        {
            _logger.LogInformation(
                "Duplicate Stripe event {EventId} ({EventType}) ignored",
                envelope.EventId,
                envelope.EventType);

            return ServiceResult<WebhookResponse>.Ok(
                new WebhookResponse("duplicate"));
        }

        var now = DateTimeOffset.UtcNow;

        _db.StripeWebhookEvents.Add(new StripeWebhookEvent
        {
            StripeEventId = envelope.EventId,
            EventType = envelope.EventType,
            ProcessedAt = now
        });

        switch (envelope.EventType)
        {
            case "payment_intent.succeeded":
                await ApplySucceededAsync(envelope, now, cancellationToken);
                break;

            case "payment_intent.payment_failed":
                await ApplyFailedAsync(envelope, now, cancellationToken);
                break;

            case "charge.refunded":
                await ApplyRefundedAsync(envelope, now, cancellationToken);
                break;

            default:
                _logger.LogInformation(
                    "Ignoring Stripe event {EventId} of type {EventType}",
                    envelope.EventId,
                    envelope.EventType);
                break;
        }

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Concurrent delivery of the same event lost the unique race; the other
            // request owns processing, so answer 200 to stop Stripe retrying.
            _logger.LogInformation(
                "Stripe event {EventId} ({EventType}) was already processed concurrently; acknowledging duplicate",
                envelope.EventId,
                envelope.EventType);

            return ServiceResult<WebhookResponse>.Ok(
                new WebhookResponse("duplicate"));
        }

        _logger.LogInformation(
            "Processed Stripe event {EventId} ({EventType})",
            envelope.EventId,
            envelope.EventType);

        return ServiceResult<WebhookResponse>.Ok(new WebhookResponse("processed"));
    }

    public async Task<ServiceResult<RefundPaymentResponse>> RefundAsync(
        RefundPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var intentId = request.PaymentIntentId!;

        var payment = await _db.Payments
            .Include(item => item.Refunds)
            .SingleOrDefaultAsync(
                item => item.PaymentIntentId == intentId,
                cancellationToken);

        if (payment is null)
        {
            return ServiceResult<RefundPaymentResponse>.Fail(
                404, "Payment not found.");
        }

        if (payment.Status is PaymentStatus.Pending or PaymentStatus.Failed)
        {
            return ServiceResult<RefundPaymentResponse>.Fail(
                409, "Payment has not succeeded yet.");
        }

        if (payment.Provider == "free" || payment.Amount == 0m)
        {
            // Nothing was charged, so there is nothing to refund.
            return ServiceResult<RefundPaymentResponse>.Ok(
                new RefundPaymentResponse(
                    Guid.Empty, "not_required", 0m, payment.Currency));
        }

        if (payment.Status == PaymentStatus.Refunded)
        {
            return ServiceResult<RefundPaymentResponse>.Fail(
                409, "Already fully refunded");
        }

        var settled = payment.Refunds
            .Where(refund => refund.Status != RefundStatus.Failed)
            .Sum(refund => refund.Amount);

        var remaining = Math.Round(
            payment.Amount - settled, 2, MidpointRounding.AwayFromZero);

        if (remaining <= 0m)
        {
            return ServiceResult<RefundPaymentResponse>.Fail(
                409, "Already fully refunded");
        }

        var amount = request.Amount is null
            ? remaining
            : Math.Round(
                request.Amount.Value, 2, MidpointRounding.AwayFromZero);

        if (amount <= 0m || amount > remaining)
        {
            return ServiceResult<RefundPaymentResponse>.Fail(
                422,
                $"Refund amount must be between 0.01 and {remaining:0.00}.");
        }

        var now = DateTimeOffset.UtcNow;

        var refund = new Refund
        {
            PaymentId = payment.Id,
            Amount = amount,
            Currency = payment.Currency,
            Reason = string.IsNullOrWhiteSpace(request.Reason)
                ? "order_cancelled"
                : request.Reason.Trim(),
            Status = RefundStatus.Pending,
            CreatedAt = now
        };

        _db.Refunds.Add(refund);
        await _db.SaveChangesAsync(cancellationToken);

        try
        {
            var result = await _stripe.CreateRefundAsync(
                intentId, amount, payment.Currency, refund.Reason, cancellationToken);

            refund.ProviderRefundId = result.RefundId;

            if (string.Equals(result.Status, "succeeded", StringComparison.OrdinalIgnoreCase))
            {
                await MarkRefundSucceededAsync(payment, refund, now, cancellationToken);
            }

            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (StripeGatewayException exception)
        {
            refund.Status = RefundStatus.Failed;

            await _db.SaveChangesAsync(cancellationToken);

            _logger.LogWarning(
                exception,
                "Refund failed for payment {PaymentId}",
                payment.Id);

            return ServiceResult<RefundPaymentResponse>.Fail(
                503, "Stripe refund failed. Please retry.");
        }

        _logger.LogInformation(
            "Requested {Amount} {Currency} refund for payment {PaymentId}",
            amount,
            payment.Currency,
            payment.Id);

        return ServiceResult<RefundPaymentResponse>.Ok(
            new RefundPaymentResponse(
                refund.Id,
                refund.Status == RefundStatus.Pending
                    ? "refund_pending"
                    : ToSnake(refund.Status),
                refund.Amount,
                refund.Currency));
    }

    private async Task ApplySucceededAsync(
        StripeEventEnvelope envelope,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(envelope.PaymentIntentId))
        {
            return;
        }

        var payment = await FindByIntentAsync(
            envelope.PaymentIntentId, cancellationToken);

        if (payment is null)
        {
            _logger.LogWarning(
                "payment_intent.succeeded for unknown intent {PaymentIntentId}",
                envelope.PaymentIntentId);
            return;
        }

        if (payment.Status is PaymentStatus.Succeeded
            or PaymentStatus.PartiallyRefunded
            or PaymentStatus.Refunded)
        {
            _logger.LogDebug(
                "payment_intent.succeeded already applied for intent {PaymentIntentId}",
                envelope.PaymentIntentId);

            return;
        }

        payment.Status = PaymentStatus.Succeeded;
        payment.SucceededAt ??= now;
        payment.UpdatedAt = now;
        payment.FailureReason = null;

        await _publisher.Publish(
            new PaymentSucceeded(
                payment.Id,
                payment.OrderId,
                payment.PaymentIntentId!,
                envelope.Amount > 0m ? envelope.Amount : payment.Amount,
                payment.Currency,
                payment.SucceededAt.Value),
            cancellationToken);
    }

    private async Task ApplyFailedAsync(
        StripeEventEnvelope envelope,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(envelope.PaymentIntentId))
        {
            return;
        }

        var payment = await FindByIntentAsync(
            envelope.PaymentIntentId, cancellationToken);

        if (payment is null)
        {
            _logger.LogWarning(
                "payment_intent.payment_failed for unknown intent {PaymentIntentId}",
                envelope.PaymentIntentId);
            return;
        }

        if (payment.Status != PaymentStatus.Pending)
        {
            _logger.LogDebug(
                "payment_intent.payment_failed ignored for intent {PaymentIntentId} in status {Status}",
                envelope.PaymentIntentId,
                payment.Status);

            return;
        }

        var reason = string.IsNullOrWhiteSpace(envelope.FailureReason)
            ? "card_declined"
            : envelope.FailureReason;

        payment.Status = PaymentStatus.Failed;
        payment.FailedAt = now;
        payment.UpdatedAt = now;
        payment.FailureReason = reason;

        await _publisher.Publish(
            new PaymentFailed(
                payment.Id,
                payment.OrderId,
                payment.PaymentIntentId!,
                reason,
                now),
            cancellationToken);
    }

    private async Task ApplyRefundedAsync(
        StripeEventEnvelope envelope,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(envelope.PaymentIntentId))
        {
            return;
        }

        var payment = await FindByIntentAsync(
            envelope.PaymentIntentId, cancellationToken);

        if (payment is null)
        {
            _logger.LogWarning(
                "charge.refunded for unknown intent {PaymentIntentId}",
                envelope.PaymentIntentId);
            return;
        }

        foreach (var refundEnvelope in envelope.Refunds.Count > 0
                     ? envelope.Refunds
                     : payment.Refunds
                         .Where(item => item.Status == RefundStatus.Pending &&
                             !string.IsNullOrWhiteSpace(item.ProviderRefundId))
                         .Select(item => new StripeRefundEnvelope(
                             item.ProviderRefundId!, item.Amount, item.Currency))
                         .ToList())
        {
            var refund = payment.Refunds.FirstOrDefault(
                item => item.ProviderRefundId == refundEnvelope.RefundId);

            if (refund is null)
            {
                refund = new Refund
                {
                    PaymentId = payment.Id,
                    ProviderRefundId = refundEnvelope.RefundId,
                    Amount = refundEnvelope.Amount,
                    Currency = string.IsNullOrWhiteSpace(refundEnvelope.Currency)
                        ? payment.Currency
                        : refundEnvelope.Currency.ToUpperInvariant(),
                    Reason = "stripe",
                    CreatedAt = now
                };

                payment.Refunds.Add(refund);
            }
            else if (refund.Status == RefundStatus.Succeeded)
            {
                continue;
            }

            await MarkRefundSucceededAsync(
                payment, refund, now, cancellationToken);
        }
    }

    private async Task MarkRefundSucceededAsync(
        Payment payment,
        Refund refund,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        refund.Status = RefundStatus.Succeeded;
        refund.CompletedAt = now;

        var refunded = payment.Refunds
            .Where(item => item.Status == RefundStatus.Succeeded)
            .Sum(item => item.Amount);

        payment.Status = refunded >= payment.Amount
            ? PaymentStatus.Refunded
            : PaymentStatus.PartiallyRefunded;
        payment.UpdatedAt = now;

        await _publisher.Publish(
            new PaymentRefunded(
                payment.Id,
                payment.OrderId,
                refund.ProviderRefundId ?? refund.Id.ToString(),
                refund.Amount,
                refund.Currency,
                now),
            cancellationToken);
    }

    private Task<Payment?> FindByIntentAsync(
        string paymentIntentId,
        CancellationToken cancellationToken) =>
        _db.Payments
            .Include(payment => payment.Refunds)
            .SingleOrDefaultAsync(
                payment => payment.PaymentIntentId == paymentIntentId,
                cancellationToken);

    private static InitiatePaymentResponse ToInitiate(Payment payment) =>
        new(
            payment.Id,
            payment.Provider == "free" ? "free" : ToSnake(payment.Status),
            payment.PaymentIntentId,
            payment.ClientSecret,
            payment.Amount,
            payment.Currency,
            payment.Last4);

    private static string ToSnake<TEnum>(TEnum value)
        where TEnum : struct, Enum =>
        System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(
            value.ToString());
}
