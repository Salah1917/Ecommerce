using SearchService.Api.Models;
using SearchService.Api.Services;

namespace SearchService.Tests.Infrastructure;

/// <summary>
/// Deterministic in-memory stand-in for Elasticsearch. It mirrors the adapter's
/// version-aware writes and supports the same filters, sorting, facets, and
/// suggestions the API exposes.
/// </summary>
public sealed class InMemoryProductSearchIndex : IProductSearchIndex
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, ProductSearchDocument> _documents = new();

    public bool Initialized { get; private set; }

    public int ReindexCalls { get; private set; }

    public IReadOnlyCollection<ProductSearchDocument> Documents
    {
        get
        {
            lock (_gate)
            {
                return _documents.Values.ToList();
            }
        }
    }

    public Task EnsureIndexAsync(CancellationToken cancellationToken)
    {
        Initialized = true;
        return Task.CompletedTask;
    }

    public Task<bool> IndexAsync(
        ProductSearchDocument document,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_documents.TryGetValue(document.ProductId, out var existing) &&
                existing.Version > document.Version)
            {
                return Task.FromResult(false);
            }

            _documents[document.ProductId] = document;

            return Task.FromResult(true);
        }
    }

    public Task<bool> DeleteAsync(
        Guid productId,
        DateTimeOffset deletedAt,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (!_documents.TryGetValue(productId, out var existing))
            {
                return Task.FromResult(false);
            }

            if (existing.UpdatedAt > deletedAt)
            {
                return Task.FromResult(false);
            }

            _documents.Remove(productId);

            return Task.FromResult(true);
        }
    }

    public Task<SearchResult> SearchAsync(
        SearchQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var matches = _documents.Values
                .Select(document => new Scored(document, Score(document, query.Text)))
                .Where(item =>
                    string.IsNullOrWhiteSpace(query.Text) || item.Score > 0)
                .Where(item => MatchesCategory(item.Document, query.Category))
                .Where(item => MatchesPrice(item.Document, query.MinPrice, query.MaxPrice))
                .ToList();

            var facets = BuildFacets(matches.Select(item => item.Document));

            var ordered = query.Sort switch
            {
                "price_asc" => matches
                    .OrderBy(item => item.Document.Price)
                    .ThenBy(item => item.Document.Name, StringComparer.Ordinal),
                "price_desc" => matches
                    .OrderByDescending(item => item.Document.Price)
                    .ThenBy(item => item.Document.Name, StringComparer.Ordinal),
                "newest" => matches
                    .OrderByDescending(item => item.Document.CreatedAt)
                    .ThenBy(item => item.Document.Name, StringComparer.Ordinal),
                _ => matches
                    .OrderByDescending(item => item.Score)
                    .ThenBy(item => item.Document.Name, StringComparer.Ordinal)
            };

            var hits = ordered
                .Skip((query.Page - 1) * query.PerPage)
                .Take(query.PerPage)
                .Select(item => new SearchHit(
                    item.Document,
                    item.Score <= 0 ? null : item.Score))
                .ToList();

            return Task.FromResult(new SearchResult(hits, matches.Count, facets));
        }
    }

    public Task<IReadOnlyList<SearchSuggestion>> SuggestAsync(
        string prefix,
        int limit,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var suggestions = _documents.Values
                .Where(document => document.Name.Contains(
                    prefix, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(document => document.Name.StartsWith(
                    prefix, StringComparison.OrdinalIgnoreCase))
                .ThenBy(document => document.Name, StringComparer.Ordinal)
                .Take(limit)
                .Select(document => new SearchSuggestion(
                    document.ProductId, document.Name, document.Slug))
                .ToList();

            return Task.FromResult<IReadOnlyList<SearchSuggestion>>(suggestions);
        }
    }

    public Task<long> ReindexAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            ReindexCalls++;

            return Task.FromResult((long)_documents.Count);
        }
    }

    private static double Score(ProductSearchDocument document, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        var terms = text.Split(
            ' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        double score = 0;

        foreach (var term in terms)
        {
            if (document.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
            {
                score += 3;
            }
            else if (document.Tags.Any(tag => tag.Contains(
                         term, StringComparison.OrdinalIgnoreCase)))
            {
                score += 1.5;
            }
            else if (document.Description.Contains(
                         term, StringComparison.OrdinalIgnoreCase))
            {
                score += 1;
            }
        }

        return score;
    }

    private static bool MatchesCategory(
        ProductSearchDocument document,
        string? category) =>
        string.IsNullOrWhiteSpace(category) ||
        string.Equals(
            document.CategorySlug, category, StringComparison.Ordinal);

    private static bool MatchesPrice(
        ProductSearchDocument document,
        decimal? minPrice,
        decimal? maxPrice) =>
        (minPrice is null || document.Price >= minPrice) &&
        (maxPrice is null || document.Price <= maxPrice);

    private static SearchFacets BuildFacets(
        IEnumerable<ProductSearchDocument> documents)
    {
        var materialized = documents.ToList();

        var categories = materialized
            .GroupBy(document => document.CategorySlug)
            .Select(group => new SearchFacetValue(group.Key, group.LongCount()))
            .OrderByDescending(facet => facet.Count)
            .ThenBy(facet => facet.Value, StringComparer.Ordinal)
            .ToList();

        var ranges = PriceRanges()
            .Select(range => new SearchPriceRange(
                range.Key,
                range.From,
                range.To,
                materialized.LongCount(document =>
                    (range.From is null || document.Price >= range.From) &&
                    (range.To is null || document.Price < range.To))))
            .ToList();

        return new SearchFacets(categories, ranges);
    }

    private static IEnumerable<(string Key, decimal? From, decimal? To)> PriceRanges() =>
    [
        ("under_25", null, 25m),
        ("25_50", 25m, 50m),
        ("50_100", 50m, 100m),
        ("100_200", 100m, 200m),
        ("over_200", 200m, null)
    ];

    private sealed record Scored(ProductSearchDocument Document, double Score);
}
