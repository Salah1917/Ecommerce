using System.Globalization;
using ApiGateway.Configuration;
using ApiGateway.RateLimiting;
using Microsoft.Extensions.Options;
using Prometheus;

namespace ApiGateway.Middleware;

/// <summary>
/// Sliding-window rate limiting with three tiers: 30/min per IP on auth routes,
/// 100/min per authenticated user, and 500/min for admins. Every response gets
/// <c>X-RateLimit-*</c> headers; rejected requests also get <c>Retry-After</c>.
/// The store fails open when Redis is unavailable so an outage cannot take the
/// whole storefront down.
/// </summary>
public sealed class GatewayRateLimitMiddleware
{
    private static readonly Counter RejectedRequests = Metrics.CreateCounter(
        "gateway_rate_limit_rejected_total",
        "Requests rejected by the gateway rate limiter.",
        new CounterConfiguration { LabelNames = ["tier"] });

    private readonly RequestDelegate _next;
    private readonly IRateLimitStore _store;
    private readonly GatewayRateLimitOptions _options;
    private readonly ILogger<GatewayRateLimitMiddleware> _logger;

    public GatewayRateLimitMiddleware(
        RequestDelegate next,
        IRateLimitStore store,
        IOptions<GatewayRateLimitOptions> options,
        ILogger<GatewayRateLimitMiddleware> logger)
    {
        _next = next;
        _store = store;
        _options = options.Value;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (ShouldSkip(context.Request.Path))
        {
            await _next(context);
            return;
        }

        var (key, limit, tier) = ResolveTier(context);
        var window = TimeSpan.FromSeconds(Math.Max(1, _options.WindowSeconds));

        RateLimitDecision decision;

        try
        {
            decision = await _store.AcquireAsync(
                key, limit, window, context.RequestAborted);
        }
        catch (Exception exception)
        {
            // Fail open: a rate-limit store outage must not take the
            // storefront down. The tier (not the raw key, which embeds the
            // user id/IP) identifies the affected limit in logs.
            _logger.LogWarning(
                exception,
                "Rate limit store unavailable (tier {Tier}); allowing request {Method} {Path}",
                tier,
                context.Request.Method,
                context.Request.Path.Value);

            await _next(context);
            return;
        }

        var headers = context.Response.Headers;
        headers["X-RateLimit-Limit"] = decision.Limit.ToString(CultureInfo.InvariantCulture);
        headers["X-RateLimit-Remaining"] = decision.Remaining.ToString(CultureInfo.InvariantCulture);
        headers["X-RateLimit-Reset"] = decision.ResetAtUnixSeconds.ToString(CultureInfo.InvariantCulture);
        headers["X-RateLimit-Tier"] = tier;

        if (!decision.Allowed)
        {
            RejectedRequests.WithLabels(tier).Inc();

            _logger.LogWarning(
                "Rate limit exceeded (tier {Tier}, limit {Limit}) for {Method} {Path}; retry after {RetryAfterSeconds}s",
                tier,
                decision.Limit,
                context.Request.Method,
                context.Request.Path.Value,
                Math.Max(1, decision.RetryAfterSeconds));

            headers.RetryAfter = Math.Max(1, decision.RetryAfterSeconds)
                .ToString(CultureInfo.InvariantCulture);

            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.ContentType = "application/problem+json";

            var requestId = context.Items[RequestIdMiddleware.ItemKey] as string
                ?? context.TraceIdentifier;

            await context.Response.WriteAsJsonAsync(new
            {
                type = "https://tools.ietf.org/html/rfc6585#section-4",
                title = "Too many requests",
                status = StatusCodes.Status429TooManyRequests,
                detail = "The request rate limit has been exceeded. Retry after the indicated delay.",
                service = "api-gateway",
                request_id = requestId,
                trace_id = requestId
            }, cancellationToken: context.RequestAborted);

            return;
        }

        await _next(context);
    }

    private (string Key, int Limit, string Tier) ResolveTier(HttpContext context)
    {
        var user = context.User;

        if (user.Identity?.IsAuthenticated == true)
        {
            var userId = user.FindFirst("user_id")?.Value;

            if (string.IsNullOrWhiteSpace(userId))
            {
                userId = "unknown";
            }

            if (user.IsInRole("admin"))
            {
                return ($"rl:admin:{userId}", _options.AdminPerMinute, "admin");
            }

            return ($"rl:user:{userId}", _options.UserPerMinute, "user");
        }

        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        if (context.Request.Path.StartsWithSegments("/api/auth"))
        {
            return ($"rl:auth:{ip}", _options.AuthPerMinute, "auth");
        }

        return ($"rl:ip:{ip}", _options.PublicPerMinute, "public");
    }

    private static bool ShouldSkip(PathString path) =>
        path.StartsWithSegments("/health") ||
        path.StartsWithSegments("/ready") ||
        path.StartsWithSegments("/metrics") ||
        path.StartsWithSegments("/swagger");
}
