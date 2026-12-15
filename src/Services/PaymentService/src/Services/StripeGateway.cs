using System.Globalization;
using Microsoft.Extensions.Options;
using Stripe;

namespace PaymentService.Api.Services;

public sealed class StripeOptions
{
    public const string SectionName = "Stripe";

    public string SecretKey { get; set; } = string.Empty;

    public string WebhookSecret { get; set; } = string.Empty;
}

/// <summary>
/// Stripe-backed implementation. Amounts are converted to the smallest currency
/// unit only at the boundary; the rest of the service works in decimal currency.
/// </summary>
public sealed class StripeGateway : IStripeGateway
{
    private readonly ILogger<StripeGateway> _logger;

    public StripeGateway(IOptions<StripeOptions> options, ILogger<StripeGateway> logger)
    {
        _logger = logger;
        StripeConfiguration.ApiKey = options.Value.SecretKey;
    }

    public async Task<StripeIntentResult> CreatePaymentIntentAsync(
        Guid orderId,
        Guid? userId,
        decimal amount,
        string currency,
        string? paymentMethodId,
        CancellationToken cancellationToken)
    {
        try
        {
            var service = new PaymentIntentService();

            var intent = await service.CreateAsync(
                new PaymentIntentCreateOptions
                {
                    Amount = ToMinorUnits(amount),
                    Currency = currency.ToLowerInvariant(),
                    AutomaticPaymentMethods =
                        new PaymentIntentAutomaticPaymentMethodsOptions
                        {
                            Enabled = true
                        },
                    PaymentMethod = string.IsNullOrWhiteSpace(paymentMethodId)
                        ? null
                        : paymentMethodId,
                    Confirm = false,
                    Metadata = new Dictionary<string, string>
                    {
                        ["order_id"] = orderId.ToString(),
                        ["user_id"] = userId?.ToString() ?? string.Empty
                    }
                },
                cancellationToken: cancellationToken);

            return new StripeIntentResult(
                intent.Id,
                intent.ClientSecret,
                await TryResolveLast4Async(intent, paymentMethodId, cancellationToken));
        }
        catch (StripeException exception)
        {
            _logger.LogWarning(
                exception,
                "Stripe rejected payment intent creation for order {OrderId}",
                orderId);

            throw new StripeGatewayException(
                "Stripe is unavailable.", exception);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning(
                exception,
                "Stripe was unreachable while creating payment intent for order {OrderId}",
                orderId);

            throw new StripeGatewayException(
                "Stripe is unreachable.", exception);
        }
    }

    public async Task<StripeRefundResult> CreateRefundAsync(
        string paymentIntentId,
        decimal amount,
        string currency,
        string? reason,
        CancellationToken cancellationToken)
    {
        try
        {
            var service = new RefundService();

            var refund = await service.CreateAsync(
                new RefundCreateOptions
                {
                    PaymentIntent = paymentIntentId,
                    Amount = ToMinorUnits(amount),
                    Reason = "requested_by_customer",
                    Metadata = new Dictionary<string, string>
                    {
                        ["reason"] = reason ?? string.Empty
                    }
                },
                cancellationToken: cancellationToken);

            return new StripeRefundResult(refund.Id, refund.Status);
        }
        catch (StripeException exception)
        {
            _logger.LogWarning(
                exception,
                "Stripe rejected refund for payment intent {PaymentIntentId}",
                paymentIntentId);

            throw new StripeGatewayException(
                "Stripe refund failed.", exception);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning(
                exception,
                "Stripe was unreachable while refunding {PaymentIntentId}",
                paymentIntentId);

            throw new StripeGatewayException(
                "Stripe is unreachable.", exception);
        }
    }

    private static async Task<string?> TryResolveLast4Async(
        PaymentIntent intent,
        string? paymentMethodId,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(intent.PaymentMethod?.Card?.Last4))
        {
            return intent.PaymentMethod.Card.Last4;
        }

        if (string.IsNullOrWhiteSpace(paymentMethodId))
        {
            return null;
        }

        try
        {
            var method = await new PaymentMethodService().GetAsync(
                paymentMethodId, cancellationToken: cancellationToken);

            return method.Card?.Last4;
        }
        catch (StripeException)
        {
            // Display metadata is optional; never fail a payment for it.
            return null;
        }
    }

    private static long ToMinorUnits(decimal amount) =>
        (long)Math.Round(
            amount * 100m,
            MidpointRounding.AwayFromZero);

    internal static decimal FromMinorUnits(long amount) =>
        amount / 100m;
}

/// <summary>
/// Verifies the <c>Stripe-Signature</c> header and projects the event payload
/// into the small envelope the Payment Manager understands.
/// </summary>
public sealed class StripeWebhookVerifier : IStripeWebhookVerifier
{
    private readonly StripeOptions _options;
    private readonly ILogger<StripeWebhookVerifier> _logger;

    public StripeWebhookVerifier(
        IOptions<StripeOptions> options,
        ILogger<StripeWebhookVerifier> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public StripeEventEnvelope Verify(string payload, string? signature)
    {
        if (string.IsNullOrWhiteSpace(signature))
        {
            throw new StripeSignatureException("Missing Stripe-Signature header.");
        }

        Event stripeEvent;

        try
        {
            stripeEvent = EventUtility.ConstructEvent(
                payload,
                signature,
                _options.WebhookSecret,
                throwOnApiVersionMismatch: false);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Rejected Stripe webhook with an invalid signature or payload");

            throw new StripeSignatureException(
                "Invalid Stripe signature.", exception);
        }

        return stripeEvent.Data.Object switch
        {
            PaymentIntent intent => new StripeEventEnvelope(
                stripeEvent.Id,
                stripeEvent.Type,
                intent.Id,
                StripeGateway.FromMinorUnits(intent.AmountReceived > 0
                    ? intent.AmountReceived
                    : intent.Amount),
                intent.Currency,
                intent.LastPaymentError?.Message,
                []),
            Charge charge => new StripeEventEnvelope(
                stripeEvent.Id,
                stripeEvent.Type,
                charge.PaymentIntentId,
                StripeGateway.FromMinorUnits(charge.AmountRefunded),
                charge.Currency,
                null,
                charge.Refunds?.Data
                    .Select(refund => new StripeRefundEnvelope(
                        refund.Id,
                        StripeGateway.FromMinorUnits(refund.Amount),
                        refund.Currency))
                    .ToList() ?? []),
            _ => new StripeEventEnvelope(
                stripeEvent.Id,
                stripeEvent.Type,
                null,
                0m,
                null,
                null,
                [])
        };
    }
}
