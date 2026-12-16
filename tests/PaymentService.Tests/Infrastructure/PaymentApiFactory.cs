using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PaymentService.Api.Data;
using PaymentService.Api.Services;

namespace PaymentService.Tests.Infrastructure;

public sealed class PaymentApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"payment-tests-{Guid.NewGuid():N}";

    public CapturingPublishEndpoint Publisher { get; } = new();

    public FakeStripeGateway Stripe { get; } = new();

    public FakeStripeWebhookVerifier Verifier { get; } = new();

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
                ["Stripe:SecretKey"] = "sk_test_integration",
                ["Stripe:WebhookSecret"] = "whsec_test_integration"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<PaymentDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<PaymentDbContext>>();
            services.RemoveAll<IDatabaseProvider>();

            services.AddDbContext<PaymentDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            services.RemoveAll<MassTransit.IPublishEndpoint>();
            services.AddSingleton<MassTransit.IPublishEndpoint>(Publisher);

            services.RemoveAll<IStripeGateway>();
            services.AddSingleton<IStripeGateway>(Stripe);

            services.RemoveAll<IStripeWebhookVerifier>();
            services.AddSingleton<IStripeWebhookVerifier>(Verifier);

            services.Configure<Ecommerce.ServiceDefaults.Options.InternalApiOptions>(
                options =>
                {
                    options.HeaderName = "X-Internal-Api-Key";
                    options.Key = PaymentTestClient.InternalApiKey;
                });

            services.PostConfigure<Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerOptions>(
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

public sealed class PaymentTestClient
{
    public const string InternalApiKey = "integration-test-internal-key";

    private readonly HttpClient _client;

    public PaymentTestClient(PaymentApiFactory factory)
    {
        _client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false
            });
    }

    public Task<HttpResponseMessage> InitiateAsync(
        object body,
        string? internalApiKey = InternalApiKey) =>
        SendAsync(HttpMethod.Post, "/api/payments/initiate", body, internalApiKey);

    public Task<HttpResponseMessage> RefundAsync(
        object body,
        string? internalApiKey = InternalApiKey) =>
        SendAsync(HttpMethod.Post, "/api/payments/refund", body, internalApiKey);

    public Task<HttpResponseMessage> PostWebhookAsync(
        object payload,
        string? signature) =>
        SendAsync(
            HttpMethod.Post,
            "/api/payments/webhook",
            payload,
            internalApiKey: null,
            signature: signature);

    public async Task<T?> ReadAsync<T>(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<T>(json, TestJson.Options);
    }

    private Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string url,
        object? body,
        string? internalApiKey,
        string? signature = null)
    {
        var request = new HttpRequestMessage(method, url);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: TestJson.Options);
        }

        if (internalApiKey is not null)
        {
            request.Headers.Add("X-Internal-Api-Key", internalApiKey);
        }

        if (signature is not null)
        {
            request.Headers.Add("Stripe-Signature", signature);
        }

        return _client.SendAsync(request);
    }
}
