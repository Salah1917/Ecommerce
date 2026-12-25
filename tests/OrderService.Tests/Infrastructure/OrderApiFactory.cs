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
using OrderService.Api.Clients;
using OrderService.Api.Data;

namespace OrderService.Tests.Infrastructure;

public sealed class OrderApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"order-tests-{Guid.NewGuid():N}";

    public CapturingPublishEndpoint Publisher { get; } = new();

    public FakeCartClient Cart { get; } = new();

    public FakeAddressClient Addresses { get; } = new();

    public FakeProductClient Products { get; } = new();

    public FakePaymentClient Payments { get; } = new();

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
                ["Orders:PaymentTimeoutMinutes"] = "15",
                ["Orders:CancellationWindowDays"] = "30",
                ["Orders:SweepSeconds"] = "0",
                ["Coupons:SAVE10:Percent"] = "10",
                ["Coupons:WELCOME5:Percent"] = "5",
                ["Services:ProductBaseUrl"] = "http://product-service:8080",
                ["Services:CartBaseUrl"] = "http://cart-service:8080",
                ["Services:UserBaseUrl"] = "http://user-service:8080",
                ["Services:PaymentBaseUrl"] = "http://payment-service:8080"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<OrderDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<OrderDbContext>>();
            services.RemoveAll<IDatabaseProvider>();

            services.AddDbContext<OrderDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));

            services.RemoveAll<MassTransit.IPublishEndpoint>();
            services.AddSingleton<MassTransit.IPublishEndpoint>(Publisher);

            services.RemoveAll<ICartClient>();
            services.AddSingleton<ICartClient>(Cart);

            services.RemoveAll<IAddressClient>();
            services.AddSingleton<IAddressClient>(Addresses);

            services.RemoveAll<IProductClient>();
            services.AddSingleton<IProductClient>(Products);

            services.RemoveAll<IPaymentClient>();
            services.AddSingleton<IPaymentClient>(Payments);

            services.Configure<Ecommerce.ServiceDefaults.Options.InternalApiOptions>(
                options =>
                {
                    options.HeaderName = "X-Internal-Api-Key";
                    options.Key = OrderTestClient.InternalApiKey;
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

public sealed class OrderTestClient
{
    public const string InternalApiKey = "integration-test-internal-key";

    private readonly HttpClient _client;

    public OrderTestClient(OrderApiFactory factory)
    {
        _client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false
            });
    }

    public Task<HttpResponseMessage> GetAsync(
        string url,
        Guid? userId = null,
        string role = "customer") =>
        SendAsync(HttpMethod.Get, url, null, userId, role);

    public Task<HttpResponseMessage> PostAsync(
        string url,
        object? body,
        Guid? userId = null,
        string role = "customer",
        string? idempotencyKey = null) =>
        SendAsync(HttpMethod.Post, url, body, userId, role, idempotencyKey);

    public Task<HttpResponseMessage> PutAsync(
        string url,
        object body,
        Guid? userId = null,
        string role = "customer",
        string? idempotencyKey = null) =>
        SendAsync(HttpMethod.Put, url, body, userId, role, idempotencyKey);

    public async Task<T?> ReadAsync<T>(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<T>(json, TestJson.Options);
    }

    private Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string url,
        object? body,
        Guid? userId,
        string role,
        string? idempotencyKey = null)
    {
        var request = new HttpRequestMessage(method, url);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: TestJson.Options);
        }

        if (userId is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer", TestTokens.Create(userId.Value, role));
        }

        if (idempotencyKey is not null)
        {
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        return _client.SendAsync(request);
    }
}
