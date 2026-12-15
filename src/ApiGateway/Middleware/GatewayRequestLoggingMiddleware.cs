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

            // Path only: the query string can carry tokens and other
            // sensitive values and must never reach the logs.
            var method = context.Request.Method;
            var path = context.Request.Path.Value;
            var statusCode = context.Response.StatusCode;
            var elapsedMs = stopwatch.Elapsed.TotalMilliseconds;
            var requestId = context.Items[RequestIdMiddleware.ItemKey];

            if (IsProbePath(context.Request.Path))
            {
                _logger.LogDebug(
                    "Gateway {Method} {Path} -> {StatusCode} in {ElapsedMs} ms (request_id={RequestId}, user_id={UserId})",
                    method, path, statusCode, elapsedMs, requestId, userId);
            }
            else if (statusCode >= StatusCodes.Status500InternalServerError)
            {
                _logger.LogError(
                    "Gateway {Method} {Path} -> {StatusCode} in {ElapsedMs} ms (request_id={RequestId}, user_id={UserId})",
                    method, path, statusCode, elapsedMs, requestId, userId);
            }
            else if (statusCode >= StatusCodes.Status400BadRequest)
            {
                _logger.LogWarning(
                    "Gateway {Method} {Path} -> {StatusCode} in {ElapsedMs} ms (request_id={RequestId}, user_id={UserId})",
                    method, path, statusCode, elapsedMs, requestId, userId);
            }
            else
            {
                _logger.LogInformation(
                    "Gateway {Method} {Path} -> {StatusCode} in {ElapsedMs} ms (request_id={RequestId}, user_id={UserId})",
                    method, path, statusCode, elapsedMs, requestId, userId);
            }
        }
    }

    private static bool IsProbePath(PathString path) =>
        path.StartsWithSegments("/health") ||
        path.StartsWithSegments("/ready") ||
        path.StartsWithSegments("/metrics") ||
        path.StartsWithSegments("/swagger");
}
