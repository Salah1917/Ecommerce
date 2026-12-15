using System.Net;
using Ecommerce.Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProductService.Api.Data;
using ProductService.Tests.Infrastructure;
using Xunit;

namespace ProductService.Tests;

public sealed class ProductFlowTests
{
    [Fact]
    public async Task Public_list_returns_only_active_products()
    {
        using var factory = new ProductApiFactory();
        var client = new ProductTestClient(factory);
        var category = await ProductTestData.CreateCategoryAsync(client, "Shoes");

        var draft = await ProductTestData.CreateProductAsync(
            client, category.Id, "Draft Runner", 80m, publish: false);
        var active = await ProductTestData.CreateProductAsync(
            client, category.Id, "Live Runner", 90m);

        var list = await client.ReadAsync<ProductListBody>(
            await client.GetAsync("/api/products"));

        var item = Assert.Single(list!.Items);
        Assert.Equal(active.Id, item.Id);
        Assert.Equal("in_stock", item.StockStatus);
        Assert.Equal("shoes", item.CategorySlug);
        Assert.Equal(1, list.Total);

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/products/{draft.Slug}")).StatusCode);

        var detail = await client.ReadAsync<ProductDetailBody>(
            await client.GetAsync($"/api/products/{active.Slug}"));

        Assert.Equal(active.Id, detail!.Id);
        Assert.Equal("active", detail.Status);
        Assert.Equal("https://cdn.example.com/product.png", detail.ThumbnailUrl);
        Assert.Single(detail.Variants);
    }

    [Fact]
    public async Task Public_list_filters_category_price_and_sorts()
    {
        using var factory = new ProductApiFactory();
        var client = new ProductTestClient(factory);

        var shoes = await ProductTestData.CreateCategoryAsync(client, "Shoes");
        var hats = await ProductTestData.CreateCategoryAsync(client, "Hats");

        await ProductTestData.CreateProductAsync(client, shoes.Id, "Cheap Shoe", 50m);
        await ProductTestData.CreateProductAsync(client, shoes.Id, "Premium Shoe", 150m);
        await ProductTestData.CreateProductAsync(client, hats.Id, "Sun Hat", 80m);

        var filtered = await client.ReadAsync<ProductListBody>(
            await client.GetAsync("/api/products?category=shoes&min_price=100"));

        Assert.Equal(1, filtered!.Total);
        Assert.Equal("Premium Shoe", Assert.Single(filtered.Items).Name);

        var sorted = await client.ReadAsync<ProductListBody>(
            await client.GetAsync("/api/products?sort=price_asc&per_page=100"));

        Assert.Equal(3, sorted!.Total);
        Assert.Equal(50m, sorted.Items[0].Price);

        var paged = await client.ReadAsync<ProductListBody>(
            await client.GetAsync("/api/products?page=2&per_page=1&sort=price_asc"));

        Assert.Single(paged!.Items);
        Assert.Equal(2, paged.Page);
        Assert.Equal(3, paged.Total);

        var empty = await client.ReadAsync<ProductListBody>(
            await client.GetAsync("/api/products?min_price=10000"));

        Assert.Empty(empty!.Items);
        Assert.Equal(0, empty.Total);

        Assert.Equal(
            HttpStatusCode.UnprocessableEntity,
            (await client.GetAsync("/api/products?sort=unknown")).StatusCode);
    }

    [Fact]
    public async Task Admin_create_requires_admin_and_generates_unique_slugs()
    {
        using var factory = new ProductApiFactory();
        var client = new ProductTestClient(factory);
        var category = await ProductTestData.CreateCategoryAsync(client, "Shoes");
        var payload = ProductTestData.ProductPayload(category.Id, "Running Shoe", 99m);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsync("/api/admin/products", payload)).StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.PostAsync(
                "/api/admin/products", payload, Guid.NewGuid(), "customer")).StatusCode);

        var first = await client.PostAsync(
            "/api/admin/products", payload, ProductTestData.AdminId, "admin");

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var created = (await client.ReadAsync<ProductDetailBody>(first))!;
        Assert.Equal("draft", created.Status);
        Assert.Equal("running-shoe", created.Slug);
        Assert.Equal(99m, Assert.Single(created.Variants).Price);

        var second = await client.PostAsync(
            "/api/admin/products", payload, ProductTestData.AdminId, "admin");

        var duplicate = (await client.ReadAsync<ProductDetailBody>(second))!;
        Assert.Equal("running-shoe-2", duplicate.Slug);
    }

    [Fact]
    public async Task Create_validates_price_variants_and_category()
    {
        using var factory = new ProductApiFactory();
        var client = new ProductTestClient(factory);
        var category = await ProductTestData.CreateCategoryAsync(client, "Shoes");

        var negativePrice = ProductTestData.ProductPayload(category.Id, "Bad", -1m);
        Assert.Equal(
            HttpStatusCode.UnprocessableEntity,
            (await client.PostAsync(
                "/api/admin/products",
                negativePrice,
                ProductTestData.AdminId,
                "admin")).StatusCode);

        var noVariants = new
        {
            name = "No variants",
            description = "missing",
            price = 10m,
            category_id = category.Id,
            variants = Array.Empty<object>(),
            images = Array.Empty<string>(),
            tags = Array.Empty<string>()
        };

        Assert.Equal(
            HttpStatusCode.UnprocessableEntity,
            (await client.PostAsync(
                "/api/admin/products",
                noVariants,
                ProductTestData.AdminId,
                "admin")).StatusCode);

        var unknownCategory = ProductTestData.ProductPayload(
            Guid.NewGuid(), "Orphan", 10m);

        Assert.Equal(
            HttpStatusCode.UnprocessableEntity,
            (await client.PostAsync(
                "/api/admin/products",
                unknownCategory,
                ProductTestData.AdminId,
                "admin")).StatusCode);
    }

    [Fact]
    public async Task Publish_emits_product_created_once()
    {
        using var factory = new ProductApiFactory();
        var client = new ProductTestClient(factory);
        var category = await ProductTestData.CreateCategoryAsync(client, "Shoes");
        var draft = await ProductTestData.CreateProductAsync(
            client, category.Id, "Runner", 100m, publish: false);

        var published = await ProductTestData.PublishAsync(client, draft.Id);

        Assert.Equal("active", published.Status);

        var created = Assert.Single(
            factory.Publisher.MessagesOf<ProductCreated>(),
            message => message.ProductId == draft.Id);

        Assert.Equal("runner", created.Slug);
        Assert.Single(created.Variants);

        await ProductTestData.PublishAsync(client, draft.Id);

        Assert.Single(
            factory.Publisher.MessagesOf<ProductCreated>(),
            message => message.ProductId == draft.Id);
    }

    [Fact]
    public async Task Update_refreshes_caches_and_emits_events()
    {
        using var factory = new ProductApiFactory();
        var client = new ProductTestClient(factory);
        var category = await ProductTestData.CreateCategoryAsync(client, "Shoes");
        var product = await ProductTestData.CreateProductAsync(
            client, category.Id, "Runner", 100m, stock: 5, sku: "RUN-1");

        await client.GetAsync("/api/products");
        await client.GetAsync($"/api/products/{product.Slug}");

        var update = ProductTestData.ProductPayload(
            category.Id, "Runner Pro", 120m, stock: 0, sku: "RUN-1");

        var response = await client.PutAsync(
            $"/api/admin/products/{product.Id}",
            update,
            ProductTestData.AdminId,
            "admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updated = (await client.ReadAsync<ProductDetailBody>(response))!;
        Assert.Equal("Runner Pro", updated.Name);
        Assert.Equal(120m, updated.Price);
        Assert.Equal(0, updated.Stock);

        Assert.Single(
            factory.Publisher.MessagesOf<ProductUpdated>(),
            message => message.ProductId == product.Id);
        Assert.Single(
            factory.Publisher.MessagesOf<ProductOutOfStock>(),
            message => message.ProductId == product.Id);

        var detail = await client.ReadAsync<ProductDetailBody>(
            await client.GetAsync($"/api/products/{product.Slug}"));

        Assert.Equal("Runner Pro", detail!.Name);
        Assert.Equal(120m, detail.Price);

        var list = await client.ReadAsync<ProductListBody>(
            await client.GetAsync("/api/products"));

        Assert.Equal("Runner Pro", Assert.Single(list!.Items).Name);
    }

    [Fact]
    public async Task Delete_soft_deletes_and_emits_product_deleted()
    {
        using var factory = new ProductApiFactory();
        var client = new ProductTestClient(factory);
        var category = await ProductTestData.CreateCategoryAsync(client, "Shoes");
        var product = await ProductTestData.CreateProductAsync(
            client, category.Id, "Runner", 100m);

        var response = await client.DeleteAsync(
            $"/api/admin/products/{product.Id}",
            ProductTestData.AdminId,
            "admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/products/{product.Slug}")).StatusCode);

        var list = await client.ReadAsync<ProductListBody>(
            await client.GetAsync("/api/products"));
        Assert.Empty(list!.Items);

        Assert.Single(
            factory.Publisher.MessagesOf<ProductDeleted>(),
            message => message.ProductId == product.Id);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProductDbContext>();
        var stored = await db.Products.SingleAsync(item => item.Id == product.Id);

        Assert.Equal(Ecommerce.Contracts.Enums.ProductStatus.Deleted, stored.Status);
        Assert.NotNull(stored.DeletedAt);
    }

    [Fact]
    public async Task Category_tree_supports_nesting_and_cache_invalidation()
    {
        using var factory = new ProductApiFactory();
        var client = new ProductTestClient(factory);

        var parent = await ProductTestData.CreateCategoryAsync(
            client, "Men", slug: "men");
        var child = await ProductTestData.CreateCategoryAsync(
            client, "Shoes", parent.Id, slug: "men-shoes");

        var tree = await client.ReadAsync<List<CategoryTreeBody>>(
            await client.GetAsync("/api/categories"));

        var root = Assert.Single(tree!);
        Assert.Equal("Men", root.Name);
        var nested = Assert.Single(root.Children);
        Assert.Equal(child.Id, nested.Id);

        var update = new
        {
            name = "Footwear",
            slug = "men-shoes",
            parent_id = parent.Id,
            sort_order = 1
        };

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PutAsync(
                $"/api/admin/categories/{child.Id}",
                update,
                ProductTestData.AdminId,
                "admin")).StatusCode);

        var refreshed = await client.ReadAsync<List<CategoryTreeBody>>(
            await client.GetAsync("/api/categories"));

        Assert.Equal(
            "Footwear",
            Assert.Single(Assert.Single(refreshed!).Children).Name);

        Assert.Equal(
            HttpStatusCode.Conflict,
            (await client.PostAsync(
                "/api/admin/categories",
                ProductTestData.CategoryPayload("Duplicate", slug: "men"),
                ProductTestData.AdminId,
                "admin")).StatusCode);
    }

    [Fact]
    public async Task Category_delete_conflicts_when_products_or_children_exist()
    {
        using var factory = new ProductApiFactory();
        var client = new ProductTestClient(factory);

        var parent = await ProductTestData.CreateCategoryAsync(client, "Men");
        await ProductTestData.CreateCategoryAsync(client, "Shoes", parent.Id);

        Assert.Equal(
            HttpStatusCode.Conflict,
            (await client.DeleteAsync(
                $"/api/admin/categories/{parent.Id}",
                ProductTestData.AdminId,
                "admin")).StatusCode);

        var used = await ProductTestData.CreateCategoryAsync(client, "Hats");
        await ProductTestData.CreateProductAsync(client, used.Id, "Cap", 20m);

        Assert.Equal(
            HttpStatusCode.Conflict,
            (await client.DeleteAsync(
                $"/api/admin/categories/{used.Id}",
                ProductTestData.AdminId,
                "admin")).StatusCode);

        var empty = await ProductTestData.CreateCategoryAsync(client, "Empty");

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.DeleteAsync(
                $"/api/admin/categories/{empty.Id}",
                ProductTestData.AdminId,
                "admin")).StatusCode);
    }

    [Fact]
    public async Task Admin_mutations_require_authentication()
    {
        using var factory = new ProductApiFactory();
        var client = new ProductTestClient(factory);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.DeleteAsync($"/api/admin/products/{Guid.NewGuid()}"))
                .StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.DeleteAsync(
                $"/api/admin/products/{Guid.NewGuid()}",
                Guid.NewGuid(),
                "customer")).StatusCode);
    }
}
