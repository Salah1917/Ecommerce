using System.Net;
using Ecommerce.Contracts.Enums;
using Ecommerce.Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PaymentService.Api.Data;
using PaymentService.Api.Entities;
using PaymentService.Api.Services;
using PaymentService.Tests.Infrastructure;
using Xunit;

namespace PaymentService.Tests;

public sealed class PaymentFlowTests
{
    private static readonly Guid UserId =
        Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task Zero_amount_marks_payment_free_without_stripe()
    {
        using var factory = new PaymentApiFactory();
        var client = new PaymentTestClient(factory);
        var orderId = Guid.NewGuid();

        var response = await client.InitiateAsync(new
        {
            order_id = orderId,
            amount = 0m,
            currency = "usd",
            customer_id = UserId
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = (await client.ReadAsync<InitiatePaymentBody>(response))!;

        Assert.Equal("free", body.Status);
        Assert.Null(body.PaymentIntentId);
        Assert.Null(body.ClientSecret);
        Assert.Equal(0, factory.Stripe.InitiateCalls);

        var payment = await FindPaymentAsync(factory, orderId);

        Assert.NotNull(payment);
        Assert.Equal(PaymentStatus.Succeeded, payment!.Status);
        Assert.Equal("free", payment.Provider);
        Assert.NotNull(payment.SucceededAt);
    }

    [Fact]
    public async Task Initiate_creates_stripe_intent_and_stores_display_safe_fields()
    {
        using var factory = new PaymentApiFactory();
        var client = new PaymentTestClient(factory);
        var orderId = Guid.NewGuid();

        var response = await client.InitiateAsync(new
        {
            order_id = orderId,
            amount = 125.50m,
            currency = "usd",
            customer_id = UserId,
            payment_method_id = "pm_card_visa"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = (await client.ReadAsync<InitiatePaymentBody>(response))!;

        Assert.Equal("pending", body.Status);
        Assert.StartsWith("pi_", body.PaymentIntentId);
        Assert.StartsWith("cs_test_", body.ClientSecret);
        Assert.Equal("4242", body.Last4);
        Assert.Equal(125.50m, body.Amount);
        Assert.Equal(1, factory.Stripe.InitiateCalls);

        var payment = await FindPaymentAsync(factory, orderId);

        Assert.NotNull(payment);
        Assert.Equal(body.PaymentIntentId, payment!.PaymentIntentId);
        Assert.Equal("4242", payment.Last4);
    }

    [Fact]
    public async Task Repeated_initiate_returns_the_same_payment()
    {
        using var factory = new PaymentApiFactory();
        var client = new PaymentTestClient(factory);
        var orderId = Guid.NewGuid();

        var first = await client.InitiateAsync(new
        {
            order_id = orderId,
            amount = 30m,
            currency = "USD",
            customer_id = UserId
        });

        var second = await client.InitiateAsync(new
        {
            order_id = orderId,
            amount = 30m,
            currency = "USD",
            customer_id = UserId
        });

        var firstBody = (await client.ReadAsync<InitiatePaymentBody>(first))!;
        var secondBody = (await client.ReadAsync<InitiatePaymentBody>(second))!;

        Assert.Equal(firstBody.PaymentId, secondBody.PaymentId);
        Assert.Equal(firstBody.PaymentIntentId, secondBody.PaymentIntentId);
        Assert.Equal(1, factory.Stripe.InitiateCalls);
    }

    [Fact]
    public async Task Stripe_outage_returns_503_and_creates_no_payment()
    {
        using var factory = new PaymentApiFactory();
        factory.Stripe.Unavailable = true;

        var client = new PaymentTestClient(factory);
        var orderId = Guid.NewGuid();

        var response = await client.InitiateAsync(new
        {
            order_id = orderId,
            amount = 50m,
            currency = "USD",
            customer_id = UserId
        });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);

        var payment = await FindPaymentAsync(factory, orderId);

        Assert.Null(payment);
    }

    [Fact]
    public async Task Initiate_requires_internal_api_key()
    {
        using var factory = new PaymentApiFactory();
        var client = new PaymentTestClient(factory);

        var response = await client.InitiateAsync(
            new
            {
                order_id = Guid.NewGuid(),
                amount = 10m,
                currency = "USD"
            },
            internalApiKey: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Succeeded_webhook_marks_paid_and_publishes_once()
    {
        using var factory = new PaymentApiFactory();
        var client = new PaymentTestClient(factory);
        var (orderId, intentId) = await InitiateAsync(factory, client, 80m);

        factory.Verifier.NextEvent = new StripeEventEnvelope(
            "evt_succeeded_1",
            "payment_intent.succeeded",
            intentId,
            80m,
            "usd",
            null,
            []);

        var first = await client.PostWebhookAsync(
            new { id = "evt_succeeded_1", type = "payment_intent.succeeded" },
            FakeStripeWebhookVerifier.ValidSignature);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await client.PostWebhookAsync(
            new { id = "evt_succeeded_1", type = "payment_intent.succeeded" },
            FakeStripeWebhookVerifier.ValidSignature);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var duplicate = (await client.ReadAsync<WebhookBody>(second))!;
        Assert.Equal("duplicate", duplicate.Status);

        var payment = await FindPaymentAsync(factory, orderId);

        Assert.Equal(PaymentStatus.Succeeded, payment!.Status);
        Assert.NotNull(payment.SucceededAt);

        var published = factory.Publisher.MessagesOf<PaymentSucceeded>().ToList();

        Assert.Single(published);
        Assert.Equal(orderId, published[0].OrderId);
        Assert.Equal(intentId, published[0].PaymentIntentId);
        Assert.Equal(80m, published[0].Amount);

        var ledger = await CountWebhookEventsAsync(factory);
        Assert.Equal(1, ledger);
    }

    [Fact]
    public async Task Failed_webhook_marks_failed_and_publishes_failure()
    {
        using var factory = new PaymentApiFactory();
        var client = new PaymentTestClient(factory);
        var (orderId, intentId) = await InitiateAsync(factory, client, 45m);

        factory.Verifier.NextEvent = new StripeEventEnvelope(
            "evt_failed_1",
            "payment_intent.payment_failed",
            intentId,
            0m,
            "usd",
            "Your card was declined.",
            []);

        var response = await client.PostWebhookAsync(
            new { id = "evt_failed_1", type = "payment_intent.payment_failed" },
            FakeStripeWebhookVerifier.ValidSignature);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payment = await FindPaymentAsync(factory, orderId);

        Assert.Equal(PaymentStatus.Failed, payment!.Status);
        Assert.Equal("Your card was declined.", payment.FailureReason);

        var published = factory.Publisher.MessagesOf<PaymentFailed>().ToList();

        Assert.Single(published);
        Assert.Equal(orderId, published[0].OrderId);
        Assert.Equal("Your card was declined.", published[0].Reason);
    }

    [Fact]
    public async Task Invalid_signature_is_rejected_without_processing()
    {
        using var factory = new PaymentApiFactory();
        var client = new PaymentTestClient(factory);
        var (orderId, intentId) = await InitiateAsync(factory, client, 60m);

        factory.Verifier.NextEvent = new StripeEventEnvelope(
            "evt_forged",
            "payment_intent.succeeded",
            intentId,
            60m,
            "usd",
            null,
            []);

        var response = await client.PostWebhookAsync(
            new { id = "evt_forged", type = "payment_intent.succeeded" },
            signature: "t=1,v1=forged");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var payment = await FindPaymentAsync(factory, orderId);

        Assert.Equal(PaymentStatus.Pending, payment!.Status);
        Assert.Empty(factory.Publisher.MessagesOf<PaymentSucceeded>());
        Assert.Equal(0, await CountWebhookEventsAsync(factory));
    }

    [Fact]
    public async Task Full_refund_completes_via_webhook_and_then_conflicts()
    {
        using var factory = new PaymentApiFactory();
        var client = new PaymentTestClient(factory);
        var (orderId, intentId) = await InitiateAsync(factory, client, 100m);

        await SucceedAsync(client, factory, intentId, 100m, "evt_paid_full");

        var refund = await client.RefundAsync(new
        {
            payment_intent_id = intentId,
            reason = "customer_cancelled"
        });

        Assert.Equal(HttpStatusCode.OK, refund.StatusCode);

        var refundBody = (await client.ReadAsync<RefundPaymentBody>(refund))!;

        Assert.Equal("refund_pending", refundBody.Status);
        Assert.Equal(100m, refundBody.Amount);
        Assert.Equal(1, factory.Stripe.RefundCalls);
        Assert.Equal(100m, factory.Stripe.LastRefundAmount);

        factory.Verifier.NextEvent = new StripeEventEnvelope(
            "evt_refunded_full",
            "charge.refunded",
            intentId,
            100m,
            "usd",
            null,
            [new StripeRefundEnvelope(factory.Stripe.LastRefundId, 100m, "usd")]);

        var webhook = await client.PostWebhookAsync(
            new { id = "evt_refunded_full", type = "charge.refunded" },
            FakeStripeWebhookVerifier.ValidSignature);

        Assert.Equal(HttpStatusCode.OK, webhook.StatusCode);

        var payment = await FindPaymentAsync(factory, orderId);

        Assert.Equal(PaymentStatus.Refunded, payment!.Status);

        var published = factory.Publisher.MessagesOf<PaymentRefunded>().ToList();

        Assert.Single(published);
        Assert.Equal(orderId, published[0].OrderId);
        Assert.Equal(100m, published[0].Amount);

        var again = await client.RefundAsync(new
        {
            payment_intent_id = intentId
        });

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        var problem = (await client.ReadAsync<ProblemBody>(again))!;

        Assert.Equal("Already fully refunded", problem.Detail);
    }

    [Fact]
    public async Task Partial_refunds_accumulate_until_fully_refunded()
    {
        using var factory = new PaymentApiFactory();
        var client = new PaymentTestClient(factory);
        var (orderId, intentId) = await InitiateAsync(factory, client, 100m);

        await SucceedAsync(client, factory, intentId, 100m, "evt_paid_partial");

        var firstRefund = await client.RefundAsync(new
        {
            payment_intent_id = intentId,
            amount = 40m,
            reason = "partial_item_return"
        });

        Assert.Equal(HttpStatusCode.OK, firstRefund.StatusCode);
        Assert.Equal(40m, factory.Stripe.LastRefundAmount);

        factory.Verifier.NextEvent = new StripeEventEnvelope(
            "evt_refunded_40",
            "charge.refunded",
            intentId,
            40m,
            "usd",
            null,
            [new StripeRefundEnvelope(factory.Stripe.LastRefundId, 40m, "usd")]);

        await client.PostWebhookAsync(
            new { id = "evt_refunded_40", type = "charge.refunded" },
            FakeStripeWebhookVerifier.ValidSignature);

        var partiallyRefunded = await FindPaymentAsync(factory, orderId);

        Assert.Equal(PaymentStatus.PartiallyRefunded, partiallyRefunded!.Status);

        var secondRefund = await client.RefundAsync(new
        {
            payment_intent_id = intentId
        });

        Assert.Equal(HttpStatusCode.OK, secondRefund.StatusCode);
        Assert.Equal(60m, factory.Stripe.LastRefundAmount);

        factory.Verifier.NextEvent = new StripeEventEnvelope(
            "evt_refunded_60",
            "charge.refunded",
            intentId,
            100m,
            "usd",
            null,
            [new StripeRefundEnvelope(factory.Stripe.LastRefundId, 60m, "usd")]);

        await client.PostWebhookAsync(
            new { id = "evt_refunded_60", type = "charge.refunded" },
            FakeStripeWebhookVerifier.ValidSignature);

        var fullyRefunded = await FindPaymentAsync(factory, orderId);

        Assert.Equal(PaymentStatus.Refunded, fullyRefunded!.Status);
        Assert.Equal(2, factory.Publisher.MessagesOf<PaymentRefunded>().Count());
    }

    [Fact]
    public async Task Refund_over_remaining_balance_is_rejected()
    {
        using var factory = new PaymentApiFactory();
        var client = new PaymentTestClient(factory);
        var (orderId, intentId) = await InitiateAsync(factory, client, 25m);

        await SucceedAsync(client, factory, intentId, 25m, "evt_paid_over");

        var response = await client.RefundAsync(new
        {
            payment_intent_id = intentId,
            amount = 30m
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(0, factory.Stripe.RefundCalls);

        var payment = await FindPaymentAsync(factory, orderId);
        Assert.Equal(PaymentStatus.Succeeded, payment!.Status);
    }

    [Fact]
    public async Task Refund_requires_internal_api_key()
    {
        using var factory = new PaymentApiFactory();
        var client = new PaymentTestClient(factory);

        var response = await client.RefundAsync(
            new { payment_intent_id = "pi_unknown" },
            internalApiKey: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Stripe_refund_outage_returns_503_and_marks_refund_failed()
    {
        using var factory = new PaymentApiFactory();
        var client = new PaymentTestClient(factory);
        var (orderId, intentId) = await InitiateAsync(factory, client, 70m);

        await SucceedAsync(client, factory, intentId, 70m, "evt_paid_outage");

        factory.Stripe.Unavailable = true;

        var response = await client.RefundAsync(new
        {
            payment_intent_id = intentId
        });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
        var refund = await db.Refunds.SingleAsync();

        Assert.Equal(RefundStatus.Failed, refund.Status);

        var payment = await FindPaymentAsync(factory, orderId);
        Assert.Equal(PaymentStatus.Succeeded, payment!.Status);
    }

    [Fact]
    public async Task Refund_completes_even_when_webhook_omits_refund_list()
    {
        using var factory = new PaymentApiFactory();
        var client = new PaymentTestClient(factory);
        var (orderId, intentId) = await InitiateAsync(factory, client, 55m);

        await SucceedAsync(client, factory, intentId, 55m, "evt_paid_unexpanded");

        var refund = await client.RefundAsync(new
        {
            payment_intent_id = intentId
        });

        Assert.Equal(HttpStatusCode.OK, refund.StatusCode);

        factory.Verifier.NextEvent = new StripeEventEnvelope(
            "evt_refunded_unexpanded",
            "charge.refunded",
            intentId,
            55m,
            "usd",
            null,
            []);

        await client.PostWebhookAsync(
            new { id = "evt_refunded_unexpanded", type = "charge.refunded" },
            FakeStripeWebhookVerifier.ValidSignature);

        var payment = await FindPaymentAsync(factory, orderId);

        Assert.Equal(PaymentStatus.Refunded, payment!.Status);
        Assert.Single(factory.Publisher.MessagesOf<PaymentRefunded>());
    }

    private static async Task<(Guid OrderId, string IntentId)> InitiateAsync(
        PaymentApiFactory factory,
        PaymentTestClient client,
        decimal amount)
    {
        var orderId = Guid.NewGuid();

        var response = await client.InitiateAsync(new
        {
            order_id = orderId,
            amount,
            currency = "USD",
            customer_id = UserId
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = (await client.ReadAsync<InitiatePaymentBody>(response))!;

        Assert.NotNull(body.PaymentIntentId);

        return (orderId, body.PaymentIntentId!);
    }

    private static async Task SucceedAsync(
        PaymentTestClient client,
        PaymentApiFactory factory,
        string intentId,
        decimal amount,
        string eventId)
    {
        factory.Verifier.NextEvent = new StripeEventEnvelope(
            eventId,
            "payment_intent.succeeded",
            intentId,
            amount,
            "usd",
            null,
            []);

        var response = await client.PostWebhookAsync(
            new { id = eventId, type = "payment_intent.succeeded" },
            FakeStripeWebhookVerifier.ValidSignature);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<Payment?> FindPaymentAsync(
        PaymentApiFactory factory,
        Guid orderId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();

        return await db.Payments
            .Include(payment => payment.Refunds)
            .SingleOrDefaultAsync(payment => payment.OrderId == orderId);
    }

    private static async Task<int> CountWebhookEventsAsync(PaymentApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();

        return await db.StripeWebhookEvents.CountAsync();
    }
}
