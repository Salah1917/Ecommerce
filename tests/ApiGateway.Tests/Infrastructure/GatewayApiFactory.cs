using System.Net.Http.Headers;
using System.Text.Json;
using ApiGateway.Health;
using ApiGateway.RateLimiting;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Yarp.ReverseProxy.Forwarder;

namespace ApiGateway.Tests.Infrastructure;

public sealed class GatewayApiFactory : WebApplicationFactory<Program>
{
    public ForwarderRecorder Forwarder { get; } = new();

    public FakeHealthProbe Health { get; } = new();

    public InMemoryRateLimitStore RateLimitStore { get; } = new();

    public int AuthPerMinute { get; set; } = 30;

    public int UserPerMinute { get; set; } = 100;

    public int AdminPerMinute { get; set; } = 500;

    public int PublicPerMinute { get; set; } = 100;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureLogging(logging => logging.ClearProviders());

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = TestTokens.Secret,
                ["Jwt:Issuer"] = "ecommerce-auth",
                ["Jwt:Audience"] = "ecommerce-api",
                ["Services:Auth"] = "http://auth-service:8080",
                ["Services:User"] = "http://user-service:8080",
                ["Services:Product"] = "http://product-service:8080",
                ["Services:Cart"] = "http://cart-service:8080",
                ["Services:Order"] = "http://order-service:8080",
                ["Services:Payment"] = "http://payment-service:8080",
                ["Services:Notification"] = "http://notification-service:8080",
                ["Services:Search"] = "http://search-service:8080",
                ["Services:Media"] = "http://media-service:8080",
                ["RateLimiting:Store"] = "memory",
                ["RateLimiting:AuthPerMinute"] = AuthPerMinute.ToString(),
                ["RateLimiting:UserPerMinute"] = UserPerMinute.ToString(),
                ["RateLimiting:AdminPerMinute"] = AdminPerMinute.ToString(),
                ["RateLimiting:PublicPerMinute"] = PublicPerMinute.ToString(),
                ["RateLimiting:WindowSeconds"] = "60",
                ["Cors:AllowedOrigins:0"] = "http://frontend.test"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IForwarderHttpClientFactory>();
            services.AddSingleton<IForwarderHttpClientFactory>(
                new FakeForwarderHttpClientFactory(Forwarder));

            services.RemoveAll<IGatewayHealthProbe>();
            services.AddSingleton<IGatewayHealthProbe>(Health);

            services.RemoveAll<IRateLimitStore>();
            services.AddSingleton<IRateLimitStore>(RateLimitStore);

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

public sealed class GatewayTestClient
{
    private readonly HttpClient _client;

    public GatewayTestClient(GatewayApiFactory factory)
    {
        _client = factory.CreateClient(
            new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    public Task<HttpResponseMessage> GetAsync(
        string url,
        string? token = null,
        Action<HttpRequestMessage>? configure = null) =>
        SendAsync(HttpMethod.Get, url, token, content: null, configure);

    public Task<HttpResponseMessage> PostAsync(
        string url,
        string? token = null,
        HttpContent? content = null) =>
        SendAsync(HttpMethod.Post, url, token, content, configure: null);

    public Task<HttpResponseMessage> OptionsAsync(
        string url,
        string origin,
        string requestedMethod = "GET") =>
        SendAsync(
            HttpMethod.Options,
            url,
            token: null,
            content: null,
            request =>
            {
                request.Headers.TryAddWithoutValidation("Origin", origin);
                request.Headers.TryAddWithoutValidation(
                    "Access-Control-Request-Method", requestedMethod);
            });

    public async Task<T?> ReadAsync<T>(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();

        return JsonSerializer.Deserialize<T>(json, TestJson.Options);
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string url,
        string? token,
        HttpContent? content,
        Action<HttpRequestMessage>? configure)
    {
        var request = new HttpRequestMessage(method, url) { Content = content };

        if (token is not null)
        {
            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", token);
        }

        configure?.Invoke(request);

        return await _client.SendAsync(request);
    }
}
