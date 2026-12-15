using Microsoft.AspNetCore.Mvc;
using ProductService.Api.Services;

namespace ProductService.Api.Controllers;

[ApiController]
[Route("api/products")]
public sealed class ProductsController : ControllerBase
{
    private static readonly HashSet<string> AllowedSorts =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "newest",
            "price_asc",
            "price_desc",
            "name_asc"
        };

    private readonly ProductManager _products;

    public ProductsController(ProductManager products)
    {
        _products = products;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? category,
        [FromQuery(Name = "min_price")] decimal? minPrice,
        [FromQuery(Name = "max_price")] decimal? maxPrice,
        [FromQuery] string? sort,
        [FromQuery] int page = 1,
        [FromQuery(Name = "per_page")] int perPage = 20,
        CancellationToken cancellationToken = default)
    {
        if (minPrice is < 0 || maxPrice is < 0)
        {
            return ValidationProblem("Prices must not be negative.");
        }

        if (minPrice is not null && maxPrice is not null && minPrice > maxPrice)
        {
            return ValidationProblem("min_price must be less than or equal to max_price.");
        }

        var normalizedSort = string.IsNullOrWhiteSpace(sort)
            ? "newest"
            : sort.Trim().ToLowerInvariant();

        if (!AllowedSorts.Contains(normalizedSort))
        {
            return ValidationProblem(
                "sort must be one of newest, price_asc, price_desc, name_asc.");
        }

        var response = await _products.GetProductsAsync(
            new ProductQuery(
                category,
                minPrice,
                maxPrice,
                normalizedSort,
                page,
                perPage),
            cancellationToken);

        return Ok(response);
    }

    [HttpGet("{slug}")]
    public async Task<IActionResult> GetBySlug(
        string slug,
        CancellationToken cancellationToken)
    {
        var product = await _products.GetProductAsync(slug, cancellationToken);

        return product is null ? NotFound() : Ok(product);
    }

    private ObjectResult ValidationProblem(string detail) =>
        Problem(statusCode: StatusCodes.Status422UnprocessableEntity, detail: detail);
}
