using Ecommerce.Contracts.Events;
using MassTransit;
using NotificationService.Api.Services;

namespace NotificationService.Api.Consumers;

public sealed class UserRegisteredConsumer : IConsumer<UserRegistered>
{
    private readonly NotificationManager _notifications;

    public UserRegisteredConsumer(NotificationManager notifications)
    {
        _notifications = notifications;
    }

    public Task Consume(ConsumeContext<UserRegistered> context) =>
        _notifications.HandleUserRegisteredAsync(
            context.Message, context.MessageId?.ToString(), context.CancellationToken);
}
