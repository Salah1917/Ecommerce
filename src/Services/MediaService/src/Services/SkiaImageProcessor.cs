using MediaService.Api.Models;
using MediaService.Api.Options;
using Microsoft.Extensions.Options;
using SkiaSharp;

namespace MediaService.Api.Services;

/// <summary>
/// SkiaSharp (MIT) implementation. The content type is decided from the file's
/// magic bytes, never from the multipart header, so renamed executables or HTML
/// payloads are rejected with 422.
/// </summary>
public sealed class SkiaImageProcessor : IImageProcessor
{
    private const int JpegQuality = 85;

    private readonly MediaOptions _options;

    public SkiaImageProcessor(IOptions<MediaOptions> options)
    {
        _options = options.Value;
    }

    public ImageProcessingResult Process(ReadOnlySpan<byte> content)
    {
        var format = DetectFormat(content);

        if (format is null)
        {
            return ImageProcessingResult.Unsupported();
        }

        using var decoded = SKBitmap.Decode(content.ToArray());

        if (decoded is null || decoded.Width <= 0 || decoded.Height <= 0)
        {
            return ImageProcessingResult.Corrupt();
        }

        try
        {
            using var thumbnail = ResizeToFit(decoded, _options.ThumbnailSize);
            using var medium = ResizeToFit(decoded, _options.MediumSize);

            return ImageProcessingResult.Ok(new ProcessedImage(
                content.ToArray(),
                format.Value.ContentType,
                format.Value.Extension,
                decoded.Width,
                decoded.Height,
                Encode(thumbnail),
                Encode(medium)));
        }
        catch (Exception)
        {
            return ImageProcessingResult.Corrupt();
        }
    }

    private static (string ContentType, string Extension)? DetectFormat(
        ReadOnlySpan<byte> content)
    {
        if (content.Length >= 3 &&
            content[0] == 0xFF &&
            content[1] == 0xD8 &&
            content[2] == 0xFF)
        {
            return ("image/jpeg", ".jpg");
        }

        if (content.Length >= 8 &&
            content[0] == 0x89 &&
            content[1] == 0x50 &&
            content[2] == 0x4E &&
            content[3] == 0x47 &&
            content[4] == 0x0D &&
            content[5] == 0x0A &&
            content[6] == 0x1A &&
            content[7] == 0x0A)
        {
            return ("image/png", ".png");
        }

        if (content.Length >= 12 &&
            content[0] == 0x52 &&
            content[1] == 0x49 &&
            content[2] == 0x46 &&
            content[3] == 0x46 &&
            content[8] == 0x57 &&
            content[9] == 0x45 &&
            content[10] == 0x42 &&
            content[11] == 0x50)
        {
            return ("image/webp", ".webp");
        }

        return null;
    }

    private static SKBitmap ResizeToFit(SKBitmap source, int box)
    {
        var scale = Math.Min(
            (float)box / source.Width,
            (float)box / source.Height);

        if (scale >= 1f)
        {
            return source.Copy();
        }

        var width = Math.Max(1, (int)Math.Round(source.Width * scale));
        var height = Math.Max(1, (int)Math.Round(source.Height * scale));

        var info = new SKImageInfo(
            width, height, SKColorType.Rgba8888, SKAlphaType.Premul);

        return source.Resize(
                   info,
                   new SKSamplingOptions(
                       SKFilterMode.Linear, SKMipmapMode.Linear)) ??
               source.Copy();
    }

    private static byte[] Encode(SKBitmap bitmap)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Webp, JpegQuality)
                         ?? throw new InvalidOperationException(
                             "SkiaSharp could not encode the rendition.");

        return data.ToArray();
    }
}
