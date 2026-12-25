using MediaService.Api.Models;

namespace MediaService.Api.Services;

/// <summary>
/// Validates uploaded bytes by magic number and produces the original, thumbnail,
/// and medium renditions. Implementations must not trust the client content type.
/// </summary>
public interface IImageProcessor
{
    ImageProcessingResult Process(ReadOnlySpan<byte> content);
}
