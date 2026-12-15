using Ecommerce.Contracts.Events;
using Ecommerce.ServiceDefaults.Observability;
using MassTransit;
using NotificationService.Api.Services;

namespace NotificationService.Api.Consumers;

public sealed class OtpRequestedConsumer : IConsumer<OtpRequested>
{
    private readonly NotificationManager _notifications;
    private readonly ILogger<OtpRequestedConsumer> _logger;

    public OtpRequestedConsumer(
        NotificationManager notifications,
        ILogger<OtpRequestedConsumer> logger)
    {
        _notifications = notifications;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<OtpRequested> context)
    {
        using var scope = context.BeginConsumerScope(_logger);

        // The OTP code and email address in the payload are never logged.
        await _notifications.HandleOtpRequestedAsync(
            context.Message, context.MessageId?.ToString(), context.CancellationToken);

        _logger.LogInformation(
            "Consumed {EventType} for user {UserId}",
            nameof(OtpRequested),
            context.Message.UserId);
    }
}
