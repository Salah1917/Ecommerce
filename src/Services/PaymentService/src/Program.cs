using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using Stripe;
using Prometheus;
using PaymentService.Api;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddSingleton<IConnectionFactory>(
    new ConnectionFactory { Uri = new Uri(builder.Configuration["RabbitMQ:Url"]!) });

StripeConfiguration.ApiKey = builder.Configuration["Stripe:SecretKey"];

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.UseHttpMetrics();
app.MapMetrics();

app.Run();
