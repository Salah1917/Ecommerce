using System.Net;
using SearchService.Api.Models;
using SearchService.Tests.Infrastructure;
using Xunit;

namespace SearchService.Tests;

public sealed class SearchEndpointTests
{
    [Fact]
    public async Task Search_matches_text_and_reports_category_facets()
    {
        using var factory = new SearchApiFactory();
        var client = new SearchTestClient(factory);

        await factory.Index.IndexAsync(
            SearchSampleData.Document(
                "Trail Runner", "trail-runner", "shoes", 120m, "running"),
            CancellationToken.None);
        await factory.Index.IndexAsync(
            SearchSampleData.Document(
                "Trail Socks", "trail-socks", "accessories", 15m, "running"),
            CancellationToken.None);
        await factory.Index.IndexAsync(
            SearchSampleData.Document(
                "City Sneaker", "city-sneaker", "shoes", 80m, "casual"),
            CancellationToken.None);

        var response = await client.SearchAsync("q=trail");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = (await client.ReadAsync<SearchResponseBody>(response))!;

        Assert.Equal(2, body.Total);
        Assert.Equal(2, body.Results.Count);
        Assert.All(body.Results, result =>
            Assert.Contains("trail", result.Name, StringComparison.OrdinalIgnoreCase));

        Assert.Contains(
            body.Facets.Categories,
            facet => facet.Value == "shoes" && facet.Count == 1);
        Assert.Contains(
            body.Facets.Categories,
            facet => facet.Value == "accessories" && facet.Count == 1);
    }

    [Fact]
    public async Task Search_filters_by_category_and_price_range()
    {
        using var factory = new SearchApiFactory();
        var client = new SearchTestClient(factory);

        await SeedThreeProductsAsync(factory);

        var response = await client.SearchAsync(
            "category=shoes&min_price=50&max_price=100");

        var body = (await client.ReadAsync<SearchResponseBody>(response))!;

        var result = Assert.Single(body.Results);

        Assert.Equal("City Sneaker", result.Name);
        Assert.Equal(80m, result.Price);
    }

    [Fact]
    public async Task Search_sorts_by_price_both_directions()
    {
        using var factory = new SearchApiFactory();
        var client = new SearchTestClient(factory);

        await SeedThreeProductsAsync(factory);

        var ascending = await client.SearchAsync("sort=price_asc");
        var ascendingBody =
            (await client.ReadAsync<SearchResponseBody>(ascending))!;

        Assert.Equal(
            new[] { "Budget Cap", "City Sneaker", "Trail Runner" },
            ascendingBody.Results.Select(result => result.Name));

        var descending = await client.SearchAsync("sort=price_desc");
        var descendingBody =
            (await client.ReadAsync<SearchResponseBody>(descending))!;

        Assert.Equal(
            new[] { "Trail Runner", "City Sneaker", "Budget Cap" },
            descendingBody.Results.Select(result => result.Name));
    }

    [Fact]
    public async Task Search_paginates_results()
    {
        using var factory = new SearchApiFactory();
        var client = new SearchTestClient(factory);

        await SeedThreeProductsAsync(factory);

        var response = await client.SearchAsync("sort=price_asc&page=2&per_page=2");
        var body = (await client.ReadAsync<SearchResponseBody>(response))!;

        Assert.Equal(3, body.Total);
        Assert.Equal(2, body.Page);
        Assert.Equal(2, body.PerPage);
        Assert.Single(body.Results);
        Assert.Equal("Trail Runner", body.Results[0].Name);
    }

    [Theory]
    [InlineData("sort=cheapest")]
    [InlineData("page=0")]
    [InlineData("per_page=101")]
    [InlineData("min_price=-1")]
    [InlineData("min_price=100&max_price=10")]
    public async Task Invalid_search_parameters_return_422(string query)
    {
        using var factory = new SearchApiFactory();
        var client = new SearchTestClient(factory);

        var response = await client.SearchAsync(query);

        Assert.Equal(
            HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Suggest_returns_at_most_five_prefix_matches()
    {
        using var factory = new SearchApiFactory();
        var client = new SearchTestClient(factory);

        for (var index = 1; index <= 7; index++)
        {
            await factory.Index.IndexAsync(
                SearchSampleData.Document(
                    $"Runner {index}",
                    $"runner-{index}",
                    "shoes",
                    100m + index),
                CancellationToken.None);
        }

        var response = await client.SuggestAsync("q=Runner&limit=10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = (await client.ReadAsync<SuggestResponseBody>(response))!;

        Assert.Equal(5, body.Suggestions.Count);
        Assert.All(body.Suggestions, suggestion =>
            Assert.StartsWith("Runner", suggestion));
    }

    [Fact]
    public async Task Empty_suggest_query_returns_no_suggestions()
    {
        using var factory = new SearchApiFactory();
        var client = new SearchTestClient(factory);

        var response = await client.SuggestAsync("q=");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = (await client.ReadAsync<SuggestResponseBody>(response))!;

        Assert.Empty(body.Suggestions);
    }

    [Fact]
    public async Task Reindex_requires_admin_role()
    {
        using var factory = new SearchApiFactory();
        var client = new SearchTestClient(factory);

        await SeedThreeProductsAsync(factory);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.ReindexAsync(role: null)).StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.ReindexAsync(role: "customer")).StatusCode);

        var response = await client.ReindexAsync(role: "admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = (await client.ReadAsync<ReindexResponseBody>(response))!;

        Assert.Equal("products", body.Index);
        Assert.Equal(3, body.Documents);
        Assert.Equal("completed", body.Status);
    }

    [Fact]
    public async Task Search_returns_documents_through_the_index_adapter()
    {
        using var factory = new SearchApiFactory();
        var client = new SearchTestClient(factory);

        await factory.Index.IndexAsync(
            SearchSampleData.Document(
                "Alpine Pack", "alpine-pack", "bags", 95m, "hiking"),
            CancellationToken.None);

        var response = await client.SearchAsync("q=alpine");
        var body = (await client.ReadAsync<SearchResponseBody>(response))!;

        var product = Assert.Single(body.Results);

        Assert.Equal("alpine-pack", product.Slug);
        Assert.Single(product.Variants);
    }

    private static async Task SeedThreeProductsAsync(SearchApiFactory factory)
    {
        await factory.Index.IndexAsync(
            SearchSampleData.Document(
                "Trail Runner", "trail-runner", "shoes", 120m, "running"),
            CancellationToken.None);
        await factory.Index.IndexAsync(
            SearchSampleData.Document(
                "City Sneaker", "city-sneaker", "shoes", 80m, "casual"),
            CancellationToken.None);
        await factory.Index.IndexAsync(
            SearchSampleData.Document(
                "Budget Cap", "budget-cap", "accessories", 10m, "casual"),
            CancellationToken.None);
    }
}
