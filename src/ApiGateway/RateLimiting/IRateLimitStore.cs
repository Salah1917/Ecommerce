namespace ApiGateway.RateLimiting;

/// <summary>
/// Outcome of one sliding-window acquisition. Counts are always returned so the
/// caller can emit <c>X-RateLimit-*</c> headers for allowed and rejected requests.
/// </summary>
public sealed record RateLimitDecision(
    bool Allowed,
    int Limit,
    int Remaining,
    int RetryAfterSeconds,
    long ResetAtUnixSeconds);

/// <summary>
/// Distributed counter abstraction. Production uses Redis sorted sets; tests
/// and local runs without Redis can use the in-memory implementation.
/// </summary>
public interface IRateLimitStore
{
    Task<RateLimitDecision> AcquireAsync(
        string key,
        int limit,
        TimeSpan window,
        CancellationToken cancellationToken);
}
