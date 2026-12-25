using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProductService.Api.Contracts;
using ProductService.Api.Services;

namespace ProductService.Api.Controllers;

[ApiController]
[Route("api/admin/products")]
[Authorize(Roles = "admin")]
public sealed class AdminProductsController : ControllerBase
{
    private readonly ProductManager _products;

    public AdminProductsController(ProductManager products)
    {
        _products = products;
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] ProductWriteRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _products.CreateAsync(request, cancellationToken);

        return result.Succeeded
            ? StatusCode(result.StatusCode, result.Value)
            : ProblemFor(result);
    }

    [HttpPut("{productId:guid}")]
    public async Task<IActionResult> Update(
        Guid productId,
        [FromBody] ProductWriteRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _products.UpdateAsync(productId, request, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ProblemFor(result);
    }

    [HttpPost("{productId:guid}/publish")]
    public async Task<IActionResult> Publish(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var result = await _products.PublishAsync(productId, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ProblemFor(result);
    }

    [HttpDelete("{productId:guid}")]
    public async Task<IActionResult> Delete(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var result = await _products.DeleteAsync(productId, cancellationToken);

        return result.Succeeded ? Ok(result.Value) : ProblemFor(result);
    }

    private ObjectResult ProblemFor<T>(ServiceResult<T> result) =>
        Problem(statusCode: result.StatusCode, detail: result.Error);
}
