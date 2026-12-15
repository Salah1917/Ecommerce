using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace CartService.Tests.Infrastructure;

public sealed class CartTestClient
{
    public const string InternalApiKey = "integration-test-internal-key";

    private readonly HttpClient _client;

    public CartTestClient(CartApiFactory factory)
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
        string? internalApiKey = null) =>
        SendAsync(HttpMethod.Get, url, null, userId, internalApiKey);

    public Task<HttpResponseMessage> PostAsync(
        string url,
        object? body,
        Guid? userId = null) =>
        SendAsync(HttpMethod.Post, url, body, userId, null);

    public Task<HttpResponseMessage> PutAsync(
        string url,
        object body,
        Guid? userId = null) =>
        SendAsync(HttpMethod.Put, url, body, userId, null);

    public Task<HttpResponseMessage> DeleteAsync(
        string url,
        Guid? userId = null) =>
        SendAsync(HttpMethod.Delete, url, null, userId, null);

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
        string? internalApiKey)
    {
        var request = new HttpRequestMessage(method, url);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: TestJson.Options);
        }

        if (userId is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer", TestTokens.Create(userId.Value));
        }

        if (internalApiKey is not null)
        {
            request.Headers.Add("X-Internal-Api-Key", internalApiKey);
        }

        return _client.SendAsync(request);
    }
}
