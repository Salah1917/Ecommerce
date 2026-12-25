using ApiGateway.Middleware;
using Yarp.ReverseProxy.Transforms;
using Yarp.ReverseProxy.Transforms.Builder;

namespace ApiGateway.Proxy;

/// <summary>
/// Applies the gateway's trust boundary to every proxied request:
/// <list type="bullet">
/// <item>Removes identity headers supplied by the client.</item>
/// <item>Adds trusted <c>X-User-*</c> headers only from validated JWT claims.</item>
/// <item>Replaces any client-supplied request id with the gateway's id.</item>
/// <item>Maps downstream 5xx responses to 502 Bad Gateway.</item>
/// </list>
/// </summary>
public sealed class GatewayTransformProvider : ITransformProvider
{
    private static readonly string[] UntrustedHeaders =
    [
        "X-User-Id",
        "X-User-Role",
        "X-User-Email",
        "X-User-Name",
        "X-Internal-Api-Key",
        "X-Internal-User-Id",
        "X-Authenticated-User",
        "X-Forwarded-User"
    ];

    public void ValidateRoute(TransformRouteValidationContext context)
    {
    }

    public void ValidateCluster(TransformClusterValidationContext context)
    {
    }

    public void Apply(TransformBuilderContext context)
    {
        // Forward to the destination host rather than the public gateway host.
        context.AddOriginalHost(false);

        context.AddRequestTransform(transform =>
        {
            var headers = transform.ProxyRequest.Headers;

            foreach (var header in UntrustedHeaders)
            {
                headers.Remove(header);
            }

            var user = transform.HttpContext.User;

            if (user.Identity?.IsAuthenticated == true)
            {
                AddHeader(headers, "X-User-Id", user.FindFirst("user_id")?.Value);
                AddHeader(headers, "X-User-Role", user.FindFirst("role")?.Value);
                AddHeader(headers, "X-User-Email", user.FindFirst("email")?.Value);
            }

            headers.Remove(RequestIdMiddleware.HeaderName);

            if (transform.HttpContext.Items[RequestIdMiddleware.ItemKey] is string requestId)
            {
                headers.TryAddWithoutValidation(RequestIdMiddleware.HeaderName, requestId);
            }

            return ValueTask.CompletedTask;
        });

        context.AddResponseTransform(transform =>
        {
            var response = transform.HttpContext.Response;

            if (response.StatusCode >= StatusCodes.Status500InternalServerError)
            {
                response.StatusCode = StatusCodes.Status502BadGateway;
                transform.SuppressResponseBody = true;
                response.Headers["X-Gateway-Error"] = "downstream-5xx";
                response.Headers.ContentLength = 0;
            }

            return ValueTask.CompletedTask;
        });
    }

    private static void AddHeader(
        System.Net.Http.Headers.HttpRequestHeaders headers,
        string name,
        string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            headers.TryAddWithoutValidation(name, value);
        }
    }
}
