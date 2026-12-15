using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SearchService.Api.Services;

namespace SearchService.Api.Controllers;

[ApiController]
[Route("api/admin/search")]
[Authorize(Roles = "admin")]
public sealed class AdminSearchController : ControllerBase
{
    private readonly SearchManager _search;

    public AdminSearchController(SearchManager search)
    {
        _search = search;
    }

    /// <summary>
    /// Rebuilds the search index from the live alias and atomically swaps traffic to
    /// the new concrete index. Returns the number of copied documents.
    /// </summary>
    [HttpPost("reindex")]
    public async Task<IActionResult> Reindex(CancellationToken cancellationToken) =>
        Ok(await _search.ReindexAsync(cancellationToken));
}
