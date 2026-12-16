using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using SearchService.Api.Services;

namespace SearchService.Tests.Infrastructure;

public sealed class SearchApiFactory : WebApplicationFactory<Program>
{
    public InMemoryProductSearchIndex Index { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureLogging(logging => logging.ClearProviders());

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] =
                    "integration-test-secret-that-is-at-least-32-characters",
                ["Jwt:Issuer"] = "ecommerce-auth",
                ["Jwt:Audience"] = "ecommerce-api",
                ["Messaging:Transport"] = "in-memory",
                ["Messaging:UseOutbox"] = "false",
                ["Elasticsearch:Url"] = "http://localhost:9200",
                ["Elasticsearch:ProductsIndex"] = "products"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IProductSearchIndex>();
            services.AddSingleton<IProductSearchIndex>(Index);

            services.PostConfigure<
                Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerOptions>(
                Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults
                    .AuthenticationScheme,
                options =>
                {
                    options.TokenValidationParameters.IssuerSigningKey =
                        new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
                            System.Text.Encoding.UTF8.GetBytes(TestTokens.Secret));
                    options.TokenValidationParameters.ValidIssuer = "ecommerce-auth";
                    options.TokenValidationParameters.ValidAudience = "ecommerce-api";
                });
        });
    }
}

public sealed class SearchTestClient
{
    private readonly HttpClient _client;

    public SearchTestClient(SearchApiFactory factory)
    {
        _client = factory.CreateClient(
            new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    public Task<HttpResponseMessage> SearchAsync(string query) =>
        _client.GetAsync($"/api/search?{query}");

    public Task<HttpResponseMessage> SuggestAsync(string query) =>
        _client.GetAsync($"/api/search/suggest?{query}");

    public async Task<HttpResponseMessage> ReindexAsync(string? role)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Post, "/api/admin/search/reindex");

        if (role is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer", TestTokens.Create(Guid.NewGuid(), role));
        }

        return await _client.SendAsync(request);
    }

    public async Task<T?> ReadAsync<T>(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();

        return JsonSerializer.Deserialize<T>(json, TestJson.Options);
    }

    public Task<HttpResponseMessage> GetRawAsync(string url) => _client.GetAsync(url);
}
