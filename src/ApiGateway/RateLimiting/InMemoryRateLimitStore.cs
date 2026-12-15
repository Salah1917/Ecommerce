using System.Collections.Concurrent;

namespace ApiGateway.RateLimiting;

/// <summary>
/// Process-local sliding window. Used in tests and when Redis is not configured;
/// it mirrors the Redis implementation's semantics closely enough for local runs.
/// </summary>
public sealed class InMemoryRateLimitStore : IRateLimitStore
{
    private readonly ConcurrentDictionary<string, Window> _windows =
        new(StringComparer.Ordinal);

    public Task<RateLimitDecision> AcquireAsync(
        string key,
        int limit,
        TimeSpan window,
        CancellationToken cancellationToken)
    {
        var windowMs = Math.Max(1, (long)window.TotalMilliseconds);
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var state = _windows.GetOrAdd(key, _ => new Window());

        lock (state)
        {
            while (state.Entries.Count > 0 && state.Entries.Peek() <= now - windowMs)
            {
                state.Entries.Dequeue();
            }

            if (state.Entries.Count < limit)
            {
                state.Entries.Enqueue(now);

                return Task.FromResult(new RateLimitDecision(
                    true,
                    limit,
                    limit - state.Entries.Count,
                    0,
                    DateTimeOffset.UtcNow.Add(window).ToUnixTimeSeconds()));
            }

            var retryAfter = state.Entries.Count == 0
                ? 1
                : (int)Math.Max(
                    1,
                    Math.Ceiling(
                        (state.Entries.Peek() + windowMs - now) / 1000d));

            return Task.FromResult(new RateLimitDecision(
                false,
                limit,
                0,
                retryAfter,
                DateTimeOffset.UtcNow.AddSeconds(retryAfter).ToUnixTimeSeconds()));
        }
    }

    private sealed class Window
    {
        public Queue<long> Entries { get; } = new();
    }
}
