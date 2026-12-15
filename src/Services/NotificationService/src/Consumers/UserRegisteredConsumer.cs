using Ecommerce.Contracts.Events;
using Ecommerce.ServiceDefaults.Observability;
using MassTransit;
using NotificationService.Api.Services;

namespace NotificationService.Api.Consumers;

public sealed class UserRegisteredConsumer : IConsumer<UserRegistered>
{
    private readonly NotificationManager _notifications;
    private readonly ILogger<UserRegisteredConsumer> _logger;

    public UserRegisteredConsumer(
        NotificationManager notifications,
        ILogger<UserRegisteredConsumer> logger)
    {
        _notifications = notifications;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<UserRegistered> context)
    {
        using var scope = context.BeginConsumerScope(_logger);

        // The email address in the payload is never logged.
        await _notifications.HandleUserRegisteredAsync(
            context.Message, context.MessageId?.ToString(), context.CancellationToken);

        _logger.LogInformation(
            "Consumed {EventType} for user {UserId}",
            nameof(UserRegistered),
            context.Message.UserId);
    }
}
