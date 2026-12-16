using Ecommerce.Contracts.Events;
using Ecommerce.ServiceDefaults.Observability;
using MassTransit;
using NotificationService.Api.Services;

namespace NotificationService.Api.Consumers;

public sealed class PaymentFailedConsumer : IConsumer<PaymentFailed>
{
    private readonly NotificationManager _notifications;
    private readonly ILogger<PaymentFailedConsumer> _logger;

    public PaymentFailedConsumer(
        NotificationManager notifications,
        ILogger<PaymentFailedConsumer> logger)
    {
        _notifications = notifications;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<PaymentFailed> context)
    {
        using var scope = context.BeginConsumerScope(_logger);

        await _notifications.HandlePaymentFailedAsync(
            context.Message, context.MessageId?.ToString(), context.CancellationToken);

        _logger.LogInformation(
            "Consumed {EventType} for payment {PaymentId} (order {OrderId})",
            nameof(PaymentFailed),
            context.Message.PaymentId,
            context.Message.OrderId);
    }
}
