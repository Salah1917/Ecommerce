using Ecommerce.Contracts.Events;
using MassTransit;
using NotificationService.Api.Services;

namespace NotificationService.Api.Consumers;

public sealed class OtpRequestedConsumer : IConsumer<OtpRequested>
{
    private readonly NotificationManager _notifications;

    public OtpRequestedConsumer(NotificationManager notifications)
    {
        _notifications = notifications;
    }

    public Task Consume(ConsumeContext<OtpRequested> context) =>
        _notifications.HandleOtpRequestedAsync(
            context.Message, context.MessageId?.ToString(), context.CancellationToken);
}
