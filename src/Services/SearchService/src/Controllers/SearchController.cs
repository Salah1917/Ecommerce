using Microsoft.AspNetCore.Mvc;
using SearchService.Api.Models;
using SearchService.Api.Services;

namespace SearchService.Api.Controllers;

/// <summary>Public storefront search.</summary>
[ApiController]
[Route("api/search")]
public sealed class SearchController : ControllerBase
{
    private static readonly HashSet<string> AllowedSorts = new(
        StringComparer.OrdinalIgnoreCase)
    {
        "relevance",
        "price_asc",
        "price_desc",
        "newest"
    };

    private readonly SearchManager _search;

    public SearchController(SearchManager search)
    {
        _search = search;
    }

    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery(Name = "q")] string? q,
        [FromQuery(Name = "category")] string? category,
        [FromQuery(Name = "min_price")] decimal? minPrice,
        [FromQuery(Name = "max_price")] decimal? maxPrice,
        [FromQuery(Name = "sort")] string? sort,
        [FromQuery(Name = "page")] int page = 1,
        [FromQuery(Name = "per_page")] int perPage = 20,
        CancellationToken cancellationToken = default)
    {
        var normalizedSort = string.IsNullOrWhiteSpace(sort)
            ? "relevance"
            : sort.Trim().ToLowerInvariant();

        if (!AllowedSorts.Contains(normalizedSort))
        {
            return Problem(
                statusCode: StatusCodes.Status422UnprocessableEntity,
                detail: "sort must be one of: relevance, price_asc, price_desc, newest.");
        }

        if (page < 1)
        {
            return Problem(
                statusCode: StatusCodes.Status422UnprocessableEntity,
                detail: "page must be at least 1.");
        }

        if (perPage is < 1 or > 100)
        {
            return Problem(
                statusCode: StatusCodes.Status422UnprocessableEntity,
                detail: "per_page must be between 1 and 100.");
        }

        if (minPrice is < 0 || maxPrice is < 0)
        {
            return Problem(
                statusCode: StatusCodes.Status422UnprocessableEntity,
                detail: "Price filters cannot be negative.");
        }

        if (minPrice is not null && maxPrice is not null && minPrice > maxPrice)
        {
            return Problem(
                statusCode: StatusCodes.Status422UnprocessableEntity,
                detail: "min_price cannot be greater than max_price.");
        }

        var query = new SearchQuery(
            string.IsNullOrWhiteSpace(q) ? null : q.Trim(),
            string.IsNullOrWhiteSpace(category) ? null : category.Trim(),
            minPrice,
            maxPrice,
            normalizedSort,
            page,
            perPage);

        return Ok(await _search.SearchAsync(query, cancellationToken));
    }

    [HttpGet("suggest")]
    public async Task<IActionResult> Suggest(
        [FromQuery(Name = "q")] string? q,
        [FromQuery(Name = "limit")] int limit = 5,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return Ok(new Contracts.SuggestResponse([]));
        }

        return Ok(await _search.SuggestAsync(
            q.Trim(), Math.Clamp(limit, 1, 5), cancellationToken));
    }
}
