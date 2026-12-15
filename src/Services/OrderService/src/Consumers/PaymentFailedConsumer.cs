using Ecommerce.Contracts.Events;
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

    public PaymentFailedConsumer(OrderManager orders)
    {
        _orders = orders;
    }

    public async Task Consume(ConsumeContext<PaymentFailed> context)
    {
        await _orders.FailPaymentAsync(
            context.Message, context.CancellationToken);
    }
}
