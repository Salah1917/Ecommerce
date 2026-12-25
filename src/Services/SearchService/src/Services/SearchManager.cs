using Microsoft.Extensions.Options;
using SearchService.Api.Contracts;
using SearchService.Api.Models;
using SearchService.Api.Options;

namespace SearchService.Api.Services;

/// <summary>
/// Read-side orchestration: runs the index query and adds fallback suggestions when
/// a search returns nothing.
/// </summary>
public sealed class SearchManager
{
    private readonly IProductSearchIndex _index;
    private readonly ElasticsearchOptions _options;
    private readonly ILogger<SearchManager> _logger;

    public SearchManager(
        IProductSearchIndex index,
        IOptions<ElasticsearchOptions> options,
        ILogger<SearchManager> logger)
    {
        _index = index;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<SearchResponse> SearchAsync(
        SearchQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _index.SearchAsync(query, cancellationToken);

        var suggestions = new List<string>();

        if (result.Total == 0 && !string.IsNullOrWhiteSpace(query.Text))
        {
            var fallback = await _index.SuggestAsync(
                query.Text, 5, cancellationToken);

            suggestions.AddRange(fallback.Select(item => item.Name));

            // The raw query text is user input and is not logged.
            _logger.LogInformation(
                "Search returned no hits; loaded {SuggestionCount} fallback suggestion(s)",
                suggestions.Count);
        }

        return new SearchResponse(
            result.Hits.Select(hit => new SearchProductResponse(
                hit.Document.ProductId,
                hit.Document.Slug,
                hit.Document.Name,
                hit.Document.Description,
                hit.Document.CategoryId,
                hit.Document.CategorySlug,
                hit.Document.Price,
                hit.Document.Tags,
                hit.Document.Variants.Select(variant => new SearchVariantResponse(
                    variant.VariantId,
                    variant.Sku,
                    variant.Size,
                    variant.Color,
                    variant.Price,
                    variant.Stock)).ToList(),
                hit.Score)).ToList(),
            result.Total,
            query.Page,
            query.PerPage,
            new SearchFacetsResponse(
                result.Facets.Categories.Select(facet =>
                    new SearchFacetValueResponse(facet.Value, facet.Count)).ToList(),
                result.Facets.PriceRanges.Select(range =>
                    new SearchPriceRangeResponse(
                        range.Key, range.From, range.To, range.Count)).ToList()),
            suggestions);
    }

    public async Task<SuggestResponse> SuggestAsync(
        string prefix,
        int limit,
        CancellationToken cancellationToken)
    {
        var suggestions = await _index.SuggestAsync(
            prefix, Math.Clamp(limit, 1, 5), cancellationToken);

        return new SuggestResponse(suggestions.Select(item => item.Name).ToList());
    }

    public async Task<ReindexResponse> ReindexAsync(
        CancellationToken cancellationToken)
    {
        var documents = await _index.ReindexAsync(cancellationToken);

        return new ReindexResponse(
            _options.ProductsIndex, documents, "completed");
    }
}
