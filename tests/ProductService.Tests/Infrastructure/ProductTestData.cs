using System.Net;
using Xunit;

namespace ProductService.Tests.Infrastructure;

/// <summary>
/// Shared API helpers for building catalog fixtures through the admin endpoints.
/// </summary>
public static class ProductTestData
{
    public static readonly Guid AdminId =
        Guid.Parse("11111111-1111-1111-1111-111111111111");

    public static object CategoryPayload(
        string name,
        Guid? parentId = null,
        string? slug = null) => new
    {
        name,
        slug,
        parent_id = parentId,
        sort_order = 0
    };

    public static object ProductPayload(
        Guid categoryId,
        string name,
        decimal price,
        int stock = 10,
        string? sku = null,
        string description = "A test product",
        string[]? images = null,
        string[]? tags = null) => new
    {
        name,
        description,
        price,
        category_id = categoryId,
        variants = new[]
        {
            new
            {
                sku,
                size = "M",
                color = "black",
                price,
                stock
            }
        },
        images = images ?? ["https://cdn.example.com/product.png"],
        tags = tags ?? ["test"]
    };

    public static async Task<CategoryBody> CreateCategoryAsync(
        ProductTestClient client,
        string name,
        Guid? parentId = null,
        string? slug = null)
    {
        var response = await client.PostAsync(
            "/api/admin/categories",
            CategoryPayload(name, parentId, slug),
            AdminId,
            "admin");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return (await client.ReadAsync<CategoryBody>(response))!;
    }

    public static async Task<ProductDetailBody> CreateProductAsync(
        ProductTestClient client,
        Guid categoryId,
        string name,
        decimal price,
        int stock = 10,
        string? sku = null,
        bool publish = true)
    {
        var response = await client.PostAsync(
            "/api/admin/products",
            ProductPayload(categoryId, name, price, stock, sku),
            AdminId,
            "admin");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var product = (await client.ReadAsync<ProductDetailBody>(response))!;

        return publish ? await PublishAsync(client, product.Id) : product;
    }

    public static async Task<ProductDetailBody> PublishAsync(
        ProductTestClient client,
        Guid productId)
    {
        var response = await client.PostAsync(
            $"/api/admin/products/{productId}/publish",
            null,
            AdminId,
            "admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await client.ReadAsync<ProductDetailBody>(response))!;
    }
}
