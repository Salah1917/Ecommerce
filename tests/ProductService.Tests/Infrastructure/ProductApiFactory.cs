using Ecommerce.ServiceDefaults.Options;
using MassTransit;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using ProductService.Api.Data;
using System.Text;

namespace ProductService.Tests.Infrastructure;

/// <summary>
/// Hosts the Product API with an in-memory database, in-memory cache, and a
/// capturing publisher so catalog events can be asserted.
/// </summary>
public sealed class ProductApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"product-tests-{Guid.NewGuid():N}";

    public CapturingPublishEndpoint Publisher { get; } = new();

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
                ["Stock:SweepSeconds"] = "0",
                ["Redis:Url"] = "localhost:6379"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<ProductDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ProductDbContext>>();
            services.RemoveAll<IDatabaseProvider>();

            services.AddDbContext<ProductDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            services.RemoveAll<IDistributedCache>();
            services.AddDistributedMemoryCache();

            services.RemoveAll<IPublishEndpoint>();
            services.AddSingleton<IPublishEndpoint>(Publisher);

            services.Configure<InternalApiOptions>(options =>
            {
                options.HeaderName = "X-Internal-Api-Key";
                options.Key = ProductTestClient.InternalApiKey;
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
}
