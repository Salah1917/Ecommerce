using MediaService.Api.Models;
using MediaService.Api.Services;

namespace MediaService.Tests.Infrastructure;

/// <summary>
/// Magic-byte aware stand-in for SkiaSharp. Real decoding is covered by the
/// production adapter's compile-time API usage; tests only need stable renditions.
/// </summary>
public sealed class FakeImageProcessor : IImageProcessor
{
    public static readonly byte[] Thumbnail = [0xAA, 0xBB, 0xCC];

    public static readonly byte[] Medium = [0xDD, 0xEE, 0xFF];

    public ImageProcessingResult Process(ReadOnlySpan<byte> content)
    {
        var format = Detect(content);

        if (format is null)
        {
            return ImageProcessingResult.Unsupported();
        }

        return ImageProcessingResult.Ok(new ProcessedImage(
            content.ToArray(),
            format.Value.ContentType,
            format.Value.Extension,
            1200,
            800,
            Thumbnail,
            Medium));
    }

    private static (string ContentType, string Extension)? Detect(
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
            content[3] == 0x47)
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
}
