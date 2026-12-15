using MediaService.Api.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MediaService.Api.HostedServices;

/// <summary>
/// Creates the products, avatars, and banners buckets at startup. MinIO may still
/// be booting, so failures are retried with a bounded backoff.
/// </summary>
public sealed class MediaBucketInitializer : BackgroundService
{
    private static readonly TimeSpan[] Delays =
    [
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(10)
    ];

    private readonly IObjectStorage _storage;
    private readonly ILogger<MediaBucketInitializer> _logger;

    public MediaBucketInitializer(
        IObjectStorage storage,
        ILogger<MediaBucketInitializer> logger)
    {
        _storage = storage;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        foreach (var delay in Delays)
        {
            try
            {
                await _storage.EnsureBucketsAsync(stoppingToken);
                _logger.LogInformation("Media buckets are ready");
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
                    "Media bucket initialization failed; retrying in {Delay}",
                    delay);

                await Task.Delay(delay, stoppingToken);
            }
        }

        _logger.LogError(
            "Media bucket initialization did not succeed; uploads will fail until storage is available");
    }
}
