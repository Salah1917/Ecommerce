using System.Diagnostics;

namespace ApiGateway.Middleware;

/// <summary>
/// Structured access log with the correlation id and user context attached.
/// Prometheus handles aggregate metrics; this log is the trace-friendly record.
/// </summary>
public sealed class GatewayRequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GatewayRequestLoggingMiddleware> _logger;

    public GatewayRequestLoggingMiddleware(
        RequestDelegate next,
        ILogger<GatewayRequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var stopwatch = Stopwatch.StartNew();

        try
        {
            await _next(context);
        }
        finally
        {
            stopwatch.Stop();

            var userId = context.User.Identity?.IsAuthenticated == true
                ? context.User.FindFirst("user_id")?.Value
                : null;

            _logger.LogInformation(
                "Gateway {Method} {Path} -> {StatusCode} in {ElapsedMs} ms (request_id={RequestId}, user_id={UserId})",
                context.Request.Method,
                context.Request.Path + context.Request.QueryString,
                context.Response.StatusCode,
                stopwatch.Elapsed.TotalMilliseconds,
                context.Items[RequestIdMiddleware.ItemKey],
                userId);
        }
    }
}
