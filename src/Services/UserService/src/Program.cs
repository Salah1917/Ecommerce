using Ecommerce.ServiceDefaults.Extensions;
using Ecommerce.ServiceDefaults.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using UserService.Api.Consumers;
using UserService.Api.Data;
using UserService.Api.Services;

var builder = WebApplication.CreateBuilder(args);

var isTesting = builder.Environment.IsEnvironment("Testing");

builder.AddEcommerceServiceDefaults("user-service");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddEcommerceJwtAuthentication(builder.Configuration);
builder.Services.AddEcommerceInternalApiKey(builder.Configuration);

builder.Services.AddDbContext<UserDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
{
    var options = ConfigurationOptions.Parse(
        builder.Configuration["Redis:Url"] ?? "localhost:6379");
    options.AbortOnConnectFail = false;

    return ConnectionMultiplexer.Connect(options);
});

builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = builder.Configuration["Redis:Url"] ?? "localhost:6379";
    options.InstanceName = "ecommerce:";
});

builder.Services
    .AddHealthChecks()
    .AddDbContextCheck<UserDbContext>("user-db", tags: ["ready"])
    .AddEcommerceRedisHealthCheck();

builder.Services.AddScoped<UserManager>();
builder.Services.AddSingleton<IProfileCache, DistributedProfileCache>();

var authServiceUrl = builder.Configuration["Services:Auth"] ?? "http://auth-service:8080/";

builder.Services.AddHttpClient<IAuthTokenRevoker, AuthTokenRevoker>((provider, client) =>
{
    var internalApi = provider.GetRequiredService<IOptions<InternalApiOptions>>().Value;

    client.BaseAddress = new Uri(
        authServiceUrl.EndsWith('/') ? authServiceUrl : $"{authServiceUrl}/");

    if (!string.IsNullOrWhiteSpace(internalApi.Key))
    {
        client.DefaultRequestHeaders.TryAddWithoutValidation(
            internalApi.HeaderName, internalApi.Key);
    }
})
.AddCorrelationIdPropagation();

builder.AddEcommerceMassTransit(bus =>
{
    bus.AddConsumer<UserRegisteredConsumer>();
    bus.AddConsumer<UserStatusChangedConsumer>();

    if (!isTesting && builder.Configuration.GetValue("Messaging:UseOutbox", true))
    {
        bus.AddEcommerceEntityFrameworkOutbox<UserDbContext>();
    }
});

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
