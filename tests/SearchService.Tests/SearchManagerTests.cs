using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SearchService.Api.Models;
using SearchService.Api.Options;
using SearchService.Api.Services;
using Xunit;

namespace SearchService.Tests;

public sealed class SearchManagerTests
{
    [Fact]
    public async Task Empty_search_result_returns_suggestions()
    {
        var manager = new SearchManager(
            new SuggestingIndex(),
            Options.Create(new ElasticsearchOptions()),
            NullLogger<SearchManager>.Instance);

        var response = await manager.SearchAsync(
            new SearchQuery(
                "zzz", null, null, null, "relevance", 1, 20),
            CancellationToken.None);

        Assert.Empty(response.Results);
        Assert.Equal(0, response.Total);
        Assert.Equal("Zzz Trainer", Assert.Single(response.Suggestions));
    }

    private sealed class SuggestingIndex : IProductSearchIndex
    {
        public Task EnsureIndexAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<bool> IndexAsync(
            ProductSearchDocument document,
            CancellationToken cancellationToken) =>
            Task.FromResult(true);

        public Task<bool> DeleteAsync(
            Guid productId,
            DateTimeOffset deletedAt,
            CancellationToken cancellationToken) =>
            Task.FromResult(true);

        public Task<SearchResult> SearchAsync(
            SearchQuery query,
            CancellationToken cancellationToken) =>
            Task.FromResult(new SearchResult(
                [],
                0,
                new SearchFacets([], [])));

        public Task<IReadOnlyList<SearchSuggestion>> SuggestAsync(
            string prefix,
            int limit,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SearchSuggestion>>(
            [
                new SearchSuggestion(
                    Guid.NewGuid(), "Zzz Trainer", "zzz-trainer")
            ]);

        public Task<long> ReindexAsync(CancellationToken cancellationToken) =>
            Task.FromResult(0L);
    }
}
