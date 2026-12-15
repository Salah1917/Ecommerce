using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Distributed;
using UserService.Api.Contracts;

namespace UserService.Api.Services;

/// <summary>
/// Redis-backed profile cache. Entries expire after 30 seconds by default.
/// Cache failures degrade to the database (reads return <c>null</c>, writes
/// are dropped with a warning) instead of failing profile requests. The
/// cached payload itself (which contains personal data) is never logged.
/// </summary>
public sealed class DistributedProfileCache : IProfileCache
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
    };

    private readonly IDistributedCache _cache;
    private readonly ILogger<DistributedProfileCache> _logger;
    private readonly TimeSpan _lifetime;

    public DistributedProfileCache(
        IDistributedCache cache,
        IConfiguration configuration,
        ILogger<DistributedProfileCache> logger)
    {
        _cache = cache;
        _logger = logger;
        _lifetime = TimeSpan.FromSeconds(
            configuration.GetValue("Cache:ProfileSeconds", 30));
    }

    public async Task<ProfileResponse?> GetAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        try
        {
            var json = await _cache.GetStringAsync(Key(userId), cancellationToken);
            return json is null ? null : JsonSerializer.Deserialize<ProfileResponse>(json, Json);
        }
        catch (Exception exception) when (exception is not OperationCanceledException ||
            !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                exception,
                "Profile cache get failed for user {UserId}; falling back to database",
                userId);

            return null;
        }
    }

    public async Task SetAsync(
        Guid userId,
        ProfileResponse profile,
        CancellationToken cancellationToken)
    {
        try
        {
            var json = JsonSerializer.Serialize(profile, Json);

            await _cache.SetStringAsync(
                Key(userId),
                json,
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = _lifetime },
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException ||
            !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                exception,
                "Profile cache set failed for user {UserId}; entry not cached",
                userId);
        }
    }

    public async Task RemoveAsync(Guid userId, CancellationToken cancellationToken)
    {
        try
        {
            await _cache.RemoveAsync(Key(userId), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException ||
            !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                exception,
                "Profile cache eviction failed for user {UserId}; stale entry may be served until it expires",
                userId);
        }
    }

    private static string Key(Guid userId) => $"user:profile:{userId:N}";
}
