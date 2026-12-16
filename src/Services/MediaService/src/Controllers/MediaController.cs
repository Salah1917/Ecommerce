using MediaService.Api.Contracts;
using MediaService.Api.Options;
using MediaService.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace MediaService.Api.Controllers;

[ApiController]
[Route("api/media")]
public sealed class MediaController : ControllerBase
{
    private readonly MediaManager _media;
    private readonly MediaOptions _options;

    public MediaController(MediaManager media, IOptions<MediaOptions> options)
    {
        _media = media;
        _options = options.Value;
    }

    /// <summary>
    /// Admin image upload. Rejects missing files with 400, oversized files with
    /// 413, and anything that is not a real JPEG/PNG/WebP with 422.
    /// </summary>
    [HttpPost("upload")]
    [Authorize(Roles = "admin")]
    public async Task<IActionResult> Upload(
        [FromForm] IFormFile? file,
        [FromForm] string? bucket,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "No file uploaded",
                detail: "A file is required.");
        }

        if (file.Length > _options.MaxUploadBytes)
        {
            return Problem(
                statusCode: StatusCodes.Status413PayloadTooLarge,
                title: "Payload too large",
                detail: $"Files must be {_options.MaxUploadBytes / (1024 * 1024)} MB or smaller.");
        }

        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, cancellationToken);

        var result = await _media.UploadAsync(
            bucket, buffer.ToArray(), cancellationToken);

        if (!result.Succeeded)
        {
            return Problem(statusCode: result.StatusCode, detail: result.Error);
        }

        return Ok(MediaUploadResponse.From(result.Value!));
    }

    /// <summary>
    /// Returns a one-hour, read-only presigned URL. Credentials never leave the
    /// server, and callers only receive a signed URL.
    /// </summary>
    [HttpGet("signed-url")]
    [Authorize]
    public async Task<IActionResult> SignedUrl(
        [FromQuery(Name = "key")] string? key,
        CancellationToken cancellationToken)
    {
        var result = await _media.CreateSignedUrlAsync(key, cancellationToken);

        if (!result.Succeeded)
        {
            return Problem(statusCode: result.StatusCode, detail: result.Error);
        }

        return Ok(new SignedUrlResponse(
            result.Value!.Url, result.Value.ExpiresInSeconds));
    }

    /// <summary>
    /// Public storefront read. The literal <c>signed-url</c> route wins over this
    /// catch-all, so the two never collide.
    /// </summary>
    [HttpGet("{**key}")]
    [AllowAnonymous]
    public async Task<IActionResult> Get(
        string key,
        CancellationToken cancellationToken)
    {
        var result = await _media.OpenAsync(key, cancellationToken);

        if (!result.Succeeded)
        {
            return Problem(statusCode: result.StatusCode, detail: result.Error);
        }

        var stored = result.Value!;

        Response.Headers.CacheControl = "public,max-age=31536000,immutable";

        return File(
            stored.Content,
            stored.ContentType,
            enableRangeProcessing: true);
    }
}
