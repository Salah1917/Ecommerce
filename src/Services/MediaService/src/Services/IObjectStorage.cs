using MediaService.Api.Models;

namespace MediaService.Api.Services;

/// <summary>
/// Object storage boundary. The MinIO adapter keeps credentials server-side; tests
/// substitute an in-memory store with identical semantics.
/// </summary>
public interface IObjectStorage
{
    Task EnsureBucketsAsync(CancellationToken cancellationToken);

    Task PutAsync(
        string bucket,
        string key,
        ReadOnlyMemory<byte> content,
        string contentType,
        CancellationToken cancellationToken);

    Task<bool> ExistsAsync(
        string bucket,
        string key,
        CancellationToken cancellationToken);

    Task<StoredObject?> GetAsync(
        string bucket,
        string key,
        CancellationToken cancellationToken);

    /// <summary>Creates a read-only presigned URL with a bounded lifetime.</summary>
    Task<string> CreateReadUrlAsync(
        string bucket,
        string key,
        TimeSpan lifetime,
        CancellationToken cancellationToken);
}
