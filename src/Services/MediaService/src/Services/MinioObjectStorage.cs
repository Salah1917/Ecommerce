using MediaService.Api.Models;
using MediaService.Api.Options;
using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel.Args;
using Minio.Exceptions;

namespace MediaService.Api.Services;

/// <summary>
/// MinIO-backed storage. Credentials stay in configuration; callers only ever see
/// object keys or time-limited presigned URLs.
/// </summary>
public sealed class MinioObjectStorage : IObjectStorage
{
    private readonly IMinioClient _client;
    private readonly MinioOptions _options;
    private readonly ILogger<MinioObjectStorage> _logger;

    public MinioObjectStorage(
        IMinioClient client,
        IOptions<MinioOptions> options,
        ILogger<MinioObjectStorage> logger)
    {
        _client = client;
        _options = options.Value;
        _logger = logger;
    }

    public async Task EnsureBucketsAsync(CancellationToken cancellationToken)
    {
        foreach (var bucket in Buckets())
        {
            var exists = await _client.BucketExistsAsync(
                new BucketExistsArgs().WithBucket(bucket),
                cancellationToken);

            if (!exists)
            {
                await _client.MakeBucketAsync(
                    new MakeBucketArgs().WithBucket(bucket),
                    cancellationToken);

                _logger.LogInformation("Created media bucket {Bucket}", bucket);
            }
        }
    }

    public async Task PutAsync(
        string bucket,
        string key,
        ReadOnlyMemory<byte> content,
        string contentType,
        CancellationToken cancellationToken)
    {
        await using var stream = new MemoryStream(content.ToArray(), writable: false);

        await _client.PutObjectAsync(
            new PutObjectArgs()
                .WithBucket(bucket)
                .WithObject(key)
                .WithStreamData(stream)
                .WithObjectSize(stream.Length)
                .WithContentType(contentType),
            cancellationToken);
    }

    public async Task<bool> ExistsAsync(
        string bucket,
        string key,
        CancellationToken cancellationToken)
    {
        try
        {
            await _client.StatObjectAsync(
                new StatObjectArgs().WithBucket(bucket).WithObject(key),
                cancellationToken);

            return true;
        }
        catch (MinioException exception)
        {
            _logger.LogDebug(
                exception,
                "Object {Bucket}/{Key} was not found",
                bucket,
                key);

            return false;
        }
    }

    public async Task<StoredObject?> GetAsync(
        string bucket,
        string key,
        CancellationToken cancellationToken)
    {
        var buffer = new MemoryStream();

        try
        {
            var stat = await _client.GetObjectAsync(
                new GetObjectArgs()
                    .WithBucket(bucket)
                    .WithObject(key)
                    .WithCallbackStream(
                        (stream, token) => stream.CopyToAsync(buffer, token)),
                cancellationToken);

            buffer.Position = 0;

            return new StoredObject(
                buffer,
                stat.ContentType ?? "application/octet-stream",
                buffer.Length);
        }
        catch (MinioException exception)
        {
            await buffer.DisposeAsync();

            _logger.LogWarning(
                exception,
                "Could not read object {Bucket}/{Key}",
                bucket,
                key);

            return null;
        }
    }

    public Task<string> CreateReadUrlAsync(
        string bucket,
        string key,
        TimeSpan lifetime,
        CancellationToken cancellationToken) =>
        _client.PresignedGetObjectAsync(
            new PresignedGetObjectArgs()
                .WithBucket(bucket)
                .WithObject(key)
                .WithExpiry((int)Math.Max(1, lifetime.TotalSeconds)));

    private string[] Buckets() =>
        new[]
        {
            _options.ProductsBucket,
            _options.AvatarsBucket,
            _options.BannersBucket
        }
        .Where(bucket => !string.IsNullOrWhiteSpace(bucket))
        .Distinct(StringComparer.Ordinal)
        .ToArray();
}
