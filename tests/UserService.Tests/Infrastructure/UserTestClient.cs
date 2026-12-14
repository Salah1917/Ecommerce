using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using UserService.Tests.Infrastructure;

namespace UserService.Tests.Infrastructure;

public sealed class UserTestClient
{
    public const string InternalApiKey = "local-development-internal-key-change-me";

    private readonly HttpClient _client;

    public UserTestClient(UserApiFactory factory)
    {
        _client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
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

        if (userId is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer", TestTokens.Create(userId.Value, role));
        }

        if (internalApiKey is not null)
        {
            request.Headers.Add("X-Internal-Api-Key", internalApiKey);
        }

        return _client.SendAsync(request);
    }

    public Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string url,
        object? body,
        Guid? userId = null,
        string role = "customer",
        string? internalApiKey = null)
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

        if (internalApiKey is not null)
        {
            request.Headers.Add("X-Internal-Api-Key", internalApiKey);
        }

        return _client.SendAsync(request);
    }

    public Task<HttpResponseMessage> PutAsync(
        string url,
        object body,
        Guid? userId = null,
        string role = "customer") =>
        SendAsync(HttpMethod.Put, url, body, userId, role);

    public Task<HttpResponseMessage> PostAsync(
        string url,
        object body,
        Guid? userId = null,
        string role = "customer") =>
        SendAsync(HttpMethod.Post, url, body, userId, role);

    public Task<HttpResponseMessage> DeleteAsync(
        string url,
        Guid? userId = null,
        string role = "customer") =>
        SendAsync(HttpMethod.Delete, url, null, userId, role);
}

public static class HttpResponseExtensions
{
    public static async Task<T?> ReadAsync<T>(this HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<T>(json, TestJson.Options);
    }
}
