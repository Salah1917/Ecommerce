using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Distributed;

namespace ProductService.Api.Services;

/// <summary>
/// Redis-backed catalog cache. A shared version token makes it cheap to invalidate
/// every product list/detail and category tree entry after a catalog write.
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

    public DistributedCatalogCache(IDistributedCache cache)
    {
        _cache = cache;
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken)
    {
        var json = await _cache.GetStringAsync(key, cancellationToken);
        return json is null ? default : JsonSerializer.Deserialize<T>(json, Json);
    }

    public Task SetAsync<T>(
        string key,
        T value,
        TimeSpan lifetime,
        CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(value, Json);

        return _cache.SetStringAsync(
            key,
            json,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = lifetime
            },
            cancellationToken);
    }

    public async Task<string> GetVersionAsync(CancellationToken cancellationToken) =>
        await _cache.GetStringAsync(VersionKey, cancellationToken) ?? "0";

    public Task BumpVersionAsync(CancellationToken cancellationToken) =>
        _cache.SetStringAsync(
            VersionKey,
            Guid.NewGuid().ToString("N"),
            cancellationToken);
}
