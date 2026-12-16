using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ecommerce.ServiceDefaults.Options;
using Microsoft.Extensions.Options;

namespace CartService.Api.Services;

public sealed record VariantInfo(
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
    string? ThumbnailUrl)
{
    public bool IsActive =>
        string.Equals(ProductStatus, "active", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Product Service access used to revalidate price and stock on every cart mutation
/// and view. Failures surface as <see cref="ProductCatalogUnavailableException"/> so
/// callers can answer 503 instead of trusting stale data.
/// </summary>
public interface IProductCatalogClient
{
    Task<IReadOnlyDictionary<Guid, VariantInfo>> GetVariantsAsync(
        IReadOnlyCollection<Guid> variantIds,
        CancellationToken cancellationToken);
}

public sealed class ProductCatalogUnavailableException : Exception
{
    public ProductCatalogUnavailableException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}

public sealed class ProductCatalogClient : IProductCatalogClient
{
    public const string HttpClientName = "product-service";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
    };

    private readonly HttpClient _http;

    public ProductCatalogClient(
        HttpClient http,
        IOptions<InternalApiOptions> internalApiOptions)
    {
        _http = http;
        var options = internalApiOptions.Value;

        _http.DefaultRequestHeaders.Remove(options.HeaderName);
        _http.DefaultRequestHeaders.Add(options.HeaderName, options.Key);
    }

    public async Task<IReadOnlyDictionary<Guid, VariantInfo>> GetVariantsAsync(
        IReadOnlyCollection<Guid> variantIds,
        CancellationToken cancellationToken)
    {
        if (variantIds.Count == 0)
        {
            return new Dictionary<Guid, VariantInfo>();
        }

        var ids = string.Join(',', variantIds.Distinct().Take(100));
        var requestUri = $"api/internal/products/variants?ids={Uri.EscapeDataString(ids)}";

        List<VariantInfo>? variants;

        try
        {
            var response = await _http.GetAsync(requestUri, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new ProductCatalogUnavailableException(
                    $"Product Service returned {(int)response.StatusCode}.");
            }

            variants = await response.Content.ReadFromJsonAsync<List<VariantInfo>>(
                Json,
                cancellationToken);
        }
        catch (Exception exception)
            when (exception is HttpRequestException or TaskCanceledException
                && !cancellationToken.IsCancellationRequested)
        {
            throw new ProductCatalogUnavailableException(
                "Product Service is unreachable.", exception);
        }

        return (variants ?? [])
            .GroupBy(variant => variant.VariantId)
            .ToDictionary(group => group.Key, group => group.First());
    }
}
