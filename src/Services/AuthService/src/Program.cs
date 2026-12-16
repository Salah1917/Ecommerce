using System.Threading.RateLimiting;
using AuthService.Api.Controllers;
using AuthService.Api.Data;
using AuthService.Api.Security;
using AuthService.Api.Services;
using Ecommerce.ServiceDefaults.Extensions;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

var isTesting = builder.Environment.IsEnvironment("Testing");

builder.AddEcommerceServiceDefaults("auth-service");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddEcommerceJwtAuthentication(builder.Configuration);
builder.Services.AddEcommerceInternalApiKey(builder.Configuration);

builder.Services.AddDbContext<AuthDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
{
    var options = ConfigurationOptions.Parse(
        builder.Configuration["Redis:Url"] ?? "localhost:6379");
    options.AbortOnConnectFail = false;

    return ConnectionMultiplexer.Connect(options);
});

builder.Services.AddScoped<AuthManager>();
builder.Services.AddSingleton<TokenHasher>();
builder.Services.AddSingleton<AccessTokenService>();

builder.Services
    .AddHealthChecks()
    .AddDbContextCheck<AuthDbContext>("auth-db", tags: ["ready"])
    .AddEcommerceRedisHealthCheck();

builder.AddEcommerceMassTransit(bus =>
{
    if (!isTesting && builder.Configuration.GetValue("Messaging:UseOutbox", true))
    {
        bus.AddEcommerceEntityFrameworkOutbox<AuthDbContext>();
    }
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy(AuthRateLimitPolicies.Auth, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = isTesting
                    ? 1_000_000
                    : builder.Configuration.GetValue("RateLimiting:AuthPermitLimit", 30),
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseEcommerceObservability();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapEcommerceServiceEndpoints();

app.Run();

/// <summary>Exposed so integration tests can host the API with WebApplicationFactory.</summary>
public partial class Program;
