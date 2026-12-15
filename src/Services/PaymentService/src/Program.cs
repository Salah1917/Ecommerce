using Ecommerce.ServiceDefaults.Extensions;
using Microsoft.EntityFrameworkCore;
using PaymentService.Api.Data;
using PaymentService.Api.Services;

var builder = WebApplication.CreateBuilder(args);

var isTesting = builder.Environment.IsEnvironment("Testing");

builder.AddEcommerceServiceDefaults("payment-service");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddEcommerceJwtAuthentication(builder.Configuration);
builder.Services.AddEcommerceInternalApiKey(builder.Configuration);

builder.Services.AddDbContext<PaymentDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.Configure<StripeOptions>(
    builder.Configuration.GetSection(StripeOptions.SectionName));

builder.Services.AddScoped<IStripeGateway, StripeGateway>();
builder.Services.AddScoped<IStripeWebhookVerifier, StripeWebhookVerifier>();
builder.Services.AddScoped<PaymentManager>();

builder.Services
    .AddHealthChecks()
    .AddDbContextCheck<PaymentDbContext>("payment-db", tags: ["ready"]);

builder.AddEcommerceMassTransit(bus =>
{
    if (!isTesting && builder.Configuration.GetValue("Messaging:UseOutbox", true))
    {
        bus.AddEcommerceEntityFrameworkOutbox<PaymentDbContext>();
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
