using SearchService.Api.Models;

namespace SearchService.Api.Contracts;

public sealed record SearchVariantResponse(
    Guid VariantId,
    string Sku,
    string? Size,
    string? Color,
    decimal Price,
    int Stock);

public sealed record SearchProductResponse(
    Guid ProductId,
    string Slug,
    string Name,
    string Description,
    Guid CategoryId,
    string CategorySlug,
    decimal Price,
    IReadOnlyList<string> Tags,
    IReadOnlyList<SearchVariantResponse> Variants,
    double? Score);

public sealed record SearchFacetValueResponse(string Value, long Count);

public sealed record SearchPriceRangeResponse(
    string Key,
    decimal? From,
    decimal? To,
    long Count);

public sealed record SearchFacetsResponse(
    IReadOnlyList<SearchFacetValueResponse> Categories,
    IReadOnlyList<SearchPriceRangeResponse> PriceRanges);

public sealed record SearchResponse(
    IReadOnlyList<SearchProductResponse> Results,
    long Total,
    int Page,
    int PerPage,
    SearchFacetsResponse Facets,
    IReadOnlyList<string> Suggestions);

public sealed record SuggestResponse(IReadOnlyList<string> Suggestions);

public sealed record ReindexResponse(string Index, long Documents, string Status);
