using Ecommerce.ServiceDefaults.Extensions;
using Microsoft.EntityFrameworkCore;
using NotificationService.Api.Consumers;
using NotificationService.Api.Data;
using NotificationService.Api.Options;
using NotificationService.Api.Services;

var builder = WebApplication.CreateBuilder(args);

var isTesting = builder.Environment.IsEnvironment("Testing");

builder.AddEcommerceServiceDefaults("notification-service");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddEcommerceJwtAuthentication(builder.Configuration);

builder.Services.AddDbContext<NotificationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services
    .AddHealthChecks()
    .AddDbContextCheck<NotificationDbContext>("notification-db", tags: ["ready"]);

builder.Services.Configure<SmtpOptions>(
    builder.Configuration.GetSection(SmtpOptions.SectionName));

builder.Services.AddScoped<IEmailSender, MailKitEmailSender>();
builder.Services.AddScoped<NotificationPreferencesManager>();
builder.Services.AddScoped<NotificationManager>();

builder.AddEcommerceMassTransit(bus =>
{
    bus.AddConsumer<UserRegisteredConsumer>();
    bus.AddConsumer<OtpRequestedConsumer>();
    bus.AddConsumer<PasswordResetRequestedConsumer>();
    bus.AddConsumer<OrderPaidConsumer>();
    bus.AddConsumer<OrderShippedConsumer>();
    bus.AddConsumer<OrderCancelledConsumer>();
    bus.AddConsumer<PaymentFailedConsumer>();
    bus.AddConsumer<ProductOutOfStockConsumer>();

    if (!isTesting && builder.Configuration.GetValue("Messaging:UseOutbox", true))
    {
        bus.AddEcommerceEntityFrameworkOutbox<NotificationDbContext>();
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
