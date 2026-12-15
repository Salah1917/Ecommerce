using Ecommerce.ServiceDefaults.Extensions;
using Elastic.Clients.Elasticsearch;
using Microsoft.Extensions.Options;
using SearchService.Api.Consumers;
using SearchService.Api.HostedServices;
using SearchService.Api.Options;
using SearchService.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.AddEcommerceServiceDefaults("search-service");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddEcommerceJwtAuthentication(builder.Configuration);

builder.Services.Configure<ElasticsearchOptions>(
    builder.Configuration.GetSection(ElasticsearchOptions.SectionName));

builder.Services.AddSingleton(provider =>
{
    var options = provider
        .GetRequiredService<IOptions<ElasticsearchOptions>>().Value;

    var settings = new ElasticsearchClientSettings(new Uri(options.Url));

    return new ElasticsearchClient(settings);
});

builder.Services.AddSingleton<IProductSearchIndex, ElasticProductSearchIndex>();
builder.Services.AddSingleton<SearchManager>();
builder.Services.AddHostedService<SearchIndexInitializer>();

builder.AddEcommerceMassTransit(bus =>
{
    bus.AddConsumer<ProductCreatedConsumer>();
    bus.AddConsumer<ProductUpdatedConsumer>();
    bus.AddConsumer<ProductDeletedConsumer>();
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
