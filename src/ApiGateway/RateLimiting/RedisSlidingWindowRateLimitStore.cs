using StackExchange.Redis;

namespace ApiGateway.RateLimiting;

/// <summary>
/// Redis sliding window backed by a sorted set per key. The Lua script removes
/// entries outside the window, records the current request, and reports the
/// remaining budget atomically, so concurrent gateway replicas share one limit.
/// </summary>
public sealed class RedisSlidingWindowRateLimitStore : IRateLimitStore
{
    private const string Script = """
        local key = KEYS[1]
        local now = tonumber(ARGV[1])
        local window = tonumber(ARGV[2])
        local limit = tonumber(ARGV[3])
        local member = ARGV[4]

        redis.call('ZREMRANGEBYSCORE', key, 0, now - window)
        local count = redis.call('ZCARD', key)

        if count < limit then
            redis.call('ZADD', key, now, member)
            redis.call('PEXPIRE', key, window)
            return {1, limit - count - 1, 0}
        end

        local oldest = redis.call('ZRANGE', key, 0, 0, 'WITHSCORES')
        local retry = 0

        if oldest[2] then
            retry = math.max(1, math.ceil((tonumber(oldest[2]) + window - now) / 1000))
        end

        return {0, 0, retry}
        """;

    private readonly IConnectionMultiplexer _redis;

    public RedisSlidingWindowRateLimitStore(IConnectionMultiplexer redis)
    {
        _redis = redis;
    }

    public async Task<RateLimitDecision> AcquireAsync(
        string key,
        int limit,
        TimeSpan window,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var windowMs = Math.Max(1, (long)window.TotalMilliseconds);
        var member = $"{now}-{Guid.NewGuid():N}";

        var result = await _redis.GetDatabase().ScriptEvaluateAsync(
            Script,
            [key],
            [now, windowMs, limit, member]);

        var values = (RedisResult[]?)result;

        if (values is null || values.Length < 3)
        {
            throw new InvalidOperationException(
                "Redis rate limit script returned an unexpected result.");
        }

        var allowed = (long)values[0] == 1;
        var remaining = (int)(long)values[1];
        var retryAfter = (int)(long)values[2];
        var resetAt = DateTimeOffset.UtcNow.Add(window).ToUnixTimeSeconds();

        return new RateLimitDecision(
            allowed,
            limit,
            Math.Max(0, remaining),
            retryAfter,
            resetAt);
    }
}
