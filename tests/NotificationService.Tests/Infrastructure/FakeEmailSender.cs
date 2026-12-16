using NotificationService.Api.Services;

namespace NotificationService.Tests.Infrastructure;

/// <summary>
/// SMTP stand-in. Tests can force an outage and inspect every attempted and
/// successful delivery without opening a socket.
/// </summary>
public sealed class FakeEmailSender : IEmailSender
{
    public List<EmailMessage> Attempts { get; } = new();

    public List<EmailMessage> Sent { get; } = new();

    public bool Fail { get; set; }

    public string? FailureMessage { get; set; } = "Simulated SMTP outage.";

    public Task<string?> SendAsync(
        EmailMessage message,
        CancellationToken cancellationToken)
    {
        Attempts.Add(message);

        if (Fail)
        {
            throw new InvalidOperationException(
                FailureMessage ?? "Simulated SMTP outage.");
        }

        Sent.Add(message);

        return Task.FromResult<string?>($"<msg-{Sent.Count}@notification.test>");
    }
}
