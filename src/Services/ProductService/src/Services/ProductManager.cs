using System.Security.Cryptography;
using System.Text;
using Ecommerce.Contracts.Enums;
using Ecommerce.Contracts.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using ProductService.Api.Contracts;
using ProductService.Api.Data;
using ProductService.Api.Entities;

namespace ProductService.Api.Services;

/// <summary>
/// Catalog queries and admin product mutations. Public reads are cached in Redis
/// (list 60s, detail 5m); writes bump the shared catalog version to invalidate.
/// </summary>
public sealed class ProductManager
{
    private readonly ProductDbContext _db;
    private readonly ICatalogCache _cache;
    private readonly IPublishEndpoint _publisher;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ProductManager> _logger;

    public ProductManager(
        ProductDbContext db,
        ICatalogCache cache,
        IPublishEndpoint publisher,
        IConfiguration configuration,
        ILogger<ProductManager> logger)
    {
        _db = db;
        _cache = cache;
        _publisher = publisher;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<PagedProductsResponse> GetProductsAsync(
        ProductQuery query,
        CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var perPage = Math.Clamp(query.PerPage, 1, 100);
        var version = await _cache.GetVersionAsync(cancellationToken);
        var key = $"catalog:products:{version}:{Hash(query.Normalize(page, perPage))}";
        var lifetime = TimeSpan.FromSeconds(
            _configuration.GetValue("Cache:ProductListSeconds", 60));

        var cached = await _cache.GetAsync<PagedProductsResponse>(key, cancellationToken);

        if (cached is not null)
        {
            return cached;
        }

        var products = _db.Products
            .AsNoTracking()
            .Where(product => product.Status == ProductStatus.Active);

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var categoryIds = await ResolveCategoryIdsAsync(query.Category, cancellationToken);

            if (categoryIds.Count == 0)
            {
                return await CacheEmptyAsync(key, page, perPage, lifetime, cancellationToken);
            }

            products = products.Where(product => categoryIds.Contains(product.CategoryId));
        }

        if (query.MinPrice is not null)
        {
            products = products.Where(product => product.Price >= query.MinPrice);
        }

        if (query.MaxPrice is not null)
        {
            products = products.Where(product => product.Price <= query.MaxPrice);
        }

        var total = await products.CountAsync(cancellationToken);

        var ordered = query.Sort switch
        {
            "price_asc" => products.OrderBy(product => product.Price)
                .ThenBy(product => product.Id),
            "price_desc" => products.OrderByDescending(product => product.Price)
                .ThenBy(product => product.Id),
            "name_asc" => products.OrderBy(product => product.Name)
                .ThenBy(product => product.Id),
            _ => products.OrderByDescending(product => product.CreatedAt)
                .ThenBy(product => product.Id)
        };

        var items = await ordered
            .Skip((page - 1) * perPage)
            .Take(perPage)
            .Select(product => new ProductListItemResponse(
                product.Id,
                product.Name,
                product.Slug,
                product.Price,
                product.Images
                    .OrderBy(image => image.SortOrder)
                    .Select(image => image.Url)
                    .FirstOrDefault(),
                product.AvgRating,
                product.Variants.Sum(variant => variant.Stock) > 0
                    ? "in_stock"
                    : "out_of_stock",
                product.Category!.Slug))
            .ToListAsync(cancellationToken);

        var response = new PagedProductsResponse(items, total, page, perPage);
        await _cache.SetAsync(key, response, lifetime, cancellationToken);

        return response;
    }

    public async Task<ProductDetailResponse?> GetProductAsync(
        string slug,
        CancellationToken cancellationToken)
    {
        var version = await _cache.GetVersionAsync(cancellationToken);
        var key = $"catalog:product:{version}:{slug.Trim().ToLowerInvariant()}";
        var lifetime = TimeSpan.FromSeconds(
            _configuration.GetValue("Cache:ProductDetailSeconds", 300));

        var cached = await _cache.GetAsync<ProductDetailResponse>(key, cancellationToken);

        if (cached is not null)
        {
            return cached;
        }

        var product = await LoadDetailAsync(
            p => p.Slug == slug && p.Status == ProductStatus.Active,
            cancellationToken);

        if (product is null)
        {
            return null;
        }

        var response = ToDetail(product);
        await _cache.SetAsync(key, response, lifetime, cancellationToken);

        return response;
    }

    public async Task<ServiceResult<ProductDetailResponse>> CreateAsync(
        ProductWriteRequest request,
        CancellationToken cancellationToken)
    {
        var category = await FindCategoryAsync(request.CategoryId!.Value, cancellationToken);

        if (category is null)
        {
            return ServiceResult<ProductDetailResponse>.Fail(422, "Category not found.");
        }

        var now = DateTimeOffset.UtcNow;
        var slug = await MakeUniqueProductSlugAsync(request.Name, cancellationToken);

        var product = new Product
        {
            Name = request.Name.Trim(),
            Slug = slug,
            Description = request.Description?.Trim() ?? string.Empty,
            Price = request.Price,
            CategoryId = category.Id,
            Status = ProductStatus.Draft,
            Tags = NormalizeTags(request.Tags),
            CreatedAt = now,
            UpdatedAt = now
        };

        var variants = await BuildVariantsAsync(product, request.Variants, cancellationToken);

        if (!variants.Succeeded)
        {
            return ServiceResult<ProductDetailResponse>.Fail(
                variants.StatusCode, variants.Error!);
        }

        product.Variants = variants.Value!;
        product.Images = BuildImages(product.Id, request.Images);

        _db.Products.Add(product);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Created draft product {ProductId} ({Slug}) with {VariantCount} variants",
            product.Id,
            product.Slug,
            product.Variants.Count);

        var created = await LoadDetailAsync(
            p => p.Id == product.Id,
            cancellationToken);

        return ServiceResult<ProductDetailResponse>.Created(ToDetail(created!));
    }

    public async Task<ServiceResult<ProductDetailResponse>> UpdateAsync(
        Guid productId,
        ProductWriteRequest request,
        CancellationToken cancellationToken)
    {
        var product = await _db.Products
            .Include(p => p.Category)
            .Include(p => p.Variants)
            .Include(p => p.Images)
            .SingleOrDefaultAsync(p => p.Id == productId, cancellationToken);

        if (product is null || product.Status == ProductStatus.Deleted)
        {
            return ServiceResult<ProductDetailResponse>.Fail(404, "Product not found.");
        }

        var category = await FindCategoryAsync(request.CategoryId!.Value, cancellationToken);

        if (category is null)
        {
            return ServiceResult<ProductDetailResponse>.Fail(422, "Category not found.");
        }

        product.Price = request.Price;

        var variants = await BuildVariantsAsync(product, request.Variants, cancellationToken);

        if (!variants.Succeeded)
        {
            return ServiceResult<ProductDetailResponse>.Fail(
                variants.StatusCode, variants.Error!);
        }

        var previousStock = product.Variants
            .ToDictionary(
                variant => variant.Sku,
                variant => variant.Stock,
                StringComparer.OrdinalIgnoreCase);

        var now = DateTimeOffset.UtcNow;

        var existingBySku = product.Variants.ToDictionary(
            variant => variant.Sku,
            StringComparer.OrdinalIgnoreCase);

        var keptVariants = new List<ProductVariant>();

        foreach (var requested in variants.Value!)
        {
            if (existingBySku.Remove(requested.Sku, out var existing))
            {
                existing.Size = requested.Size;
                existing.Color = requested.Color;
                existing.Price = requested.Price;
                existing.Stock = requested.Stock;
                existing.UpdatedAt = now;
                keptVariants.Add(existing);
            }
            else
            {
                requested.ProductId = product.Id;
                requested.CreatedAt = now;
                requested.UpdatedAt = now;
                _db.Variants.Add(requested);
                keptVariants.Add(requested);
            }
        }

        foreach (var removed in existingBySku.Values)
        {
            _db.Variants.Remove(removed);
        }

        _db.Images.RemoveRange(product.Images);

        var images = BuildImages(product.Id, request.Images);

        product.Name = request.Name.Trim();
        product.Description = request.Description?.Trim() ?? string.Empty;
        product.Price = request.Price;
        product.CategoryId = category.Id;
        product.Category = category;
        product.Tags = NormalizeTags(request.Tags);
        product.Variants = keptVariants;
        product.Images = images;
        product.Version++;
        product.UpdatedAt = now;

        foreach (var variant in keptVariants)
        {
            var hadStock = previousStock.TryGetValue(variant.Sku, out var previous) &&
                previous > 0;

            if (variant.Stock == 0 && (hadStock || !previousStock.ContainsKey(variant.Sku)))
            {
                await _publisher.Publish(
                    new ProductOutOfStock(
                        product.Id,
                        variant.Id,
                        product.Name,
                        now),
                    cancellationToken);
            }
        }

        if (product.Status == ProductStatus.Active)
        {
            await PublishUpdatedAsync(product, now, cancellationToken);
        }

        await _db.SaveChangesAsync(cancellationToken);

        await _cache.BumpVersionAsync(cancellationToken);

        _logger.LogInformation("Updated product {ProductId}", product.Id);

        var updated = await LoadDetailAsync(p => p.Id == product.Id, cancellationToken);

        return ServiceResult<ProductDetailResponse>.Ok(ToDetail(updated!));
    }

    public async Task<ServiceResult<ProductDetailResponse>> PublishAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var product = await _db.Products
            .Include(p => p.Category)
            .Include(p => p.Variants)
            .Include(p => p.Images)
            .SingleOrDefaultAsync(p => p.Id == productId, cancellationToken);

        if (product is null)
        {
            return ServiceResult<ProductDetailResponse>.Fail(404, "Product not found.");
        }

        if (product.Status == ProductStatus.Deleted)
        {
            return ServiceResult<ProductDetailResponse>.Fail(
                409, "A deleted product cannot be published.");
        }

        if (product.Status == ProductStatus.Active)
        {
            return ServiceResult<ProductDetailResponse>.Ok(ToDetail(product));
        }

        var now = DateTimeOffset.UtcNow;
        product.Status = ProductStatus.Active;
        product.Version++;
        product.UpdatedAt = now;

        await _publisher.Publish(
            new ProductCreated(
                product.Id,
                product.Slug,
                product.Name,
                product.Description,
                product.CategoryId,
                product.Category?.Slug ?? string.Empty,
                product.Price,
                product.Tags,
                ToVariantContracts(product.Variants),
                product.CreatedAt),
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);
        await _cache.BumpVersionAsync(cancellationToken);

        _logger.LogInformation(
            "Published product {ProductId} ({Slug})", product.Id, product.Slug);

        return ServiceResult<ProductDetailResponse>.Ok(ToDetail(product));
    }

    public async Task<ServiceResult<MessageResponse>> DeleteAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var product = await _db.Products
            .SingleOrDefaultAsync(p => p.Id == productId, cancellationToken);

        if (product is null)
        {
            return ServiceResult<MessageResponse>.Fail(404, "Product not found.");
        }

        if (product.Status == ProductStatus.Deleted)
        {
            return ServiceResult<MessageResponse>.Ok(new MessageResponse("Product deleted"));
        }

        var now = DateTimeOffset.UtcNow;
        product.Status = ProductStatus.Deleted;
        product.DeletedAt = now;
        product.UpdatedAt = now;
        product.Version++;

        await _publisher.Publish(new ProductDeleted(product.Id, now), cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        await _cache.BumpVersionAsync(cancellationToken);

        _logger.LogInformation("Soft-deleted product {ProductId}", product.Id);

        return ServiceResult<MessageResponse>.Ok(new MessageResponse("Product deleted"));
    }

    private async Task<PagedProductsResponse> CacheEmptyAsync(
        string key,
        int page,
        int perPage,
        TimeSpan lifetime,
        CancellationToken cancellationToken)
    {
        var empty = new PagedProductsResponse([], 0, page, perPage);
        await _cache.SetAsync(key, empty, lifetime, cancellationToken);
        return empty;
    }

    private async Task<HashSet<Guid>> ResolveCategoryIdsAsync(
        string categorySlug,
        CancellationToken cancellationToken)
    {
        var slug = categorySlug.Trim().ToLowerInvariant();
        var categories = await _db.Categories
            .AsNoTracking()
            .Select(category => new { category.Id, category.Slug, category.ParentId })
            .ToListAsync(cancellationToken);

        var root = categories.FirstOrDefault(category => category.Slug == slug);

        if (root is null)
        {
            return [];
        }

        var ids = new HashSet<Guid> { root.Id };
        var queue = new Queue<Guid>();
        queue.Enqueue(root.Id);

        while (queue.Count > 0)
        {
            var parentId = queue.Dequeue();

            foreach (var child in categories.Where(c => c.ParentId == parentId))
            {
                if (ids.Add(child.Id))
                {
                    queue.Enqueue(child.Id);
                }
            }
        }

        return ids;
    }

    private async Task<ServiceResult<List<ProductVariant>>> BuildVariantsAsync(
        Product product,
        IReadOnlyList<VariantRequest> requests,
        CancellationToken cancellationToken)
    {
        var taken = await _db.Variants
            .Where(variant => variant.ProductId != product.Id)
            .Select(variant => variant.Sku)
            .ToListAsync(cancellationToken);

        var takenSkus = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
        var variants = new List<ProductVariant>(requests.Count);
        var now = DateTimeOffset.UtcNow;

        for (var index = 0; index < requests.Count; index++)
        {
            var request = requests[index];
            var sku = request.Sku?.Trim();

            if (string.IsNullOrWhiteSpace(sku))
            {
                sku = SlugGenerator.MakeUnique(
                    $"{product.Slug}-{index + 1}", takenSkus, 80);
            }
            else if (!takenSkus.Add(sku))
            {
                return ServiceResult<List<ProductVariant>>.Fail(
                    422, $"SKU '{sku}' already exists.");
            }

            takenSkus.Add(sku);

            variants.Add(new ProductVariant
            {
                ProductId = product.Id,
                Sku = sku,
                Size = string.IsNullOrWhiteSpace(request.Size) ? null : request.Size.Trim(),
                Color = string.IsNullOrWhiteSpace(request.Color)
                    ? null
                    : request.Color.Trim(),
                Price = request.Price ?? product.Price,
                Stock = request.Stock,
                CreatedAt = now,
                UpdatedAt = now
            });
        }

        return ServiceResult<List<ProductVariant>>.Ok(variants);
    }

    private static List<ProductImage> BuildImages(
        Guid productId,
        IReadOnlyList<string> urls) =>
        urls
            .Where(url => !string.IsNullOrWhiteSpace(url))
            .Select((url, index) => new ProductImage
            {
                ProductId = productId,
                Url = url.Trim(),
                SortOrder = index
            })
            .ToList();

    private static List<string> NormalizeTags(IEnumerable<string> tags) =>
        tags
            .Select(tag => tag.Trim())
            .Where(tag => tag.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private async Task<Category?> FindCategoryAsync(
        Guid categoryId,
        CancellationToken cancellationToken) =>
        await _db.Categories.SingleOrDefaultAsync(
            category => category.Id == categoryId, cancellationToken);

    private async Task<string> MakeUniqueProductSlugAsync(
        string name,
        CancellationToken cancellationToken)
    {
        var taken = (await _db.Products
                .Select(product => product.Slug)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        return SlugGenerator.MakeUnique(
            SlugGenerator.Create(name, 200), taken, 200);
    }

    private async Task<Product?> LoadDetailAsync(
        System.Linq.Expressions.Expression<Func<Product, bool>> predicate,
        CancellationToken cancellationToken) =>
        await _db.Products
            .AsNoTracking()
            .Include(product => product.Category)
            .Include(product => product.Variants)
            .Include(product => product.Images)
            .SingleOrDefaultAsync(predicate, cancellationToken);

    private async Task PublishUpdatedAsync(
        Product product,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await _publisher.Publish(
            new ProductUpdated(
                product.Id,
                product.Slug,
                product.Name,
                product.Description,
                product.CategoryId,
                product.Category?.Slug ?? string.Empty,
                product.Price,
                product.Tags,
                ToVariantContracts(product.Variants),
                now,
                product.Version),
            cancellationToken);

    private static IReadOnlyList<ProductVariantContract> ToVariantContracts(
        IEnumerable<ProductVariant> variants) =>
        variants
            .OrderBy(variant => variant.Sku)
            .Select(variant => new ProductVariantContract(
                variant.Id,
                variant.Sku,
                variant.Size,
                variant.Color,
                variant.Price,
                variant.Stock))
            .ToList();

    private static ProductDetailResponse ToDetail(Product product) => new(
        product.Id,
        product.Name,
        product.Slug,
        product.Description,
        product.Price,
        product.Status.ToString().ToLowerInvariant(),
        new CategorySummaryResponse(
            product.CategoryId,
            product.Category?.Name ?? string.Empty,
            product.Category?.Slug ?? string.Empty),
        product.Variants
            .OrderBy(variant => variant.Sku)
            .Select(variant => new VariantResponse(
                variant.Id,
                variant.Sku,
                variant.Size,
                variant.Color,
                variant.Price,
                variant.Stock))
            .ToList(),
        product.Images
            .OrderBy(image => image.SortOrder)
            .Select(image => image.Url)
            .ToList(),
        product.Tags,
        product.AvgRating,
        product.ReviewCount,
        product.Variants.Sum(variant => variant.Stock),
        product.Images
            .OrderBy(image => image.SortOrder)
            .Select(image => image.Url)
            .FirstOrDefault(),
        product.CreatedAt,
        product.UpdatedAt);

    private static string Hash(ProductQuery query)
    {
        var canonical = string.Join(
            '|',
            query.Category ?? string.Empty,
            query.MinPrice?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty,
            query.MaxPrice?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty,
            query.Sort ?? string.Empty,
            query.Page,
            query.PerPage);

        return Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(canonical)))[..24];
    }
}

public sealed record ProductQuery(
    string? Category,
    decimal? MinPrice,
    decimal? MaxPrice,
    string? Sort,
    int Page,
    int PerPage)
{
    public ProductQuery Normalize(int page, int perPage) =>
        this with { Page = page, PerPage = perPage };
}
