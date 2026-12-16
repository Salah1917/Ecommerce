using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace ProductService.Tests.Infrastructure;

public sealed class ProductTestClient
{
    public const string InternalApiKey = "integration-test-internal-key";

    private readonly HttpClient _client;

    public ProductTestClient(ProductApiFactory factory)
    {
        _client = factory.CreateClient(
            new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false
            });
    }

    public Task<HttpResponseMessage> GetAsync(
        string url,
        Guid? userId = null,
        string role = "customer",
        string? internalApiKey = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        AddHeaders(request, userId, role, internalApiKey);
        return _client.SendAsync(request);
    }

    public Task<HttpResponseMessage> PostAsync(
        string url,
        object? body,
        Guid? userId = null,
        string role = "customer",
        string? internalApiKey = null) =>
        SendAsync(HttpMethod.Post, url, body, userId, role, internalApiKey);

    public Task<HttpResponseMessage> PutAsync(
        string url,
        object body,
        Guid? userId = null,
        string role = "customer") =>
        SendAsync(HttpMethod.Put, url, body, userId, role);

    public Task<HttpResponseMessage> DeleteAsync(
        string url,
        Guid? userId = null,
        string role = "customer") =>
        SendAsync(HttpMethod.Delete, url, null, userId, role);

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
        string? internalApiKey = null)
    {
        var request = new HttpRequestMessage(method, url);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: TestJson.Options);
        }

        AddHeaders(request, userId, role, internalApiKey);
        return _client.SendAsync(request);
    }

    private static void AddHeaders(
        HttpRequestMessage request,
        Guid? userId,
        string role,
        string? internalApiKey)
    {
        if (userId is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer", TestTokens.Create(userId.Value, role));
        }

        if (internalApiKey is not null)
        {
            request.Headers.Add("X-Internal-Api-Key", internalApiKey);
        }
    }
}
