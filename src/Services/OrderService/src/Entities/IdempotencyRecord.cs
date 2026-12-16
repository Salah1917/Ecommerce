namespace OrderService.Api.Entities;

/// <summary>
/// Remembers a successfully processed <c>Idempotency-Key</c> so retried checkout
/// requests return the original order instead of creating duplicates.
/// </summary>
public sealed class IdempotencyRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    public string Key { get; set; } = string.Empty;

    public string RequestHash { get; set; } = string.Empty;

    public Guid OrderId { get; set; }

    public string ResponseJson { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
