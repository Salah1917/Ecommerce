namespace MediaService.Api.Contracts;

public sealed record MediaUploadResponse(
    string Key,
    string Url,
    string ThumbnailKey,
    string ThumbnailUrl,
    string MediumKey,
    string MediumUrl,
    string ContentType,
    int Width,
    int Height,
    long SizeBytes)
{
    public static MediaUploadResponse From(Models.MediaUpload upload) =>
        new(
            upload.Key,
            upload.Url,
            upload.ThumbnailKey,
            upload.ThumbnailUrl,
            upload.MediumKey,
            upload.MediumUrl,
            upload.ContentType,
            upload.Width,
            upload.Height,
            upload.SizeBytes);
}

public sealed record SignedUrlResponse(string Url, int ExpiresInSeconds);
