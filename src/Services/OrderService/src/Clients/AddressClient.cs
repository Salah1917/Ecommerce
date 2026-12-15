using System.Net;
using System.Net.Http.Json;
using Ecommerce.ServiceDefaults.Options;
using Microsoft.Extensions.Options;

namespace OrderService.Api.Clients;

public sealed record AddressSnapshot(
    Guid Id,
    string Label,
    string Street,
    string City,
    string State,
    string Zip,
    string Country);

public interface IAddressClient
{
    /// <summary>Returns null when the address does not exist for this user.</summary>
    Task<AddressSnapshot?> GetAsync(
        Guid userId,
        Guid addressId,
        CancellationToken cancellationToken);
}

public sealed class AddressClient : IAddressClient
{
    private readonly HttpClient _http;

    public AddressClient(HttpClient http, IOptions<InternalApiOptions> options)
    {
        _http = http;
        InternalApiClient.ApplyApiKeyHeader(_http, options.Value);
    }

    public async Task<AddressSnapshot?> GetAsync(
        Guid userId,
        Guid addressId,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await _http.GetAsync(
                $"api/internal/users/{userId}/addresses/{addressId}",
                cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new ServiceUnavailableException(
                    $"User Service returned {(int)response.StatusCode}.");
            }

            return await response.Content.ReadFromJsonAsync<AddressSnapshot>(
                InternalApiClient.Json, cancellationToken);
        }
        catch (Exception exception)
            when (exception is HttpRequestException or TaskCanceledException
                && !cancellationToken.IsCancellationRequested)
        {
            throw new ServiceUnavailableException(
                "User Service is unreachable.", exception);
        }
    }
}
