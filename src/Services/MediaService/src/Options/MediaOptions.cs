namespace MediaService.Api.Options;

public sealed class MediaOptions
{
    public const string SectionName = "Media";

    /// <summary>Hard upload ceiling. Anything larger is rejected with 413.</summary>
    public long MaxUploadBytes { get; set; } = 5 * 1024 * 1024;

    public int ThumbnailSize { get; set; } = 300;

    public int MediumSize { get; set; } = 800;
}
