using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Ecommerce.ServiceDefaults.Observability;

/// <summary>
/// Establishes the correlation id for a request and writes one structured
/// access log per request. The id is taken from a valid client
/// <c>X-Request-Id</c> header (the gateway normally sets it) or generated,
/// then stored on the context, echoed on the response, tagged onto the
/// current activity/baggage, and attached to a log scope so every log line
/// emitted while handling the request carries <c>RequestId</c>/<c>TraceId</c>.
/// The query string is deliberately not logged: it can carry tokens and
/// other sensitive values.
/// </summary>
public sealed class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    public RequestLoggingMiddleware(
        RequestDelegate next,
        ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[CorrelationId.HeaderName].ToString();
        var requestId = CorrelationId.IsValid(incoming)
            ? incoming
            : Guid.NewGuid().ToString("N");

        context.Items[CorrelationId.ItemKey] = requestId;
        context.Request.Headers[CorrelationId.HeaderName] = requestId;

        // Runs last, so a downstream X-Request-Id header can never overwrite it.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[CorrelationId.HeaderName] = requestId;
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

        var stopwatch = Stopwatch.StartNew();

        try
        {
            await _next(context);
        }
        finally
        {
            stopwatch.Stop();

            var userId = context.User.Identity?.IsAuthenticated == true
                ? context.User.FindFirst("user_id")?.Value ??
                  context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                : null;

            LogAccess(context, userId, stopwatch.Elapsed.TotalMilliseconds);
        }
    }

    private void LogAccess(HttpContext context, string? userId, double elapsedMs)
    {
        var method = context.Request.Method;
        var path = context.Request.Path.Value;
        var statusCode = context.Response.StatusCode;

        // Health/metrics probes would otherwise flood the log at info level.
        if (IsProbePath(context.Request.Path))
        {
            _logger.LogDebug(
                "{Method} {Path} -> {StatusCode} in {ElapsedMs} ms",
                method, path, statusCode, elapsedMs);
            return;
        }

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(
                "{Method} {Path} -> {StatusCode} in {ElapsedMs} ms (user_id={UserId})",
                method, path, statusCode, elapsedMs, userId);
        }
        else if (statusCode >= StatusCodes.Status400BadRequest)
        {
            _logger.LogWarning(
                "{Method} {Path} -> {StatusCode} in {ElapsedMs} ms (user_id={UserId})",
                method, path, statusCode, elapsedMs, userId);
        }
        else
        {
            _logger.LogInformation(
                "{Method} {Path} -> {StatusCode} in {ElapsedMs} ms (user_id={UserId})",
                method, path, statusCode, elapsedMs, userId);
        }
    }

    private static bool IsProbePath(PathString path) =>
        path.StartsWithSegments("/health") ||
        path.StartsWithSegments("/ready") ||
        path.StartsWithSegments("/metrics") ||
        path.StartsWithSegments("/swagger");
}
