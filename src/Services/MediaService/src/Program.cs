using Ecommerce.ServiceDefaults.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.AddEcommerceServiceDefaults("media-service");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddEcommerceJwtAuthentication(builder.Configuration);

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
