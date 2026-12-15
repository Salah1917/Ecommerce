using Ecommerce.Contracts.Events;
using Ecommerce.ServiceDefaults.Observability;
using MassTransit;
using NotificationService.Api.Services;

namespace NotificationService.Api.Consumers;

public sealed class OrderShippedConsumer : IConsumer<OrderShipped>
{
    private readonly NotificationManager _notifications;
    private readonly ILogger<OrderShippedConsumer> _logger;

    public OrderShippedConsumer(
        NotificationManager notifications,
        ILogger<OrderShippedConsumer> logger)
    {
        _notifications = notifications;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<OrderShipped> context)
    {
        using var scope = context.BeginConsumerScope(_logger);

        await _notifications.HandleOrderShippedAsync(
            context.Message, context.MessageId?.ToString(), context.CancellationToken);

        _logger.LogInformation(
            "Consumed {EventType} for order {OrderId} (user {UserId})",
            nameof(OrderShipped),
            context.Message.OrderId,
            context.Message.UserId);
    }
}
