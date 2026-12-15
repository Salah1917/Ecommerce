using System.Text.Json;
using System.Text.Json.Serialization;
using StackExchange.Redis;

namespace CartService.Api.Services;

/// <summary>
/// One cart line exactly as stored in Redis: hash field is the variant id and the
/// value is this record's JSON document.
/// </summary>
public sealed record CartLine(
    Guid ProductId,
    Guid VariantId,
    int Quantity,
    decimal PriceSnapshot,
    DateTimeOffset AddedAt);

/// <summary>
/// Cart persistence abstraction. Production uses Redis; tests use an in-memory
/// implementation so flows stay fast and container-free.
/// </summary>
public interface ICartStore
{
    Task<IReadOnlyList<CartLine>> GetAsync(Guid userId, CancellationToken cancellationToken);

    Task SetAsync(Guid userId, CartLine line, CancellationToken cancellationToken);

    Task RemoveAsync(Guid userId, Guid variantId, CancellationToken cancellationToken);

    Task ClearAsync(Guid userId, CancellationToken cancellationToken);
}

/// <summary>
/// Redis hash <c>cart:{user_id}</c> with a sliding 7-day TTL. The hash field is the
/// variant id and the value is <see cref="CartLine"/> serialized as snake_case JSON.
/// </summary>
public sealed class RedisCartStore : ICartStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
    };

    private readonly IConnectionMultiplexer _redis;
    private readonly IConfiguration _configuration;
    private readonly ILogger<RedisCartStore> _logger;

    public RedisCartStore(
        IConnectionMultiplexer redis,
        IConfiguration configuration,
        ILogger<RedisCartStore> logger)
    {
        _redis = redis;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<IReadOnlyList<CartLine>> GetAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var database = _redis.GetDatabase();
        var entries = await database.HashGetAllAsync(Key(userId));
        var lines = new List<CartLine>(entries.Length);

        foreach (var entry in entries)
        {
            if (!entry.Value.HasValue)
            {
                continue;
            }

            CartLine? line;

            try
            {
                line = JsonSerializer.Deserialize<CartLine>(entry.Value.ToString(), Json);
            }
            catch (JsonException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Discarding unreadable cart entry {Field} for user {UserId}",
                    entry.Name,
                    userId);

                continue;
            }

            if (line is not null)
            {
                lines.Add(line);
            }
            else
            {
                _logger.LogWarning(
                    "Discarding unreadable cart entry {Field} for user {UserId}",
                    entry.Name,
                    userId);
            }
        }

        return lines
            .OrderBy(line => line.AddedAt)
            .ThenBy(line => line.VariantId)
            .ToList();
    }

    public async Task SetAsync(
        Guid userId,
        CartLine line,
        CancellationToken cancellationToken)
    {
        var database = _redis.GetDatabase();
        var key = Key(userId);

        await database.HashSetAsync(
            key,
            line.VariantId.ToString(),
            JsonSerializer.Serialize(line, Json));

        await database.KeyExpireAsync(key, TimeSpan.FromDays(TtlDays));
    }

    public Task RemoveAsync(
        Guid userId,
        Guid variantId,
        CancellationToken cancellationToken) =>
        _redis.GetDatabase().HashDeleteAsync(Key(userId), variantId.ToString());

    public Task ClearAsync(Guid userId, CancellationToken cancellationToken) =>
        _redis.GetDatabase().KeyDeleteAsync(Key(userId));

    private int TtlDays => _configuration.GetValue("Cart:TtlDays", 7);

    private static string Key(Guid userId) => $"cart:{userId}";
}
