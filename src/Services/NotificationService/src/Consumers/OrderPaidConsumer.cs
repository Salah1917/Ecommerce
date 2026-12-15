using Ecommerce.Contracts.Events;
using Ecommerce.ServiceDefaults.Observability;
using MassTransit;
using NotificationService.Api.Services;

namespace NotificationService.Api.Consumers;

public sealed class OrderPaidConsumer : IConsumer<OrderPaid>
{
    private readonly NotificationManager _notifications;
    private readonly ILogger<OrderPaidConsumer> _logger;

    public OrderPaidConsumer(
        NotificationManager notifications,
        ILogger<OrderPaidConsumer> logger)
    {
        _notifications = notifications;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<OrderPaid> context)
    {
        using var scope = context.BeginConsumerScope(_logger);

        await _notifications.HandleOrderPaidAsync(
            context.Message, context.MessageId?.ToString(), context.CancellationToken);

        _logger.LogInformation(
            "Consumed {EventType} for order {OrderId} (user {UserId})",
            nameof(OrderPaid),
            context.Message.OrderId,
            context.Message.UserId);
    }
}
