using System.Net;
using System.Net.Http.Json;
using Ecommerce.ServiceDefaults.Options;
using Microsoft.Extensions.Options;

namespace OrderService.Api.Clients;

public sealed record VariantSnapshot(
    Guid VariantId,
    Guid ProductId,
    string ProductName,
    string ProductSlug,
    string Sku,
    string? Size,
    string? Color,
    decimal Price,
    int Stock,
    string ProductStatus,
    string? ThumbnailUrl);

public sealed record UnavailableItemSnapshot(
    Guid VariantId,
    int RequestedQuantity,
    int AvailableQuantity);

public sealed record StockReservationOutcome(
    bool Succeeded,
    Guid? ReservationId,
    IReadOnlyList<UnavailableItemSnapshot> UnavailableItems);

public interface IProductClient
{
    Task<IReadOnlyDictionary<Guid, VariantSnapshot>> GetVariantsAsync(
        IReadOnlyCollection<Guid> variantIds,
        CancellationToken cancellationToken);

    Task<StockReservationOutcome> ReserveAsync(
        Guid orderId,
        IReadOnlyList<(Guid VariantId, int Quantity)> items,
        CancellationToken cancellationToken);

    Task<bool> ReleaseAsync(
        Guid orderId,
        Guid reservationId,
        string reason,
        CancellationToken cancellationToken);

    Task<bool> CommitAsync(
        Guid orderId,
        Guid reservationId,
        CancellationToken cancellationToken);

    Task<bool> RestockAsync(
        Guid orderId,
        Guid reservationId,
        CancellationToken cancellationToken);
}

public sealed class ProductClient : IProductClient
{
    private readonly HttpClient _http;

    public ProductClient(HttpClient http, IOptions<InternalApiOptions> options)
    {
        _http = http;
        InternalApiClient.ApplyApiKeyHeader(_http, options.Value);
    }

    public async Task<IReadOnlyDictionary<Guid, VariantSnapshot>> GetVariantsAsync(
        IReadOnlyCollection<Guid> variantIds,
        CancellationToken cancellationToken)
    {
        if (variantIds.Count == 0)
        {
            return new Dictionary<Guid, VariantSnapshot>();
        }

        var ids = string.Join(',', variantIds.Distinct().Take(100));

        var response = await SendAsync(
            () => _http.GetAsync(
                $"api/internal/products/variants?ids={Uri.EscapeDataString(ids)}",
                cancellationToken),
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new ServiceUnavailableException(
                $"Product Service returned {(int)response.StatusCode}.");
        }

        var variants = await response.Content.ReadFromJsonAsync<List<VariantSnapshot>>(
            InternalApiClient.Json, cancellationToken);

        return (variants ?? [])
            .GroupBy(variant => variant.VariantId)
            .ToDictionary(group => group.Key, group => group.First());
    }

    public async Task<StockReservationOutcome> ReserveAsync(
        Guid orderId,
        IReadOnlyList<(Guid VariantId, int Quantity)> items,
        CancellationToken cancellationToken)
    {
        var payload = new
        {
            order_id = orderId,
            items = items
                .Select(item => new
                {
                    variant_id = item.VariantId,
                    quantity = item.Quantity
                })
                .ToList()
        };

        var response = await SendAsync(
            () => _http.PostAsJsonAsync(
                "api/internal/products/stock/reserve",
                payload,
                InternalApiClient.Json,
                cancellationToken),
            cancellationToken);

        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            var conflict = await response.Content
                .ReadFromJsonAsync<StockConflictPayload>(
                    InternalApiClient.Json, cancellationToken);

            return new StockReservationOutcome(
                false,
                null,
                conflict?.UnavailableItems
                    .Select(item => new UnavailableItemSnapshot(
                        item.VariantId,
                        item.RequestedQuantity,
                        item.AvailableQuantity))
                    .ToList() ?? []);
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new ServiceUnavailableException(
                $"Product Service returned {(int)response.StatusCode}.");
        }

        var reservation = await response.Content
            .ReadFromJsonAsync<StockReservationPayload>(
                InternalApiClient.Json, cancellationToken);

        if (reservation is null)
        {
            throw new ServiceUnavailableException(
                "Product Service returned an empty reservation.");
        }

        return new StockReservationOutcome(
            true, reservation.ReservationId, []);
    }

    public Task<bool> ReleaseAsync(
        Guid orderId,
        Guid reservationId,
        string reason,
        CancellationToken cancellationToken) =>
        PostStockAsync(
            "release",
            new { order_id = orderId, reservation_id = reservationId, reason },
            cancellationToken);

    public Task<bool> CommitAsync(
        Guid orderId,
        Guid reservationId,
        CancellationToken cancellationToken) =>
        PostStockAsync(
            "commit",
            new { order_id = orderId, reservation_id = reservationId },
            cancellationToken);

    public Task<bool> RestockAsync(
        Guid orderId,
        Guid reservationId,
        CancellationToken cancellationToken) =>
        PostStockAsync(
            "restock",
            new { order_id = orderId, reservation_id = reservationId },
            cancellationToken);

    private async Task<bool> PostStockAsync(
        string action,
        object payload,
        CancellationToken cancellationToken)
    {
        var response = await SendAsync(
            () => _http.PostAsJsonAsync(
                $"api/internal/products/stock/{action}",
                payload,
                InternalApiClient.Json,
                cancellationToken),
            cancellationToken);

        return response.IsSuccessStatusCode;
    }

    private async Task<HttpResponseMessage> SendAsync(
        Func<Task<HttpResponseMessage>> send,
        CancellationToken cancellationToken)
    {
        try
        {
            return await send();
        }
        catch (Exception exception)
            when (exception is HttpRequestException or TaskCanceledException
                && !cancellationToken.IsCancellationRequested)
        {
            throw new ServiceUnavailableException(
                "Product Service is unreachable.", exception);
        }
    }

    private sealed record StockReservationPayload(
        Guid ReservationId,
        Guid OrderId,
        string Status,
        DateTimeOffset ExpiresAt);

    private sealed record StockConflictPayload(
        List<UnavailableItemPayload> UnavailableItems);

    private sealed record UnavailableItemPayload(
        Guid VariantId,
        int RequestedQuantity,
        int AvailableQuantity);
}
