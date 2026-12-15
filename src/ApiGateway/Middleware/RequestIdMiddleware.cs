namespace ApiGateway.Middleware;

/// <summary>
/// Ensures every request has a stable correlation id. A syntactically valid
/// client id is preserved (useful for distributed traces started upstream);
/// otherwise the gateway generates one. The id is echoed to the client and
/// forwarded to the downstream service by <c>GatewayTransformProvider</c>.
/// </summary>
public sealed class RequestIdMiddleware
{
    public const string HeaderName = "X-Request-Id";

    public const string ItemKey = "Gateway.RequestId";

    private readonly RequestDelegate _next;

    public RequestIdMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[HeaderName].ToString();
        var requestId = IsValid(incoming)
            ? incoming
            : Guid.NewGuid().ToString("N");

        context.Items[ItemKey] = requestId;
        context.Request.Headers[HeaderName] = requestId;

        // Runs last, so a downstream X-Request-Id header can never overwrite it.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = requestId;
            return Task.CompletedTask;
        });

        return _next(context);
    }

    private static bool IsValid(string value) =>
        value.Length is > 0 and <= 128 &&
        value.All(character =>
            char.IsLetterOrDigit(character) ||
            character is '-' or '_' or '.');
}
