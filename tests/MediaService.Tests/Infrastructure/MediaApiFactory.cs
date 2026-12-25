using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using MediaService.Api.Services;

namespace MediaService.Tests.Infrastructure;

public sealed class MediaApiFactory : WebApplicationFactory<Program>
{
    public FakeObjectStorage Storage { get; } = new();

    public FakeImageProcessor Images { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureLogging(logging => logging.ClearProviders());

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] =
                    "integration-test-secret-that-is-at-least-32-characters",
                ["Jwt:Issuer"] = "ecommerce-auth",
                ["Jwt:Audience"] = "ecommerce-api",
                ["Minio:Endpoint"] = "localhost:9000",
                ["Minio:AccessKey"] = "test-access",
                ["Minio:SecretKey"] = "test-secret",
                ["Minio:UseSsl"] = "false",
                ["Minio:ProductsBucket"] = "products",
                ["Minio:AvatarsBucket"] = "avatars",
                ["Minio:BannersBucket"] = "banners",
                ["Minio:SignedUrlExpiryMinutes"] = "60",
                ["Media:MaxUploadBytes"] = "5242880"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IObjectStorage>();
            services.AddSingleton<IObjectStorage>(Storage);

            services.RemoveAll<IImageProcessor>();
            services.AddSingleton<IImageProcessor>(Images);

            services.RemoveAll<ISystemClock>();
            services.AddSingleton<ISystemClock>(
                new FixedClock(
                    new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero)));

            services.PostConfigure<
                Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerOptions>(
                Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults
                    .AuthenticationScheme,
                options =>
                {
                    options.TokenValidationParameters.IssuerSigningKey =
                        new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
                            System.Text.Encoding.UTF8.GetBytes(TestTokens.Secret));
                    options.TokenValidationParameters.ValidIssuer = "ecommerce-auth";
                    options.TokenValidationParameters.ValidAudience = "ecommerce-api";
                });
        });
    }
}

public sealed class MediaTestClient
{
    private readonly HttpClient _client;

    public MediaTestClient(MediaApiFactory factory)
    {
        _client = factory.CreateClient(
            new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    public Task<HttpResponseMessage> UploadAsync(
        byte[] content,
        string fileName = "photo.png",
        string? bucket = null,
        string? role = "admin")
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", fileName);

        if (bucket is not null)
        {
            form.Add(new StringContent(bucket), "bucket");
        }

        return SendAsync(
            HttpMethod.Post,
            "/api/media/upload",
            form,
            role is null ? null : TestTokens.Create(Guid.NewGuid(), role));
    }

    public Task<HttpResponseMessage> UploadWithoutFileAsync(string? role = "admin")
    {
        var form = new MultipartFormDataContent();
        form.Add(new StringContent("products"), "bucket");

        return SendAsync(
            HttpMethod.Post,
            "/api/media/upload",
            form,
            role is null ? null : TestTokens.Create(Guid.NewGuid(), role));
    }

    public Task<HttpResponseMessage> SignedUrlAsync(
        string? key,
        string? role = "customer")
    {
        var url = $"/api/media/signed-url?key={Uri.EscapeDataString(key ?? string.Empty)}";

        return SendAsync(
            HttpMethod.Get,
            url,
            content: null,
            role is null ? null : TestTokens.Create(Guid.NewGuid(), role));
    }

    public Task<HttpResponseMessage> GetPublicAsync(string key) =>
        SendAsync(HttpMethod.Get, $"/api/media/{key}", content: null, token: null);

    public async Task<T?> ReadAsync<T>(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();

        return JsonSerializer.Deserialize<T>(json, TestJson.Options);
    }

    private Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string url,
        HttpContent? content,
        string? token)
    {
        var request = new HttpRequestMessage(method, url) { Content = content };

        if (token is not null)
        {
            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", token);
        }

        return _client.SendAsync(request);
    }
}
