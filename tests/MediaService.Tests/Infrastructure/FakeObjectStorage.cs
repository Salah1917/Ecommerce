using MediaService.Api.Models;
using MediaService.Api.Services;

namespace MediaService.Tests.Infrastructure;

/// <summary>In-memory object store keyed by <c>bucket/object-key</c>.</summary>
public sealed class FakeObjectStorage : IObjectStorage
{
    public Dictionary<string, StoredEntry> Objects { get; } =
        new(StringComparer.Ordinal);

    public int EnsureCalls { get; private set; }

    public Task EnsureBucketsAsync(CancellationToken cancellationToken)
    {
        EnsureCalls++;
        return Task.CompletedTask;
    }

    public Task PutAsync(
        string bucket,
        string key,
        ReadOnlyMemory<byte> content,
        string contentType,
        CancellationToken cancellationToken)
    {
        Objects[Composite(bucket, key)] =
            new StoredEntry(content.ToArray(), contentType);

        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(
        string bucket,
        string key,
        CancellationToken cancellationToken) =>
        Task.FromResult(Objects.ContainsKey(Composite(bucket, key)));

    public Task<StoredObject?> GetAsync(
        string bucket,
        string key,
        CancellationToken cancellationToken)
    {
        if (!Objects.TryGetValue(Composite(bucket, key), out var entry))
        {
            return Task.FromResult<StoredObject?>(null);
        }

        return Task.FromResult<StoredObject?>(new StoredObject(
            new MemoryStream(entry.Content, writable: false),
            entry.ContentType,
            entry.Content.Length));
    }

    public Task<string> CreateReadUrlAsync(
        string bucket,
        string key,
        TimeSpan lifetime,
        CancellationToken cancellationToken) =>
        Task.FromResult(
            $"https://storage.test/{bucket}/{key}?expires={lifetime.TotalSeconds:0}");

    public void Seed(
        string bucket,
        string key,
        byte[] content,
        string contentType) =>
        Objects[Composite(bucket, key)] = new StoredEntry(content, contentType);

    public bool Contains(string bucket, string key) =>
        Objects.ContainsKey(Composite(bucket, key));

    private static string Composite(string bucket, string key) =>
        $"{bucket}/{key}";

    public sealed record StoredEntry(byte[] Content, string ContentType);
}

public sealed class FixedClock : ISystemClock
{
    public FixedClock(DateTimeOffset utcNow)
    {
        UtcNow = utcNow;
    }

    public DateTimeOffset UtcNow { get; }
}
