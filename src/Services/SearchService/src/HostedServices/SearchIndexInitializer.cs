using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SearchService.Api.Services;

namespace SearchService.Api.HostedServices;

/// <summary>
/// Creates the products index, mapping, and alias before the first event arrives.
/// Elasticsearch may still be starting when the service boots, so failures are
/// retried with a bounded backoff instead of crashing the host.
/// </summary>
public sealed class SearchIndexInitializer : BackgroundService
{
    private static readonly TimeSpan[] Delays =
    [
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(10)
    ];

    private readonly IProductSearchIndex _index;
    private readonly ILogger<SearchIndexInitializer> _logger;

    public SearchIndexInitializer(
        IProductSearchIndex index,
        ILogger<SearchIndexInitializer> logger)
    {
        _index = index;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        foreach (var delay in Delays)
        {
            try
            {
                await _index.EnsureIndexAsync(stoppingToken);
                _logger.LogInformation("Search index and alias are ready");
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(
                    exception,
                    "Search index initialization failed; retrying in {Delay}",
                    delay);

                await Task.Delay(delay, stoppingToken);
            }
        }

        _logger.LogError(
            "Search index initialization did not succeed; events will retry via MassTransit");
    }
}
