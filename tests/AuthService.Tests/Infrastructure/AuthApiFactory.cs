using AuthService.Api.Data;
using Ecommerce.ServiceDefaults.Options;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AuthService.Tests.Infrastructure;

/// <summary>
/// Hosts the Auth API with an isolated in-memory database, an in-memory MassTransit
/// transport, and a capturing publisher so events can be asserted.
/// </summary>
public sealed class AuthApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"auth-tests-{Guid.NewGuid():N}";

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
                ["Jwt:AccessTokenExpiryMinutes"] = "15",
                ["Jwt:RefreshTokenExpiryDays"] = "7",
                ["InternalApi:HeaderName"] = "X-Internal-Api-Key",
                ["InternalApi:Key"] = "integration-test-internal-key",
                ["Messaging:Transport"] = "in-memory",
                ["Messaging:UseOutbox"] = "false",
                ["RateLimiting:AuthPermitLimit"] = "10000",
                ["Redis:Url"] = "localhost:6379"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AuthDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AuthDbContext>>();
            services.RemoveAll<IDatabaseProvider>();

            services.AddDbContext<AuthDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            services.Configure<InternalApiOptions>(options =>
            {
                options.HeaderName = "X-Internal-Api-Key";
                options.Key = "integration-test-internal-key";
            });

            services.RemoveAll<IPublishEndpoint>();
            services.AddSingleton<IPublishEndpoint>(Publisher);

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
}
