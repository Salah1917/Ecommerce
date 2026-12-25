namespace SearchService.Api.Models;

/// <summary>
/// Denormalized product projection stored in Elasticsearch. Search never queries
/// SQL; everything needed by the storefront is in this document.
/// </summary>
public sealed class ProductSearchDocument
{
    public Guid ProductId { get; set; }

    public string Slug { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public Guid CategoryId { get; set; }

    public string CategorySlug { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public List<string> Tags { get; set; } = [];

    public List<SearchVariant> Variants { get; set; } = [];

    public int Version { get; set; } = 1;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class SearchVariant
{
    public Guid VariantId { get; set; }

    public string Sku { get; set; } = string.Empty;

    public string? Size { get; set; }

    public string? Color { get; set; }

    public decimal Price { get; set; }

    public int Stock { get; set; }
}

public sealed record SearchQuery(
    string? Text,
    string? Category,
    decimal? MinPrice,
    decimal? MaxPrice,
    string Sort,
    int Page,
    int PerPage);

public sealed record SearchHit(ProductSearchDocument Document, double? Score);

public sealed record SearchFacetValue(string Value, long Count);

public sealed record SearchPriceRange(
    string Key,
    decimal? From,
    decimal? To,
    long Count);

public sealed record SearchFacets(
    IReadOnlyList<SearchFacetValue> Categories,
    IReadOnlyList<SearchPriceRange> PriceRanges);

public sealed record SearchResult(
    IReadOnlyList<SearchHit> Hits,
    long Total,
    SearchFacets Facets);

public sealed record SearchSuggestion(Guid ProductId, string Name, string Slug);
