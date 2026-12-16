using System.Diagnostics;
using Ecommerce.ServiceDefaults.Observability;

namespace ApiGateway.Middleware;

/// <summary>
/// Ensures every request has a stable correlation id. A syntactically valid
/// client id is preserved (useful for distributed traces started upstream);
/// otherwise the gateway generates one. The id is echoed to the client,
/// forwarded to the downstream service by <c>GatewayTransformProvider</c>,
/// tagged onto the current activity/baggage, and attached to a log scope as
/// <c>RequestId</c>/<c>TraceId</c> for everything handling the request.
/// </summary>
public sealed class RequestIdMiddleware
{
    public const string HeaderName = CorrelationId.HeaderName;

    public const string ItemKey = "Gateway.RequestId";

    private readonly RequestDelegate _next;
    private readonly ILogger<RequestIdMiddleware> _logger;

    public RequestIdMiddleware(
        RequestDelegate next,
        ILogger<RequestIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[HeaderName].ToString();
        var requestId = CorrelationId.IsValid(incoming)
            ? incoming
            : Guid.NewGuid().ToString("N");

        context.Items[ItemKey] = requestId;
        context.Items[CorrelationId.ItemKey] = requestId;
        context.Request.Headers[HeaderName] = requestId;

        // Runs last, so a downstream X-Request-Id header can never overwrite it.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = requestId;
            return Task.CompletedTask;
        });

        var activity = Activity.Current;
        activity?.SetTag(CorrelationId.ScopeProperty, requestId);
        activity?.SetBaggage(CorrelationId.BaggageKey, requestId);

        var traceId = activity?.TraceId.ToString() ?? string.Empty;
        if (string.IsNullOrEmpty(traceId))
        {
            traceId = context.TraceIdentifier;
        }

        using var scope = _logger.BeginScope(new Dictionary<string, object>
        {
            [CorrelationId.ScopeProperty] = requestId,
            ["TraceId"] = traceId
        });

        await _next(context);
    }
}
