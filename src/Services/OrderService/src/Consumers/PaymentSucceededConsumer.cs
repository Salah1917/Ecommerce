using Ecommerce.Contracts.Events;
using Ecommerce.ServiceDefaults.Observability;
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
    private readonly ILogger<PaymentSucceededConsumer> _logger;

    public PaymentSucceededConsumer(
        OrderManager orders,
        ILogger<PaymentSucceededConsumer> logger)
    {
        _orders = orders;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<PaymentSucceeded> context)
    {
        using var scope = context.BeginConsumerScope(_logger);

        var applied = await _orders.ConfirmPaymentAsync(
            context.Message, context.CancellationToken);

        _logger.LogInformation(
            "Consumed {EventType} for order {OrderId} (applied: {Applied})",
            nameof(PaymentSucceeded),
            context.Message.OrderId,
            applied);
    }
}
