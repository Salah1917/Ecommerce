using CartService.Api.Services;
using Ecommerce.ServiceDefaults.Options;
using MassTransit;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using System.Text;

namespace CartService.Tests.Infrastructure;

/// <summary>
/// Hosts the Cart API with an in-memory cart store and a fake Product Service client.
/// </summary>
public sealed class CartApiFactory : WebApplicationFactory<Program>
{
    public FakeProductCatalogClient Catalog { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = "integration-test-secret-that-is-at-least-32-characters",
                ["Jwt:Issuer"] = "ecommerce-auth",
                ["Jwt:Audience"] = "ecommerce-api",
                ["InternalApi:HeaderName"] = "X-Internal-Api-Key",
                ["InternalApi:Key"] = "integration-test-internal-key",
                ["Messaging:Transport"] = "in-memory",
                ["Messaging:UseOutbox"] = "false",
                ["Services:ProductBaseUrl"] = "http://product-service:8080",
                ["Redis:Url"] = "localhost:6379"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<ICartStore>();
            services.AddSingleton<ICartStore, InMemoryCartStore>();

            services.RemoveAll<IProductCatalogClient>();
            services.AddSingleton<IProductCatalogClient>(Catalog);

            services.Configure<InternalApiOptions>(options =>
            {
                options.HeaderName = "X-Internal-Api-Key";
                options.Key = CartTestClient.InternalApiKey;
            });

            // Pin validation to the same secret the test tokens are signed with.
            services.PostConfigure<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme,
                options =>
                {
                    options.TokenValidationParameters.IssuerSigningKey =
                        new SymmetricSecurityKey(
                            Encoding.UTF8.GetBytes(TestTokens.Secret));
                    options.TokenValidationParameters.ValidIssuer = "ecommerce-auth";
                    options.TokenValidationParameters.ValidAudience = "ecommerce-api";
                });

            // No Redis container is available in unit tests; keep the named check so
            // /ready output still matches production while reporting healthy.
            services.Configure<HealthCheckServiceOptions>(options =>
            {
                foreach (var registration in options.Registrations
                             .Where(item => item.Name == "redis")
                             .ToList())
                {
                    options.Registrations.Remove(registration);
                }
            });

            services.AddHealthChecks()
                .AddCheck("redis", () => HealthCheckResult.Healthy(), tags: ["ready"]);
        });
    }

    public Task PublishAsync<T>(T message)
        where T : class =>
        Services.GetRequiredService<IPublishEndpoint>()
            .Publish(message, CancellationToken.None);
}
