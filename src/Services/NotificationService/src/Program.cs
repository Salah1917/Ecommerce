using Ecommerce.ServiceDefaults.Extensions;
using Microsoft.EntityFrameworkCore;
using NotificationService.Api;

var builder = WebApplication.CreateBuilder(args);

builder.AddEcommerceServiceDefaults("notification-service");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddEcommerceJwtAuthentication(builder.Configuration);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.AddEcommerceMassTransit();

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
