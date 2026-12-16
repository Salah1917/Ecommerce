namespace MediaService.Api.Models;

/// <summary>An object fetched from storage, buffered in memory.</summary>
public sealed class StoredObject : IAsyncDisposable
{
    public StoredObject(Stream content, string contentType, long length)
    {
        Content = content;
        ContentType = contentType;
        Length = length;
    }

    public Stream Content { get; }

    public string ContentType { get; }

    public long Length { get; }

    public ValueTask DisposeAsync() => Content.DisposeAsync();
}

/// <summary>
/// An accepted image plus the two derived renditions the storefront needs.
/// </summary>
public sealed record ProcessedImage(
    byte[] Original,
    string ContentType,
    string Extension,
    int Width,
    int Height,
    byte[] Thumbnail,
    byte[] Medium);

public enum ImageFailure
{
    None,
    UnsupportedFormat,
    Corrupt
}

public sealed record ImageProcessingResult(
    ProcessedImage? Image,
    ImageFailure Failure,
    string? Error)
{
    public bool Succeeded => Image is not null;

    public static ImageProcessingResult Ok(ProcessedImage image) =>
        new(image, ImageFailure.None, null);

    public static ImageProcessingResult Unsupported() =>
        new(
            null,
            ImageFailure.UnsupportedFormat,
            "Unsupported image format. Only JPEG, PNG, and WebP are allowed.");

    public static ImageProcessingResult Corrupt() =>
        new(null, ImageFailure.Corrupt, "The image file is corrupt or unreadable.");
}

public sealed record MediaUpload(
    string Key,
    string Url,
    string ThumbnailKey,
    string ThumbnailUrl,
    string MediumKey,
    string MediumUrl,
    string ContentType,
    int Width,
    int Height,
    long SizeBytes);

public sealed record SignedUrl(string Url, int ExpiresInSeconds);

