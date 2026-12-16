using Ecommerce.ServiceDefaults.Extensions;
using Microsoft.EntityFrameworkCore;
using OrderService.Api.Clients;
using OrderService.Api.Consumers;
using OrderService.Api.Data;
using OrderService.Api.HostedServices;
using OrderService.Api.Services;

var builder = WebApplication.CreateBuilder(args);

var isTesting = builder.Environment.IsEnvironment("Testing");

builder.AddEcommerceServiceDefaults("order-service");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddEcommerceJwtAuthentication(builder.Configuration);
builder.Services.AddEcommerceInternalApiKey(builder.Configuration);

builder.Services.AddDbContext<OrderDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<OrderManager>();
builder.Services.AddSingleton<CouponCatalog>();
builder.Services.AddHostedService<CheckoutTimeoutSweeper>();

builder.Services
    .AddHealthChecks()
    .AddDbContextCheck<OrderDbContext>("order-db", tags: ["ready"]);

builder.Services
    .AddHttpClient<ICartClient, CartClient>(client =>
    {
        client.BaseAddress = new Uri(
            $"{builder.Configuration["Services:CartBaseUrl"] ?? "http://cart-service:8080"}/");
        client.Timeout = TimeSpan.FromSeconds(
            builder.Configuration.GetValue("Services:CartTimeoutSeconds", 5));
    })
    .AddCorrelationIdPropagation();

builder.Services
    .AddHttpClient<IAddressClient, AddressClient>(client =>
    {
        client.BaseAddress = new Uri(
            $"{builder.Configuration["Services:UserBaseUrl"] ?? "http://user-service:8080"}/");
        client.Timeout = TimeSpan.FromSeconds(
            builder.Configuration.GetValue("Services:UserTimeoutSeconds", 5));
    })
    .AddCorrelationIdPropagation();

builder.Services
    .AddHttpClient<IProductClient, ProductClient>(client =>
    {
        client.BaseAddress = new Uri(
            $"{builder.Configuration["Services:ProductBaseUrl"] ?? "http://product-service:8080"}/");
        client.Timeout = TimeSpan.FromSeconds(
            builder.Configuration.GetValue("Services:ProductTimeoutSeconds", 5));
    })
    .AddCorrelationIdPropagation();

builder.Services
    .AddHttpClient<IPaymentClient, PaymentClient>(client =>
    {
        client.BaseAddress = new Uri(
            $"{builder.Configuration["Services:PaymentBaseUrl"] ?? "http://payment-service:8080"}/");
        client.Timeout = TimeSpan.FromSeconds(
            builder.Configuration.GetValue("Services:PaymentTimeoutSeconds", 10));
    })
    .AddCorrelationIdPropagation();

builder.AddEcommerceMassTransit(bus =>
{
    bus.AddConsumer<PaymentSucceededConsumer>();
    bus.AddConsumer<PaymentFailedConsumer>();

    if (!isTesting && builder.Configuration.GetValue("Messaging:UseOutbox", true))
    {
        bus.AddEcommerceEntityFrameworkOutbox<OrderDbContext>();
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
