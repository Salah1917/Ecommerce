using Ecommerce.Contracts.Events;
using Ecommerce.ServiceDefaults.Observability;
using MassTransit;
using NotificationService.Api.Services;

namespace NotificationService.Api.Consumers;

public sealed class OrderCancelledConsumer : IConsumer<OrderCancelled>
{
    private readonly NotificationManager _notifications;
    private readonly ILogger<OrderCancelledConsumer> _logger;

    public OrderCancelledConsumer(
        NotificationManager notifications,
        ILogger<OrderCancelledConsumer> logger)
    {
        _notifications = notifications;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<OrderCancelled> context)
    {
        using var scope = context.BeginConsumerScope(_logger);

        await _notifications.HandleOrderCancelledAsync(
            context.Message, context.MessageId?.ToString(), context.CancellationToken);

        _logger.LogInformation(
            "Consumed {EventType} for order {OrderId} (user {UserId})",
            nameof(OrderCancelled),
            context.Message.OrderId,
            context.Message.UserId);
    }
}
