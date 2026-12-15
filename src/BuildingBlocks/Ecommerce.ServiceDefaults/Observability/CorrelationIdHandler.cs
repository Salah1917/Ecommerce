using System.Net.Http;
using Microsoft.AspNetCore.Http;

namespace Ecommerce.ServiceDefaults.Observability;

/// <summary>
/// Propagates the ambient correlation id to downstream services as the
/// <c>X-Request-Id</c> header. Resolution order: the current HTTP request's
/// established id, then W3C baggage carried across async/messaging
/// boundaries. Requests without an ambient id are sent unchanged.
/// Register per client with <c>AddCorrelationIdPropagation()</c>.
/// </summary>
public sealed class CorrelationIdHandler : DelegatingHandler
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CorrelationIdHandler(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var correlationId =
            CorrelationId.Get(_httpContextAccessor.HttpContext) ??
            CorrelationId.GetFromActivity();

        if (!string.IsNullOrEmpty(correlationId))
        {
            request.Headers.Remove(CorrelationId.HeaderName);
            request.Headers.TryAddWithoutValidation(
                CorrelationId.HeaderName, correlationId);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
