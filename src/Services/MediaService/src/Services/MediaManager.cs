using MediaService.Api.Models;
using MediaService.Api.Options;
using Microsoft.Extensions.Options;

namespace MediaService.Api.Services;

/// <summary>
/// Orchestrates validation, derivation, and storage. Keys are
/// <c>{bucket}/{yyyy}/{MM}/{guid}{ext}</c>; the bucket segment keeps presigned URLs
/// and public reads self-describing without exposing storage internals.
/// </summary>
public sealed class MediaManager
{
    private readonly IObjectStorage _storage;
    private readonly IImageProcessor _images;
    private readonly ISystemClock _clock;
    private readonly MinioOptions _minio;
    private readonly MediaOptions _media;
    private readonly ILogger<MediaManager> _logger;

    public MediaManager(
        IObjectStorage storage,
        IImageProcessor images,
        ISystemClock clock,
        IOptions<MinioOptions> minio,
        IOptions<MediaOptions> media,
        ILogger<MediaManager> logger)
    {
        _storage = storage;
        _images = images;
        _clock = clock;
        _minio = minio.Value;
        _media = media.Value;
        _logger = logger;

        Buckets = new HashSet<string>(
            new[]
            {
                _minio.ProductsBucket,
                _minio.AvatarsBucket,
                _minio.BannersBucket
            },
            StringComparer.Ordinal);
    }

    public IReadOnlySet<string> Buckets { get; }

    public async Task<ServiceResult<MediaUpload>> UploadAsync(
        string? bucket,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken)
    {
        var target = string.IsNullOrWhiteSpace(bucket)
            ? _minio.ProductsBucket
            : bucket.Trim().ToLowerInvariant();

        if (!Buckets.Contains(target))
        {
            return ServiceResult<MediaUpload>.Validation(
                $"bucket must be one of: {string.Join(", ", Buckets.Order())}.");
        }

        if (content.Length == 0)
        {
            return ServiceResult<MediaUpload>.Fail(
                StatusCodes.Status400BadRequest,
                "A file is required.");
        }

        if (content.Length > _media.MaxUploadBytes)
        {
            return ServiceResult<MediaUpload>.Fail(
                StatusCodes.Status413PayloadTooLarge,
                $"Files must be {_media.MaxUploadBytes / (1024 * 1024)} MB or smaller.");
        }

        var processed = _images.Process(content.Span);

        if (!processed.Succeeded)
        {
            return ServiceResult<MediaUpload>.Validation(processed.Error!);
        }

        var image = processed.Image!;
        var key = BuildKey(target, image.Extension);

        var thumbnailKey = ReplaceExtension(key, "_thumb.webp");
        var mediumKey = ReplaceExtension(key, "_medium.webp");

        var (_, objectKey) = Split(key);

        await _storage.PutAsync(
            target, objectKey, image.Original, image.ContentType, cancellationToken);

        await _storage.PutAsync(
            target,
            Split(thumbnailKey).ObjectKey,
            image.Thumbnail,
            "image/webp",
            cancellationToken);

        await _storage.PutAsync(
            target,
            Split(mediumKey).ObjectKey,
            image.Medium,
            "image/webp",
            cancellationToken);

        // Object key/size only: never the (signed/public) URLs just built.
        _logger.LogInformation(
            "Stored uploaded media {MediaKey} in bucket {Bucket} ({Bytes} bytes)",
            key,
            target,
            image.Original.Length);

        return ServiceResult<MediaUpload>.Ok(new MediaUpload(
            key,
            PublicUrl(key),
            thumbnailKey,
            PublicUrl(thumbnailKey),
            mediumKey,
            PublicUrl(mediumKey),
            image.ContentType,
            image.Width,
            image.Height,
            image.Original.Length));
    }

    public async Task<ServiceResult<StoredObject>> OpenAsync(
        string? key,
        CancellationToken cancellationToken)
    {
        if (!TryParse(key, out var bucket, out var objectKey))
        {
            return ServiceResult<StoredObject>.NotFound("Media object not found.");
        }

        var stored = await _storage.GetAsync(bucket, objectKey, cancellationToken);

        return stored is null
            ? ServiceResult<StoredObject>.NotFound("Media object not found.")
            : ServiceResult<StoredObject>.Ok(stored);
    }

    public async Task<ServiceResult<SignedUrl>> CreateSignedUrlAsync(
        string? key,
        CancellationToken cancellationToken)
    {
        if (!TryParse(key, out var bucket, out var objectKey))
        {
            return ServiceResult<SignedUrl>.NotFound("Media object not found.");
        }

        if (!await _storage.ExistsAsync(bucket, objectKey, cancellationToken))
        {
            return ServiceResult<SignedUrl>.NotFound("Media object not found.");
        }

        var lifetime = TimeSpan.FromMinutes(
            Math.Max(1, _minio.SignedUrlExpiryMinutes));

        var url = await _storage.CreateReadUrlAsync(
            bucket, objectKey, lifetime, cancellationToken);

        // The signed URL itself is a bearer credential and is never logged.
        _logger.LogDebug(
            "Created signed read URL for {Bucket}/{ObjectKey} (expires in {LifetimeMinutes} minutes)",
            bucket,
            objectKey,
            lifetime.TotalMinutes);

        return ServiceResult<SignedUrl>.Ok(
            new SignedUrl(url, (int)lifetime.TotalSeconds));
    }

    public bool TryParse(
        string? key,
        out string bucket,
        out string objectKey)
    {
        bucket = string.Empty;
        objectKey = string.Empty;

        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        var normalized = key.Trim().TrimStart('/');

        if (normalized.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        var separator = normalized.IndexOf('/');

        if (separator <= 0 || separator >= normalized.Length - 1)
        {
            return false;
        }

        bucket = normalized[..separator];
        objectKey = normalized[(separator + 1)..];

        return Buckets.Contains(bucket) && objectKey.Length > 0;
    }

    private string BuildKey(string bucket, string extension)
    {
        var now = _clock.UtcNow;

        return $"{bucket}/{now:yyyy}/{now:MM}/{Guid.NewGuid():N}{extension}";
    }

    private static string ReplaceExtension(string key, string suffix)
    {
        var lastSegmentStart = key.LastIndexOf('/') + 1;
        var lastDot = key.LastIndexOf('.');

        // Append the suffix to the file name and swap the extension.
        if (lastDot <= lastSegmentStart)
        {
            return key + suffix;
        }

        var name = key[..lastDot];

        return $"{name}{suffix}";
    }

    private static (string Bucket, string ObjectKey) Split(string key)
    {
        var separator = key.IndexOf('/');

        return (key[..separator], key[(separator + 1)..]);
    }

    private static string PublicUrl(string key) => $"/api/media/{key}";
}
