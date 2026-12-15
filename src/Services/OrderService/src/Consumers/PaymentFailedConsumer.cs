using Ecommerce.Contracts.Events;
using Ecommerce.ServiceDefaults.Observability;
using MassTransit;
using OrderService.Api.Services;

namespace OrderService.Api.Consumers;

/// <summary>
/// Compensates a failed payment: releases the stock reservation, cancels the
/// order, and emits <c>OrderCancelled</c>.
/// </summary>
public sealed class PaymentFailedConsumer : IConsumer<PaymentFailed>
{
    private readonly OrderManager _orders;
    private readonly ILogger<PaymentFailedConsumer> _logger;

    public PaymentFailedConsumer(
        OrderManager orders,
        ILogger<PaymentFailedConsumer> logger)
    {
        _orders = orders;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<PaymentFailed> context)
    {
        using var scope = context.BeginConsumerScope(_logger);

        var applied = await _orders.FailPaymentAsync(
            context.Message, context.CancellationToken);

        _logger.LogInformation(
            "Consumed {EventType} for order {OrderId} (applied: {Applied})",
            nameof(PaymentFailed),
            context.Message.OrderId,
            applied);
    }
}
