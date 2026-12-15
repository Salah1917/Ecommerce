using Ecommerce.Contracts.Events;
using MassTransit;
using OrderService.Api.Services;

namespace OrderService.Api.Consumers;

/// <summary>
/// Confirms a pending order when the Payment Service reports success: commits the
/// stock reservation, transitions to <c>paid</c>, and emits <c>OrderPaid</c>.
/// </summary>
public sealed class PaymentSucceededConsumer : IConsumer<PaymentSucceeded>
{
    private readonly OrderManager _orders;

    public PaymentSucceededConsumer(OrderManager orders)
    {
        _orders = orders;
    }

    public async Task Consume(ConsumeContext<PaymentSucceeded> context)
    {
        await _orders.ConfirmPaymentAsync(
            context.Message, context.CancellationToken);
    }
}
