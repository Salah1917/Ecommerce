using System.Net.Http.Json;
using System.Net.Http.Json;
using Ecommerce.ServiceDefaults.Options;
using Microsoft.Extensions.Options;

namespace OrderService.Api.Clients;

public sealed record CartLineSnapshot(
    Guid VariantId,
    Guid ProductId,
    int Quantity,
    decimal UnitPrice,
    DateTimeOffset AddedAt);

public sealed record CartSnapshot(
    IReadOnlyList<CartLineSnapshot> Items,
    decimal Total,
    int ItemCount);

public interface ICartClient
{
    Task<CartSnapshot> GetAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed class CartClient : ICartClient
{
    private readonly HttpClient _http;

    public CartClient(HttpClient http, IOptions<InternalApiOptions> options)
    {
        _http = http;
        InternalApiClient.ApplyApiKeyHeader(_http, options.Value);
    }

    public async Task<CartSnapshot> GetAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await _http.GetAsync(
                $"api/internal/carts/{userId}", cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new ServiceUnavailableException(
                    $"Cart Service returned {(int)response.StatusCode}.");
            }

            var cart = await response.Content.ReadFromJsonAsync<CartSnapshot>(
                InternalApiClient.Json, cancellationToken);

            return cart ?? throw new ServiceUnavailableException(
                "Cart Service returned an empty body.");
        }
        catch (Exception exception)
            when (exception is HttpRequestException or TaskCanceledException
                && !cancellationToken.IsCancellationRequested)
        {
            throw new ServiceUnavailableException(
                "Cart Service is unreachable.", exception);
        }
    }
}
