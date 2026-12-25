using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ecommerce.ServiceDefaults.Observability;

/// <summary>
/// Log-scope conventions for MassTransit consumers. Wrap a consume handler
/// in the returned scope so manager logs emitted during handling carry the
/// event type and message/correlation identifiers. Only identifiers are
/// scoped: message payloads (which can contain emails, OTP codes and reset
/// tokens) are never logged here.
/// </summary>
public static class ConsumerLoggingExtensions
{
    /// <summary>
    /// Begins a scope with <c>EventType</c>, <c>MessageId</c>,
    /// <c>CorrelationId</c> and <c>RequestId</c>. The request id comes from
    /// the <c>X-Request-Id</c> message header when present, then from W3C
    /// baggage propagated by the publisher, then the MassTransit request id.
    /// </summary>
    public static IDisposable BeginConsumerScope<TMessage>(
        this ConsumeContext<TMessage> context,
        ILogger logger)
        where TMessage : class
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(logger);

        var requestId = GetHeader(context, CorrelationId.HeaderName)
            ?? CorrelationId.GetFromActivity()
            ?? context.RequestId?.ToString()
            ?? string.Empty;

        return logger.BeginScope(new Dictionary<string, object>
        {
            ["EventType"] = typeof(TMessage).Name,
            ["MessageId"] = context.MessageId?.ToString() ?? string.Empty,
            ["CorrelationId"] = context.CorrelationId?.ToString() ?? string.Empty,
            [CorrelationId.ScopeProperty] = requestId
        }) ?? NoOpScope.Instance;
    }

    private static string? GetHeader<TMessage>(
        ConsumeContext<TMessage> context, string name)
        where TMessage : class =>
        context.Headers.TryGetHeader(name, out var value)
            ? value?.ToString()
            : null;

    private sealed class NoOpScope : IDisposable
    {
        public static readonly NoOpScope Instance = new();

        public void Dispose()
        {
        }
    }
}
