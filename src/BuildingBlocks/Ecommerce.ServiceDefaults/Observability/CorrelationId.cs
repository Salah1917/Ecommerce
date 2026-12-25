using System.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace Ecommerce.ServiceDefaults.Observability;

/// <summary>
/// Correlation-id conventions shared by every service and the gateway.
/// The id travels in the <c>X-Request-Id</c> header (set by the gateway),
/// is echoed on every response, is attached to log scopes as
/// <c>RequestId</c>, and appears on <c>ProblemDetails</c> as
/// <c>request_id</c>/<c>trace_id</c>. Values are validated before they are
/// trusted so a client cannot inject arbitrary header text into logs.
/// </summary>
public static class CorrelationId
{
    public const string HeaderName = "X-Request-Id";

    public const string ItemKey = "Ecommerce.RequestId";

    /// <summary>Log-scope property name carrying the correlation id.</summary>
    public const string ScopeProperty = "RequestId";

    /// <summary>W3C baggage key used to carry the id across async boundaries (for example MassTransit publishes).</summary>
    public const string BaggageKey = "x-request-id";

    public static bool IsValid(string? value) =>
        !string.IsNullOrEmpty(value) &&
        value.Length <= 128 &&
        value.All(character =>
            char.IsLetterOrDigit(character) ||
            character is '-' or '_' or '.');

    /// <summary>Resolves the id for the current request from items or headers, if one was established.</summary>
    public static string? Get(HttpContext? context)
    {
        if (context is null)
        {
            return null;
        }

        if (context.Items[ItemKey] is string itemValue && IsValid(itemValue))
        {
            return itemValue;
        }

        var header = context.Request.Headers[HeaderName].ToString();

        return IsValid(header) ? header : null;
    }

    /// <summary>Resolves the id from W3C baggage propagated by the messaging/activity pipeline.</summary>
    public static string? GetFromActivity() =>
        Activity.Current?.GetBaggageItem(BaggageKey) is { } value && IsValid(value)
            ? value
            : null;
}
