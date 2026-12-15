using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Distributed;

namespace ProductService.Api.Services;

/// <summary>
/// Redis-backed catalog cache. A shared version token makes it cheap to invalidate
/// every product list/detail and category tree entry after a catalog write.
/// Cache failures degrade to the database (misses return <c>default</c>/version
/// <c>"0"</c>, writes are dropped with a warning) instead of failing requests.
/// </summary>
public interface ICatalogCache
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken);

    Task SetAsync<T>(
        string key,
        T value,
        TimeSpan lifetime,
        CancellationToken cancellationToken);

    Task<string> GetVersionAsync(CancellationToken cancellationToken);

    Task BumpVersionAsync(CancellationToken cancellationToken);
}

public sealed class DistributedCatalogCache : ICatalogCache
{
    private const string VersionKey = "catalog:version";

    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web)
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
        };

    private readonly IDistributedCache _cache;
    private readonly ILogger<DistributedCatalogCache> _logger;

    public DistributedCatalogCache(
        IDistributedCache cache,
        ILogger<DistributedCatalogCache> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken)
    {
        try
        {
            var json = await _cache.GetStringAsync(key, cancellationToken);
            return json is null ? default : JsonSerializer.Deserialize<T>(json, Json);
        }
        catch (Exception exception) when (exception is not OperationCanceledException ||
            !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                exception,
                "Catalog cache get failed for {CacheKey}; falling back to database",
                key);

            return default;
        }
    }

    public async Task SetAsync<T>(
        string key,
        T value,
        TimeSpan lifetime,
        CancellationToken cancellationToken)
    {
        try
        {
            var json = JsonSerializer.Serialize(value, Json);

            await _cache.SetStringAsync(
                key,
                json,
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = lifetime
                },
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException ||
            !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                exception,
                "Catalog cache set failed for {CacheKey}; entry not cached",
                key);
        }
    }

    public async Task<string> GetVersionAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _cache.GetStringAsync(VersionKey, cancellationToken) ?? "0";
        }
        catch (Exception exception) when (exception is not OperationCanceledException ||
            !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                exception,
                "Catalog cache version read failed; falling back to version 0");

            return "0";
        }
    }

    public async Task BumpVersionAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _cache.SetStringAsync(
                VersionKey,
                Guid.NewGuid().ToString("N"),
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException ||
            !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                exception,
                "Catalog cache version bump failed; stale entries may be served until they expire");
        }
    }
}
