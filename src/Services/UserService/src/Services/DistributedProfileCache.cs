using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Distributed;
using UserService.Api.Contracts;

namespace UserService.Api.Services;

/// <summary>
/// Redis-backed profile cache. Entries expire after 30 seconds by default.
/// </summary>
public sealed class DistributedProfileCache : IProfileCache
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
    };

    private readonly IDistributedCache _cache;
    private readonly TimeSpan _lifetime;

    public DistributedProfileCache(
        IDistributedCache cache,
        IConfiguration configuration)
    {
        _cache = cache;
        _lifetime = TimeSpan.FromSeconds(
            configuration.GetValue("Cache:ProfileSeconds", 30));
    }

    public async Task<ProfileResponse?> GetAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var json = await _cache.GetStringAsync(Key(userId), cancellationToken);
        return json is null ? null : JsonSerializer.Deserialize<ProfileResponse>(json, Json);
    }

    public Task SetAsync(
        Guid userId,
        ProfileResponse profile,
        CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(profile, Json);

        return _cache.SetStringAsync(
            Key(userId),
            json,
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = _lifetime },
            cancellationToken);
    }

    public Task RemoveAsync(Guid userId, CancellationToken cancellationToken) =>
        _cache.RemoveAsync(Key(userId), cancellationToken);

    private static string Key(Guid userId) => $"user:profile:{userId:N}";
}
