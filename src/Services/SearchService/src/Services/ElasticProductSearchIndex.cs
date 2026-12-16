using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.Aggregations;
using Elastic.Clients.Elasticsearch.Mapping;
using Elastic.Clients.Elasticsearch.QueryDsl;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SearchService.Api.Models;
using SearchService.Api.Options;

namespace SearchService.Api.Services;

/// <summary>
/// Elasticsearch adapter. Writers and readers use the <c>products</c> alias; the
/// physical index is versioned so a reindex can build a new index and swap traffic
/// atomically without downtime.
/// </summary>
public sealed class ElasticProductSearchIndex : IProductSearchIndex
{
    private readonly ElasticsearchClient _client;
    private readonly ElasticsearchOptions _options;
    private readonly ILogger<ElasticProductSearchIndex> _logger;

    public ElasticProductSearchIndex(
        ElasticsearchClient client,
        IOptions<ElasticsearchOptions> options,
        ILogger<ElasticProductSearchIndex> logger)
    {
        _client = client;
        _options = options.Value;
        _logger = logger;
    }

    private string Alias => _options.ProductsIndex;

    public async Task EnsureIndexAsync(CancellationToken cancellationToken)
    {
        var aliasExists = await _client.Indices.ExistsAliasAsync(
            Alias, cancellationToken);

        if (aliasExists.Exists)
        {
            return;
        }

        var concrete = $"{Alias}_v1";
        var indexExists = await _client.Indices.ExistsAsync(
            concrete, cancellationToken);

        if (!indexExists.Exists)
        {
            await CreateIndexAsync(concrete, cancellationToken);
        }

        await _client.Indices.PutAliasAsync(concrete, Alias, cancellationToken);

        _logger.LogInformation(
            "Created search index {Index} and alias {Alias}", concrete, Alias);
    }

    public async Task<bool> IndexAsync(
        ProductSearchDocument document,
        CancellationToken cancellationToken)
    {
        var id = document.ProductId.ToString();

        var existing = await _client.GetAsync<ProductSearchDocument>(
            Alias, id, cancellationToken);

        if (existing.Found &&
            existing.Source is { } current &&
            current.Version > document.Version)
        {
            _logger.LogInformation(
                "Ignored stale product {ProductId} v{Version} (stored v{Stored})",
                document.ProductId,
                document.Version,
                current.Version);

            return false;
        }

        var response = await _client.IndexAsync(
            document,
            index => index.Index(Alias).Id(id),
            cancellationToken);

        EnsureSuccess(response.IsValidResponse, response.DebugInformation);

        return true;
    }

    public async Task<bool> DeleteAsync(
        Guid productId,
        DateTimeOffset deletedAt,
        CancellationToken cancellationToken)
    {
        var id = productId.ToString();

        var existing = await _client.GetAsync<ProductSearchDocument>(
            Alias, id, cancellationToken);

        if (existing.Found &&
            existing.Source is { } current &&
            current.UpdatedAt > deletedAt)
        {
            _logger.LogInformation(
                "Ignored stale delete for product {ProductId} updated at {UpdatedAt}",
                productId,
                current.UpdatedAt);

            return false;
        }

        var response = await _client.DeleteAsync(
            Alias, id, cancellationToken);

        if (!response.IsValidResponse &&
            response.Result != Result.NotFound)
        {
            throw new InvalidOperationException(
                $"Elasticsearch delete failed: {response.DebugInformation}");
        }

        return true;
    }

    public async Task<SearchResult> SearchAsync(
        SearchQuery query,
        CancellationToken cancellationToken)
    {
        var from = (query.Page - 1) * query.PerPage;

        var response = await _client.SearchAsync<ProductSearchDocument>(
            search =>
            {
                search
                    .Indices(Alias)
                    .From(from)
                    .Size(query.PerPage)
                    .Query(q => BuildQuery(q, query))
                    .Aggregations(aggregations => aggregations
                        .Add("categories", new TermsAggregation
                        {
                            Field = "category_slug",
                            Size = 50
                        })
                        .Add("price_ranges", BuildPriceRanges()))
                    .Sort(BuildSort(query));
            },
            cancellationToken);

        EnsureSuccess(response.IsValidResponse, response.DebugInformation);

        var hits = response.Hits
            .Select(hit => new SearchHit(hit.Source!, hit.Score))
            .ToList();

        var total = response.Total;

        return new SearchResult(
            hits,
            total,
            BuildFacets(response.Aggregations));
    }

    public async Task<IReadOnlyList<SearchSuggestion>> SuggestAsync(
        string prefix,
        int limit,
        CancellationToken cancellationToken)
    {
        var response = await _client.SearchAsync<ProductSearchDocument>(
            search => search
                .Indices(Alias)
                .Size(limit)
                .Query(query => query.MatchPhrasePrefix(match => match
                    .Field("name")
                    .Query(prefix))),
            cancellationToken);

        EnsureSuccess(response.IsValidResponse, response.DebugInformation);

        return response.HitsMetadata?.Hits?
            .Select(hit => new SearchSuggestion(
                hit.Source!.ProductId,
                hit.Source.Name,
                hit.Source.Slug))
            .ToList() ?? [];
    }

    public async Task<long> ReindexAsync(CancellationToken cancellationToken)
    {
        var aliases = await _client.Indices.GetAliasAsync(
            (Indices)Alias, cancellationToken);

        var previous = aliases.Aliases?.Keys.ToList() ?? [];

        if (previous.Count == 0)
        {
            await EnsureIndexAsync(cancellationToken);
            return 0;
        }

        var replacement = $"{Alias}_reindex_{Guid.NewGuid():N}";
        await CreateIndexAsync(replacement, cancellationToken);

        var reindex = await _client.ReindexAsync(
            request => request
                .Source(source => source.Indices(Alias))
                .Dest(destination => destination.Index(replacement)),
            cancellationToken);

        EnsureSuccess(reindex.IsValidResponse, reindex.DebugInformation);

        await _client.Indices.UpdateAliasesAsync(
            request => request.Actions(actions =>
            {
                foreach (var index in previous)
                {
                    actions.Remove(action => action.Index(index).Alias(Alias));
                }

                actions.Add(action => action.Index(replacement).Alias(Alias));
            }),
            cancellationToken);

        foreach (var index in previous)
        {
            await _client.Indices.DeleteAsync(index, cancellationToken);
        }

        _logger.LogInformation(
            "Reindexed {Documents} products into {Index}", reindex.Total ?? 0, replacement);

        return reindex.Total ?? 0;
    }

    private Task CreateIndexAsync(string index, CancellationToken cancellationToken) =>
        _client.Indices.CreateAsync(
            index,
            create => create.Mappings(mappings =>
                mappings.Properties(BuildProperties())),
            cancellationToken);

    private static Properties BuildProperties()
    {
        var variants = new Properties
        {
            ["variant_id"] = new KeywordProperty(),
            ["sku"] = new KeywordProperty(),
            ["size"] = new KeywordProperty(),
            ["color"] = new KeywordProperty(),
            ["price"] = new DoubleNumberProperty(),
            ["stock"] = new IntegerNumberProperty()
        };

        return new Properties
        {
            ["product_id"] = new KeywordProperty(),
            ["slug"] = new KeywordProperty(),
            ["name"] = new TextProperty
            {
                Fields = new Properties
                {
                    ["keyword"] = new KeywordProperty()
                }
            },
            ["description"] = new TextProperty(),
            ["category_id"] = new KeywordProperty(),
            ["category_slug"] = new KeywordProperty(),
            ["price"] = new DoubleNumberProperty(),
            ["tags"] = new KeywordProperty(),
            ["variants"] = new ObjectProperty { Properties = variants },
            ["version"] = new IntegerNumberProperty(),
            ["created_at"] = new DateProperty(),
            ["updated_at"] = new DateProperty()
        };
    }

    private static Query BuildQuery(
        QueryDescriptor<ProductSearchDocument> descriptor,
        SearchQuery query)
    {
        var must = new List<Query>();
        var filters = new List<Query>();

        if (!string.IsNullOrWhiteSpace(query.Text))
        {
            must.Add(new MultiMatchQuery
            {
                Query = query.Text,
                Fields = Fields.FromStrings(["name^3", "description", "tags"]),
                Fuzziness = "AUTO"
            });
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            filters.Add(new TermQuery
            {
                Field = "category_slug",
                Value = query.Category
            });
        }

        if (query.MinPrice is not null || query.MaxPrice is not null)
        {
            filters.Add(new NumberRangeQuery
            {
                Field = "price",
                Gte = query.MinPrice is { } min ? (double)min : null,
                Lte = query.MaxPrice is { } max ? (double)max : null
            });
        }

        if (must.Count == 0 && filters.Count == 0)
        {
            return new MatchAllQuery();
        }

        return new BoolQuery
        {
            Must = must,
            Filter = filters
        };
    }

    private static SortOptions[] BuildSort(SearchQuery query) =>
        query.Sort switch
        {
            "price_asc" =>
            [
                new SortOptions
                {
                    Field = new FieldSort
                    {
                        Field = "price",
                        Order = SortOrder.Asc
                    }
                }
            ],
            "price_desc" =>
            [
                new SortOptions
                {
                    Field = new FieldSort
                    {
                        Field = "price",
                        Order = SortOrder.Desc
                    }
                }
            ],
            "newest" =>
            [
                new SortOptions
                {
                    Field = new FieldSort
                    {
                        Field = "created_at",
                        Order = SortOrder.Desc
                    }
                }
            ],
            _ =>
            [
                new SortOptions
                {
                    Score = new ScoreSort { Order = SortOrder.Desc }
                }
            ]
        };

    private static RangeAggregation BuildPriceRanges() =>
        new()
        {
            Field = "price",
            Ranges =
            [
                new AggregationRange { Key = "under_25", To = 25 },
                new AggregationRange { Key = "25_50", From = 25, To = 50 },
                new AggregationRange { Key = "50_100", From = 50, To = 100 },
                new AggregationRange { Key = "100_200", From = 100, To = 200 },
                new AggregationRange { Key = "over_200", From = 200 }
            ]
        };

    private static SearchFacets BuildFacets(AggregateDictionary? aggregations)
    {
        var categories = aggregations?
            .GetStringTerms("categories")?
            .Buckets?
            .Select(bucket => new SearchFacetValue(
                bucket.Key.ToString() ?? string.Empty,
                bucket.DocCount))
            .ToList() ?? [];

        var ranges = aggregations?
            .GetRange("price_ranges")?
            .Buckets?
            .Select(bucket => new SearchPriceRange(
                bucket.Key ?? string.Empty,
                bucket.From is { } from ? (decimal)from : null,
                bucket.To is { } to ? (decimal)to : null,
                bucket.DocCount))
            .ToList() ?? [];

        return new SearchFacets(categories, ranges);
    }

    private static void EnsureSuccess(bool valid, string? debugInformation)
    {
        if (!valid)
        {
            throw new InvalidOperationException(
                $"Elasticsearch request failed: {debugInformation}");
        }
    }
}
