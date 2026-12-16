namespace MediaService.Api.Options;

public sealed class MinioOptions
{
    public const string SectionName = "Minio";

    public string Endpoint { get; set; } = "localhost:9000";

    /// <summary>Server-side credential. Never returned to clients.</summary>
    public string AccessKey { get; set; } = string.Empty;

    /// <summary>Server-side credential. Never returned to clients.</summary>
    public string SecretKey { get; set; } = string.Empty;

    public bool UseSsl { get; set; }

    public string ProductsBucket { get; set; } = "products";

    public string AvatarsBucket { get; set; } = "avatars";

    public string BannersBucket { get; set; } = "banners";

    /// <summary>Lifetime of read-only presigned URLs, in minutes.</summary>
    public int SignedUrlExpiryMinutes { get; set; } = 60;
}
