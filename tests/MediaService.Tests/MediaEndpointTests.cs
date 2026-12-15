using System.Net;
using MediaService.Tests.Infrastructure;
using Xunit;

namespace MediaService.Tests;

public sealed class MediaEndpointTests
{
    [Fact]
    public async Task Admin_upload_stores_original_thumbnail_and_medium()
    {
        using var factory = new MediaApiFactory();
        var client = new MediaTestClient(factory);
        var content = Png();

        var response = await client.UploadAsync(content);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = (await client.ReadAsync<MediaUploadBody>(response))!;

        Assert.StartsWith("products/2026/12/", body.Key);
        Assert.EndsWith(".png", body.Key);
        Assert.Equal("image/png", body.ContentType);
        Assert.Equal(1200, body.Width);
        Assert.Equal(800, body.Height);
        Assert.Equal(content.Length, body.SizeBytes);
        Assert.Equal($"/api/media/{body.Key}", body.Url);
        Assert.EndsWith("_thumb.webp", body.ThumbnailKey);
        Assert.EndsWith("_medium.webp", body.MediumKey);

        var objectKey = body.Key["products/".Length..];

        Assert.True(factory.Storage.Contains("products", objectKey));
        Assert.True(factory.Storage.Contains(
            "products", objectKey[..^".png".Length] + "_thumb.webp"));
        Assert.True(factory.Storage.Contains(
            "products", objectKey[..^".png".Length] + "_medium.webp"));
    }

    [Fact]
    public async Task Upload_without_a_file_returns_400()
    {
        using var factory = new MediaApiFactory();
        var client = new MediaTestClient(factory);

        var response = await client.UploadWithoutFileAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Upload_rejects_files_over_five_megabytes_with_413()
    {
        using var factory = new MediaApiFactory();
        var client = new MediaTestClient(factory);
        var oversized = new byte[5 * 1024 * 1024 + 1];

        var response = await client.UploadAsync(oversized);

        Assert.Equal(
            HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task Upload_rejects_non_images_with_422()
    {
        using var factory = new MediaApiFactory();
        var client = new MediaTestClient(factory);

        var response = await client.UploadAsync(
            "this is definitely not an image"u8.ToArray());

        Assert.Equal(
            HttpStatusCode.UnprocessableEntity, response.StatusCode);

        var problem = (await client.ReadAsync<ProblemBody>(response))!;

        Assert.Contains("Unsupported image format", problem.Detail);
    }

    [Fact]
    public async Task Upload_rejects_files_that_only_claim_to_be_images()
    {
        using var factory = new MediaApiFactory();
        var client = new MediaTestClient(factory);

        var response = await client.UploadAsync(
            "<html><script>alert(1)</script></html>"u8.ToArray(),
            fileName: "avatar.png");

        Assert.Equal(
            HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Upload_requires_an_admin_token()
    {
        using var factory = new MediaApiFactory();
        var client = new MediaTestClient(factory);

        var anonymous = await client.UploadAsync(Png(), role: null);
        var customer = await client.UploadAsync(Png(), role: "customer");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, customer.StatusCode);
    }

    [Fact]
    public async Task Upload_honors_allowed_buckets_and_rejects_unknown_ones()
    {
        using var factory = new MediaApiFactory();
        var client = new MediaTestClient(factory);

        var avatar = await client.UploadAsync(Png(), bucket: "avatars");
        var unknown = await client.UploadAsync(Png(), bucket: "secrets");

        Assert.Equal(HttpStatusCode.OK, avatar.StatusCode);

        var body = (await client.ReadAsync<MediaUploadBody>(avatar))!;

        Assert.StartsWith("avatars/", body.Key);
        Assert.Equal(
            HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
    }

    [Fact]
    public async Task Upload_response_never_exposes_storage_credentials()
    {
        using var factory = new MediaApiFactory();
        var client = new MediaTestClient(factory);

        var response = await client.UploadAsync(Png());
        var json = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("test-access", json);
        Assert.DoesNotContain("test-secret", json);
        Assert.DoesNotContain("localhost:9000", json);
    }

    [Fact]
    public async Task Signed_url_returns_a_one_hour_read_only_link()
    {
        using var factory = new MediaApiFactory();
        var client = new MediaTestClient(factory);

        factory.Storage.Seed(
            "products", "2026/12/pic.png", Png(), "image/png");

        var response = await client.SignedUrlAsync(
            "products/2026/12/pic.png");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = (await client.ReadAsync<SignedUrlBody>(response))!;

        Assert.Equal(3600, body.ExpiresInSeconds);
        Assert.Contains("storage.test/products/2026/12/pic.png", body.Url);
    }

    [Fact]
    public async Task Signed_url_requires_authentication()
    {
        using var factory = new MediaApiFactory();
        var client = new MediaTestClient(factory);

        factory.Storage.Seed(
            "products", "2026/12/pic.png", Png(), "image/png");

        var response = await client.SignedUrlAsync(
            "products/2026/12/pic.png", role: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Signed_url_for_a_missing_object_returns_404()
    {
        using var factory = new MediaApiFactory();
        var client = new MediaTestClient(factory);

        var missing = await client.SignedUrlAsync(
            "products/2026/12/missing.png");
        var malformed = await client.SignedUrlAsync("not-a-key");

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, malformed.StatusCode);
    }

    [Fact]
    public async Task Public_get_streams_the_object_without_authentication()
    {
        using var factory = new MediaApiFactory();
        var client = new MediaTestClient(factory);
        var content = Png();

        factory.Storage.Seed(
            "products", "2026/12/pic.png", content, "image/png");

        var response = await client.GetPublicAsync(
            "products/2026/12/pic.png");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);

        var bytes = await response.Content.ReadAsByteArrayAsync();

        Assert.Equal(content, bytes);
        Assert.True(response.Headers.CacheControl?.Public);
    }

    [Fact]
    public async Task Public_get_for_a_missing_object_returns_404()
    {
        using var factory = new MediaApiFactory();
        var client = new MediaTestClient(factory);

        var response = await client.GetPublicAsync(
            "products/2026/12/missing.png");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static byte[] Png()
    {
        var bytes = new byte[16];
        bytes[0] = 0x89;
        bytes[1] = 0x50;
        bytes[2] = 0x4E;
        bytes[3] = 0x47;
        bytes[4] = 0x0D;
        bytes[5] = 0x0A;
        bytes[6] = 0x1A;
        bytes[7] = 0x0A;
        bytes[8] = 0x42;
        bytes[9] = 0x43;

        return bytes;
    }
}
