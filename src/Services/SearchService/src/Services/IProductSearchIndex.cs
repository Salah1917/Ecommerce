using SearchService.Api.Models;

namespace SearchService.Api.Services;

/// <summary>
/// Search storage boundary. The Elasticsearch adapter owns aliases and mappings;
/// tests use an in-memory implementation with the same version semantics.
/// </summary>
public interface IProductSearchIndex
{
    Task EnsureIndexAsync(CancellationToken cancellationToken);

    /// <summary>Returns false when the document is older than the stored version.</summary>
    Task<bool> IndexAsync(
        ProductSearchDocument document,
        CancellationToken cancellationToken);

    Task<bool> DeleteAsync(
        Guid productId,
        DateTimeOffset deletedAt,
        CancellationToken cancellationToken);

    Task<SearchResult> SearchAsync(
        SearchQuery query,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SearchSuggestion>> SuggestAsync(
        string prefix,
        int limit,
        CancellationToken cancellationToken);

    /// <summary>Copies the live alias into a fresh index and swaps the alias.</summary>
    Task<long> ReindexAsync(CancellationToken cancellationToken);
}
