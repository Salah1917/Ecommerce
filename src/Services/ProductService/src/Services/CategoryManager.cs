using Microsoft.EntityFrameworkCore;
using ProductService.Api.Contracts;
using ProductService.Api.Data;
using ProductService.Api.Entities;

namespace ProductService.Api.Services;

/// <summary>
/// Category tree management. The full tree is cached for 10 minutes and
/// invalidated by bumping the shared catalog version.
/// </summary>
public sealed class CategoryManager
{
    private readonly ProductDbContext _db;
    private readonly ICatalogCache _cache;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CategoryManager> _logger;

    public CategoryManager(
        ProductDbContext db,
        ICatalogCache cache,
        IConfiguration configuration,
        ILogger<CategoryManager> logger)
    {
        _db = db;
        _cache = cache;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<IReadOnlyList<CategoryTreeNodeResponse>> GetTreeAsync(
        CancellationToken cancellationToken)
    {
        var version = await _cache.GetVersionAsync(cancellationToken);
        var key = $"catalog:categories:{version}";
        var lifetime = TimeSpan.FromSeconds(
            _configuration.GetValue("Cache:CategoryTreeSeconds", 600));

        var cached = await _cache.GetAsync<List<CategoryTreeNodeResponse>>(
            key, cancellationToken);

        if (cached is not null)
        {
            return cached;
        }

        var categories = await _db.Categories
            .AsNoTracking()
            .OrderBy(category => category.SortOrder)
            .ThenBy(category => category.Name)
            .ToListAsync(cancellationToken);

        var byParent = categories
            .Where(category => category.ParentId is not null)
            .GroupBy(category => category.ParentId!.Value)
            .ToDictionary(group => group.Key, group => group.ToList());

        var tree = categories
            .Where(category => category.ParentId is null)
            .Select(category => BuildNode(category, byParent))
            .ToList();

        await _cache.SetAsync(key, tree, lifetime, cancellationToken);

        return tree;
    }

    public async Task<ServiceResult<CategoryResponse>> CreateAsync(
        CategoryWriteRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ParentId is not null &&
            !await _db.Categories.AnyAsync(
                category => category.Id == request.ParentId, cancellationToken))
        {
            return ServiceResult<CategoryResponse>.Fail(422, "Parent category not found.");
        }

        var taken = (await _db.Categories
                .Select(category => category.Slug)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        var slug = string.IsNullOrWhiteSpace(request.Slug)
            ? SlugGenerator.MakeUnique(SlugGenerator.Create(request.Name), taken, 140)
            : request.Slug.Trim();

        if (taken.Contains(slug))
        {
            return ServiceResult<CategoryResponse>.Fail(
                409, "A category with that slug already exists.");
        }

        var now = DateTimeOffset.UtcNow;
        var category = new Category
        {
            Name = request.Name.Trim(),
            Slug = slug,
            ParentId = request.ParentId,
            SortOrder = request.SortOrder,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Categories.Add(category);
        await _db.SaveChangesAsync(cancellationToken);
        await _cache.BumpVersionAsync(cancellationToken);

        _logger.LogInformation(
            "Created category {CategoryId} ({Slug})", category.Id, category.Slug);

        return ServiceResult<CategoryResponse>.Created(ToResponse(category));
    }

    public async Task<ServiceResult<CategoryResponse>> UpdateAsync(
        Guid categoryId,
        CategoryWriteRequest request,
        CancellationToken cancellationToken)
    {
        var category = await _db.Categories
            .SingleOrDefaultAsync(item => item.Id == categoryId, cancellationToken);

        if (category is null)
        {
            return ServiceResult<CategoryResponse>.Fail(404, "Category not found.");
        }

        if (request.ParentId is not null)
        {
            if (request.ParentId == categoryId)
            {
                return ServiceResult<CategoryResponse>.Fail(
                    422, "A category cannot be its own parent.");
            }

            if (!await _db.Categories.AnyAsync(
                    item => item.Id == request.ParentId, cancellationToken))
            {
                return ServiceResult<CategoryResponse>.Fail(
                    422, "Parent category not found.");
            }

            if (await IsDescendantAsync(categoryId, request.ParentId.Value, cancellationToken))
            {
                return ServiceResult<CategoryResponse>.Fail(
                    422, "A category cannot be moved under one of its descendants.");
            }
        }

        if (!string.IsNullOrWhiteSpace(request.Slug) &&
            !string.Equals(request.Slug, category.Slug, StringComparison.Ordinal))
        {
            var slug = request.Slug.Trim();

            if (await _db.Categories.AnyAsync(
                    item => item.Slug == slug && item.Id != categoryId,
                    cancellationToken))
            {
                return ServiceResult<CategoryResponse>.Fail(
                    409, "A category with that slug already exists.");
            }

            category.Slug = slug;
        }

        category.Name = request.Name.Trim();
        category.ParentId = request.ParentId;
        category.SortOrder = request.SortOrder;
        category.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        await _cache.BumpVersionAsync(cancellationToken);

        return ServiceResult<CategoryResponse>.Ok(ToResponse(category));
    }

    public async Task<ServiceResult<MessageResponse>> DeleteAsync(
        Guid categoryId,
        CancellationToken cancellationToken)
    {
        var category = await _db.Categories
            .SingleOrDefaultAsync(item => item.Id == categoryId, cancellationToken);

        if (category is null)
        {
            return ServiceResult<MessageResponse>.Fail(404, "Category not found.");
        }

        if (await _db.Products.AnyAsync(
                product => product.CategoryId == categoryId, cancellationToken))
        {
            return ServiceResult<MessageResponse>.Fail(
                409, "Category has products assigned. Reassign them first.");
        }

        if (await _db.Categories.AnyAsync(
                item => item.ParentId == categoryId, cancellationToken))
        {
            return ServiceResult<MessageResponse>.Fail(
                409, "Category has subcategories. Move or delete them first.");
        }

        _db.Categories.Remove(category);
        await _db.SaveChangesAsync(cancellationToken);
        await _cache.BumpVersionAsync(cancellationToken);

        _logger.LogInformation("Deleted category {CategoryId}", categoryId);

        return ServiceResult<MessageResponse>.Ok(new MessageResponse("Category deleted"));
    }

    private async Task<bool> IsDescendantAsync(
        Guid ancestorId,
        Guid candidateId,
        CancellationToken cancellationToken)
    {
        var links = await _db.Categories
            .AsNoTracking()
            .Select(category => new { category.Id, category.ParentId })
            .ToDictionaryAsync(
                category => category.Id,
                category => category.ParentId,
                cancellationToken);

        var current = candidateId;
        var guard = 0;

        while (links.TryGetValue(current, out var parentId) && guard++ < links.Count)
        {
            if (parentId == ancestorId)
            {
                return true;
            }

            if (parentId is null)
            {
                return false;
            }

            current = parentId.Value;
        }

        return false;
    }

    private static CategoryTreeNodeResponse BuildNode(
        Category category,
        IReadOnlyDictionary<Guid, List<Category>> byParent) =>
        new(
            category.Id,
            category.Name,
            category.Slug,
            byParent.TryGetValue(category.Id, out var children)
                ? children.Select(child => BuildNode(child, byParent)).ToList()
                : []);

    private static CategoryResponse ToResponse(Category category) => new(
        category.Id,
        category.Name,
        category.Slug,
        category.ParentId,
        category.SortOrder,
        category.CreatedAt,
        category.UpdatedAt);
}
