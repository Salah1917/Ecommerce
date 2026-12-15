using Microsoft.AspNetCore.Mvc;
using ProductService.Api.Services;

namespace ProductService.Api.Controllers;

[ApiController]
[Route("api/categories")]
public sealed class CategoriesController : ControllerBase
{
    private readonly CategoryManager _categories;

    public CategoriesController(CategoryManager categories)
    {
        _categories = categories;
    }

    [HttpGet]
    public async Task<IActionResult> GetTree(CancellationToken cancellationToken) =>
        Ok(await _categories.GetTreeAsync(cancellationToken));
}
