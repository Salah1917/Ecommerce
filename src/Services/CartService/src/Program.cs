using CartService.Api.Consumers;
using CartService.Api.Services;
using Ecommerce.ServiceDefaults.Extensions;
using Polly;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

builder.AddEcommerceServiceDefaults("cart-service");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddEcommerceJwtAuthentication(builder.Configuration);
builder.Services.AddEcommerceInternalApiKey(builder.Configuration);

builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
{
    var options = ConfigurationOptions.Parse(
        builder.Configuration["Redis:Url"] ?? "localhost:6379");
    options.AbortOnConnectFail = false;

    return ConnectionMultiplexer.Connect(options);
});

builder.Services.AddSingleton<ICartStore, RedisCartStore>();
builder.Services.AddScoped<CartManager>();

var productBaseUrl =
    builder.Configuration["Services:ProductBaseUrl"] ?? "http://product-service:8080";

builder.Services
    .AddHttpClient<IProductCatalogClient, ProductCatalogClient>(client =>
    {
        client.BaseAddress = new Uri($"{productBaseUrl.TrimEnd('/')}/");
        client.Timeout = TimeSpan.FromSeconds(
            builder.Configuration.GetValue("Services:ProductTimeoutSeconds", 5));
    })
    .AddTransientHttpErrorPolicy(policy => policy.WaitAndRetryAsync(
        3,
        attempt => TimeSpan.FromMilliseconds(200 * Math.Pow(2, attempt))))
    .AddTransientHttpErrorPolicy(policy =>
        policy.CircuitBreakerAsync(5, TimeSpan.FromSeconds(30)))
    .AddCorrelationIdPropagation();

builder.Services
    .AddHealthChecks()
    .AddEcommerceRedisHealthCheck();

builder.AddEcommerceMassTransit(bus =>
{
    bus.AddConsumer<CartClearedConsumer>();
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
