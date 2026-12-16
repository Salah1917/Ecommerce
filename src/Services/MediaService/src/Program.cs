using Ecommerce.ServiceDefaults.Extensions;
using MediaService.Api.HostedServices;
using MediaService.Api.Options;
using MediaService.Api.Services;
using Minio;
using SkiaSharp;

var builder = WebApplication.CreateBuilder(args);

builder.AddEcommerceServiceDefaults("media-service");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddEcommerceJwtAuthentication(builder.Configuration);

builder.Services.Configure<MinioOptions>(
    builder.Configuration.GetSection(MinioOptions.SectionName));
builder.Services.Configure<MediaOptions>(
    builder.Configuration.GetSection(MediaOptions.SectionName));

builder.Services.AddSingleton<IMinioClient>(_ =>
{
    var options = builder.Configuration
        .GetSection(MinioOptions.SectionName)
        .Get<MinioOptions>() ?? new MinioOptions();

    return new MinioClient()
        .WithEndpoint(options.Endpoint)
        .WithCredentials(options.AccessKey, options.SecretKey)
        .WithSSL(options.UseSsl)
        .Build();
});

builder.Services.AddSingleton<ISystemClock, SystemClock>();
builder.Services.AddSingleton<IObjectStorage, MinioObjectStorage>();
builder.Services.AddSingleton<IImageProcessor, SkiaImageProcessor>();
builder.Services.AddScoped<MediaManager>();
builder.Services.AddHostedService<MediaBucketInitializer>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseEcommerceObservability();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapEcommerceServiceEndpoints();

app.Run();

/// <summary>Exposed so integration tests can host the API with WebApplicationFactory.</summary>
public partial class Program;
