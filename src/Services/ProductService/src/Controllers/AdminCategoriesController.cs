using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductService.Api.Contracts;
using ProductService.Api.Services;

namespace ProductService.Api.Controllers;

[ApiController]
[Route("api/admin/categories")]
[Authorize(Roles = "admin")]
public sealed class AdminCategoriesController : ControllerBase
{
    private readonly CategoryManager _categories;

    public AdminCategoriesController(CategoryManager categories)
    {
        _categories = categories;
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CategoryWriteRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _categories.CreateAsync(request, cancellationToken);

        return result.Succeeded
            ? StatusCode(result.StatusCode, result.Value)
            : ProblemFor(result);
    }

    [HttpPut("{categoryId:guid}")]
    public async Task<IActionResult> Update(
        Guid categoryId,
        [FromBody] CategoryWriteRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _categories.UpdateAsync(
            categoryId, request, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ProblemFor(result);
    }

    [HttpDelete("{categoryId:guid}")]
    public async Task<IActionResult> Delete(
        Guid categoryId,
        CancellationToken cancellationToken)
    {
        var result = await _categories.DeleteAsync(categoryId, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ProblemFor(result);
    }

    private ObjectResult ProblemFor<T>(ServiceResult<T> result) =>
        Problem(statusCode: result.StatusCode, detail: result.Error);
}
