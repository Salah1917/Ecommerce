using ApiGateway.Configuration;
using Microsoft.Extensions.Options;

namespace ApiGateway.Health;

/// <summary>
/// Aggregated downstream health used by <c>GET /health</c>.
/// </summary>
public interface IGatewayHealthProbe
{
    Task<IReadOnlyDictionary<string, string>> CheckAsync(
        CancellationToken cancellationToken);
}

/// <summary>
/// Probes each configured service's <c>/health</c> endpoint concurrently. A
/// timeout or transport failure marks that service as down without failing the
/// whole probe.
/// </summary>
public sealed class GatewayHealthProbe : IGatewayHealthProbe
{
    public const string HttpClientName = "gateway-health";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly GatewayServicesOptions _services;
    private readonly ILogger<GatewayHealthProbe> _logger;

    public GatewayHealthProbe(
        IHttpClientFactory httpClientFactory,
        IOptions<GatewayServicesOptions> services,
        ILogger<GatewayHealthProbe> logger)
    {
        _httpClientFactory = httpClientFactory;
        _services = services.Value;
        _logger = logger;
    }

    public async Task<IReadOnlyDictionary<string, string>> CheckAsync(
        CancellationToken cancellationToken)
    {
        var checks = _services
            .All()
            .Select(service => CheckServiceAsync(service.Name, service.Address, cancellationToken));

        var results = await Task.WhenAll(checks);

        return results.ToDictionary(result => result.Name, result => result.Status);
    }

    private async Task<(string Name, string Status)> CheckServiceAsync(
        string name,
        string address,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return (name, "down");
        }

        try
        {
            var client = _httpClientFactory.CreateClient(HttpClientName);

            using var response = await client.GetAsync(
                $"{address.TrimEnd('/')}/health", cancellationToken);

            return (name, response.IsSuccessStatusCode ? "ok" : "down");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogDebug(exception, "Health probe for {Service} failed", name);

            return (name, "down");
        }
    }
}
