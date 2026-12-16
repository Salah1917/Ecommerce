using ApiGateway.Configuration;
using ApiGateway.Health;
using ApiGateway.Middleware;
using ApiGateway.Proxy;
using ApiGateway.RateLimiting;
using Ecommerce.ServiceDefaults.Extensions;
using Ecommerce.ServiceDefaults.Observability;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;
using Prometheus;
using StackExchange.Redis;
using Yarp.ReverseProxy.Transforms;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEcommerceJwtAuthentication(builder.Configuration);

// Shared observability: unhandled exceptions are logged once and mapped to
// ProblemDetails (see LoggingExceptionHandler), and the correlation-id
// handler propagates X-Request-Id to downstream probes/clients.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<LoggingExceptionHandler>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<CorrelationIdHandler>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.Configure<GatewayServicesOptions>(
    builder.Configuration.GetSection(GatewayServicesOptions.SectionName));
builder.Services.Configure<GatewayRateLimitOptions>(
    builder.Configuration.GetSection(GatewayRateLimitOptions.SectionName));
builder.Services.Configure<GatewayCorsOptions>(
    builder.Configuration.GetSection(GatewayCorsOptions.SectionName));

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(
        GatewayRouteTable.AuthenticatedPolicy,
        policy => policy.RequireAuthenticatedUser());

    options.AddPolicy(
        GatewayRouteTable.AdminPolicy,
        policy => policy.RequireAuthenticatedUser().RequireRole("admin"));
});

var redisUrl = builder.Configuration["Redis:Url"];
var useInMemoryStore =
    builder.Environment.IsEnvironment("Testing") ||
    string.IsNullOrWhiteSpace(redisUrl) ||
    string.Equals(
        builder.Configuration["RateLimiting:Store"],
        "memory",
        StringComparison.OrdinalIgnoreCase);

if (useInMemoryStore)
{
    builder.Services.AddSingleton<IRateLimitStore, InMemoryRateLimitStore>();
}
else
{
    builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
    {
        var options = ConfigurationOptions.Parse(redisUrl!);
        options.AbortOnConnectFail = false;

        return ConnectionMultiplexer.Connect(options);
    });

    builder.Services.AddSingleton<IRateLimitStore, RedisSlidingWindowRateLimitStore>();
}

builder.Services.AddHttpClient(GatewayHealthProbe.HttpClientName, client =>
{
    client.Timeout = TimeSpan.FromSeconds(2);
})
.AddCorrelationIdPropagation();

builder.Services.AddSingleton<IGatewayHealthProbe, GatewayHealthProbe>();

var serviceOptions = builder.Configuration
    .GetSection(GatewayServicesOptions.SectionName)
    .Get<GatewayServicesOptions>() ?? new GatewayServicesOptions();

var (routes, clusters) = GatewayRouteTable.Build(serviceOptions);

builder.Services
    .AddReverseProxy()
    .LoadFromMemory(routes, clusters)
    .AddTransforms<GatewayTransformProvider>();

builder.Services.AddCors();

// The policy is built when CORS options are first resolved (after the host has
// finished loading configuration), so origins supplied through environment
// variables or test overrides are honoured.
builder.Services
    .AddOptions<CorsOptions>()
    .Configure<IOptions<GatewayCorsOptions>>((cors, configured) =>
    {
        var allowedOrigins = configured.Value.AllowedOrigins;

        cors.AddPolicy(GatewayCorsPolicy.Name, policy =>
        {
            if (allowedOrigins.Length == 0)
            {
                policy.AllowAnyOrigin();
            }
            else
            {
                policy.WithOrigins(allowedOrigins);
            }

            policy
                .AllowAnyHeader()
                .AllowAnyMethod()
                .WithExposedHeaders(
                    RequestIdMiddleware.HeaderName,
                    "X-RateLimit-Limit",
                    "X-RateLimit-Remaining",
                    "X-RateLimit-Reset",
                    "X-RateLimit-Tier",
                    "Retry-After");
        });
    });

var app = builder.Build();

// Never log the Redis URL itself: it can embed credentials.
app.Logger.LogInformation(
    "Gateway rate limiting backed by {RateLimitStore}",
    useInMemoryStore ? "in-memory store" : "Redis");

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseMiddleware<RequestIdMiddleware>();
app.UseExceptionHandler();
app.UseMiddleware<GatewayRequestLoggingMiddleware>();
app.UseRouting();
app.UseCors(GatewayCorsPolicy.Name);
app.UseHttpMetrics();
app.UseAuthentication();
app.UseMiddleware<GatewayRateLimitMiddleware>();
app.UseAuthorization();

app.MapGet("/health", async (
    IGatewayHealthProbe probe,
    CancellationToken cancellationToken) =>
{
    var services = await probe.CheckAsync(cancellationToken);
    var gateway = services.Values.All(status => status == "ok")
        ? "ok"
        : "degraded";

    return Results.Json(new { gateway, services });
});

app.MapGet("/ready", () => Results.Json(new { status = "ready" }));

app.MapMetrics("/metrics");
app.MapReverseProxy();

app.Run();

/// <summary>Exposed so integration tests can host the gateway.</summary>
public partial class Program;
