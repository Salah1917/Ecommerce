using System.Text.Json;
using System.Text.Json.Serialization;
using Ecommerce.ServiceDefaults.Options;

namespace OrderService.Api.Clients;

/// <summary>
/// Raised when a downstream service is unreachable or returns an unexpected
/// status. Callers map it to 503 and compensate any partial work.
/// </summary>
public sealed class ServiceUnavailableException : Exception
{
    public ServiceUnavailableException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}

/// <summary>Shared snake_case JSON and internal API-key conventions.</summary>
public static class InternalApiClient
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
    };

    public static void ApplyApiKeyHeader(
        HttpClient http,
        InternalApiOptions options)
    {
        http.DefaultRequestHeaders.Remove(options.HeaderName);
        http.DefaultRequestHeaders.Add(options.HeaderName, options.Key);
    }
}
