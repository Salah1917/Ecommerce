using Ecommerce.ServiceDefaults.Extensions;
using Microsoft.EntityFrameworkCore;
using ProductService.Api.Data;
using ProductService.Api.HostedServices;
using ProductService.Api.Services;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

var isTesting = builder.Environment.IsEnvironment("Testing");

builder.AddEcommerceServiceDefaults("product-service");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddEcommerceJwtAuthentication(builder.Configuration);
builder.Services.AddEcommerceInternalApiKey(builder.Configuration);

builder.Services.AddDbContext<ProductDbContext>(options =>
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
    .AddDbContextCheck<ProductDbContext>("product-db", tags: ["ready"])
    .AddEcommerceRedisHealthCheck();

builder.Services.AddSingleton<ICatalogCache, DistributedCatalogCache>();
builder.Services.AddScoped<ProductManager>();
builder.Services.AddScoped<CategoryManager>();
builder.Services.AddScoped<StockManager>();
builder.Services.AddHostedService<StockReservationSweeper>();

builder.AddEcommerceMassTransit(bus =>
{
    if (!isTesting && builder.Configuration.GetValue("Messaging:UseOutbox", true))
    {
        bus.AddEcommerceEntityFrameworkOutbox<ProductDbContext>();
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
