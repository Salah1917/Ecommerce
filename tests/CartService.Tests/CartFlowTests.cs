using System.Net;
using CartService.Tests.Infrastructure;
using Ecommerce.Contracts.Events;
using Xunit;

namespace CartService.Tests;

public sealed class CartFlowTests
{
    private static readonly Guid UserId =
        Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task Add_creates_cart_and_increments_existing_items()
    {
        using var factory = new CartApiFactory();
        var client = new CartTestClient(factory);
        var variantId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        factory.Catalog.Add(TestVariants.Create(variantId, productId));

        var first = await client.PostAsync(
            "/api/cart/items",
            new { product_id = productId, variant_id = variantId, quantity = 1 },
            UserId);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var cart = (await client.ReadAsync<CartBody>(first))!;
        var item = Assert.Single(cart.Items);

        Assert.Equal(variantId, item.VariantId);
        Assert.Equal(1, item.Quantity);
        Assert.Equal(100m, item.UnitPrice);
        Assert.Equal(100m, item.PriceSnapshot);
        Assert.Equal(100m, cart.Total);
        Assert.Equal(1, cart.ItemCount);
        Assert.True(item.Available);
        Assert.False(item.PriceChanged);

        var second = await client.PostAsync(
            "/api/cart/items",
            new { product_id = productId, variant_id = variantId, quantity = 2 },
            UserId);

        var incremented = (await client.ReadAsync<CartBody>(second))!;
        var merged = Assert.Single(incremented.Items);

        Assert.Equal(3, merged.Quantity);
        Assert.Equal(100m, merged.PriceSnapshot);
        Assert.Equal(300m, incremented.Total);
        Assert.Equal(3, incremented.ItemCount);
    }

    [Fact]
    public async Task Add_rejects_out_of_stock_and_oversized_quantities()
    {
        using var factory = new CartApiFactory();
        var client = new CartTestClient(factory);
        var productId = Guid.NewGuid();

        var outOfStock = Guid.NewGuid();
        factory.Catalog.Add(TestVariants.Create(outOfStock, productId, stock: 0));

        var empty = await client.PostAsync(
            "/api/cart/items",
            new { product_id = productId, variant_id = outOfStock, quantity = 1 },
            UserId);

        Assert.Equal(HttpStatusCode.Conflict, empty.StatusCode);
        Assert.Contains(
            "out of stock",
            (await client.ReadAsync<ProblemBody>(empty))!.Detail,
            StringComparison.OrdinalIgnoreCase);

        var scarce = Guid.NewGuid();
        factory.Catalog.Add(TestVariants.Create(scarce, productId, stock: 2));

        var tooMany = await client.PostAsync(
            "/api/cart/items",
            new { product_id = productId, variant_id = scarce, quantity = 3 },
            UserId);

        Assert.Equal(HttpStatusCode.Conflict, tooMany.StatusCode);
        Assert.Equal(
            "Only 2 units available",
            (await client.ReadAsync<ProblemBody>(tooMany))!.Detail);

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PostAsync(
                "/api/cart/items",
                new { product_id = productId, variant_id = scarce, quantity = 2 },
                UserId)).StatusCode);

        var overflow = await client.PostAsync(
            "/api/cart/items",
            new { product_id = productId, variant_id = scarce, quantity = 1 },
            UserId);

        Assert.Equal(HttpStatusCode.Conflict, overflow.StatusCode);
        Assert.Equal(
            "Only 2 units available",
            (await client.ReadAsync<ProblemBody>(overflow))!.Detail);

        var unknownVariant = await client.PostAsync(
            "/api/cart/items",
            new { product_id = productId, variant_id = Guid.NewGuid(), quantity = 1 },
            UserId);

        Assert.Equal(HttpStatusCode.NotFound, unknownVariant.StatusCode);
    }

    [Fact]
    public async Task Add_rejects_inactive_products_and_invalid_payloads()
    {
        using var factory = new CartApiFactory();
        var client = new CartTestClient(factory);

        var variantId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        factory.Catalog.Add(
            TestVariants.Create(variantId, productId, status: "draft"));

        var inactive = await client.PostAsync(
            "/api/cart/items",
            new { product_id = productId, variant_id = variantId, quantity = 1 },
            UserId);

        Assert.Equal(HttpStatusCode.Conflict, inactive.StatusCode);
        Assert.Equal(
            "Product is unavailable.",
            (await client.ReadAsync<ProblemBody>(inactive))!.Detail);

        Assert.Equal(
            HttpStatusCode.UnprocessableEntity,
            (await client.PostAsync(
                "/api/cart/items",
                new { product_id = productId, variant_id = variantId, quantity = 0 },
                UserId)).StatusCode);

        Assert.Equal(
            HttpStatusCode.UnprocessableEntity,
            (await client.PostAsync(
                "/api/cart/items",
                new
                {
                    product_id = productId,
                    variant_id = Guid.Empty,
                    quantity = 1
                },
                UserId)).StatusCode);
    }

    [Fact]
    public async Task View_flags_price_changes_and_unavailable_items()
    {
        using var factory = new CartApiFactory();
        var client = new CartTestClient(factory);
        var variantId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        factory.Catalog.Add(TestVariants.Create(variantId, productId, price: 100m, stock: 5));

        await client.PostAsync(
            "/api/cart/items",
            new { product_id = productId, variant_id = variantId, quantity = 1 },
            UserId);

        factory.Catalog.Update(variantId, price: 120m, stock: 0);

        var view = await client.ReadAsync<CartBody>(
            await client.GetAsync("/api/cart", UserId));

        var item = Assert.Single(view!.Items);
        Assert.Equal(120m, item.UnitPrice);
        Assert.Equal(100m, item.PriceSnapshot);
        Assert.Equal(120m, item.Subtotal);
        Assert.True(item.PriceChanged);
        Assert.False(item.Available);
        Assert.Equal(0, item.Stock);
        Assert.Equal(120m, view.Total);

        factory.Catalog.Remove(variantId);

        var removed = await client.ReadAsync<CartBody>(
            await client.GetAsync("/api/cart", UserId));

        var stale = Assert.Single(removed!.Items);
        Assert.False(stale.Available);
        Assert.Equal(0, stale.Stock);
        Assert.Equal(100m, stale.UnitPrice);
    }

    [Fact]
    public async Task Update_changes_quantity_and_zero_removes_with_validation()
    {
        using var factory = new CartApiFactory();
        var client = new CartTestClient(factory);
        var variantId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        factory.Catalog.Add(TestVariants.Create(variantId, productId, price: 50m, stock: 10));

        await client.PostAsync(
            "/api/cart/items",
            new { product_id = productId, variant_id = variantId, quantity = 1 },
            UserId);

        var updated = await client.PutAsync(
            $"/api/cart/items/{variantId}",
            new { quantity = 4 },
            UserId);

        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        var cart = (await client.ReadAsync<CartBody>(updated))!;
        Assert.Equal(4, Assert.Single(cart.Items).Quantity);
        Assert.Equal(200m, cart.Total);

        var overStock = await client.PutAsync(
            $"/api/cart/items/{variantId}",
            new { quantity = 11 },
            UserId);

        Assert.Equal(HttpStatusCode.Conflict, overStock.StatusCode);
        Assert.Equal(
            "Only 10 units available",
            (await client.ReadAsync<ProblemBody>(overStock))!.Detail);

        var missing = await client.PutAsync(
            $"/api/cart/items/{Guid.NewGuid()}",
            new { quantity = 1 },
            UserId);

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        var zero = await client.PutAsync(
            $"/api/cart/items/{variantId}",
            new { quantity = 0 },
            UserId);

        Assert.Equal(HttpStatusCode.OK, zero.StatusCode);

        var emptied = (await client.ReadAsync<CartBody>(zero))!;
        Assert.Empty(emptied.Items);
        Assert.Equal(0m, emptied.Total);
    }

    [Fact]
    public async Task Delete_removes_single_item_and_clears_cart()
    {
        using var factory = new CartApiFactory();
        var client = new CartTestClient(factory);
        var productId = Guid.NewGuid();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        factory.Catalog
            .Add(TestVariants.Create(first, productId, sku: "RUN-1"))
            .Add(TestVariants.Create(second, productId, sku: "RUN-2"));

        foreach (var variantId in new[] { first, second })
        {
            await client.PostAsync(
                "/api/cart/items",
                new { product_id = productId, variant_id = variantId, quantity = 1 },
                UserId);
        }

        var afterSingle = await client.DeleteAsync(
            $"/api/cart/items/{first}", UserId);

        var remaining = (await client.ReadAsync<CartBody>(afterSingle))!;
        Assert.Equal(second, Assert.Single(remaining.Items).VariantId);

        var afterClear = await client.DeleteAsync("/api/cart", UserId);

        Assert.Equal(HttpStatusCode.OK, afterClear.StatusCode);
        Assert.Empty((await client.ReadAsync<CartBody>(afterClear))!.Items);

        var empty = (await client.ReadAsync<CartBody>(
            await client.GetAsync("/api/cart", UserId)))!;

        Assert.Empty(empty.Items);
        Assert.Equal(0, empty.ItemCount);
        Assert.Equal(0m, empty.Total);
    }

    [Fact]
    public async Task Empty_cart_short_circuits_without_calling_the_catalog()
    {
        using var factory = new CartApiFactory();
        var client = new CartTestClient(factory);

        var response = await client.GetAsync("/api/cart", Guid.NewGuid());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var cart = (await client.ReadAsync<CartBody>(response))!;
        Assert.Empty(cart.Items);
        Assert.Equal(0, cart.ItemCount);
        Assert.Equal(0m, cart.Total);
        Assert.Equal(0, factory.Catalog.CallCount);
    }

    [Fact]
    public async Task Cart_endpoints_require_authentication()
    {
        using var factory = new CartApiFactory();
        var client = new CartTestClient(factory);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/cart")).StatusCode);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsync(
                "/api/cart/items",
                new { product_id = Guid.NewGuid(), variant_id = Guid.NewGuid(), quantity = 1 }))
                .StatusCode);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.DeleteAsync("/api/cart")).StatusCode);
    }

    [Fact]
    public async Task Product_service_outage_returns_503()
    {
        using var factory = new CartApiFactory();
        var client = new CartTestClient(factory);
        var variantId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        factory.Catalog.Add(TestVariants.Create(variantId, productId));

        await client.PostAsync(
            "/api/cart/items",
            new { product_id = productId, variant_id = variantId, quantity = 1 },
            UserId);

        factory.Catalog.Unavailable = true;

        var view = await client.GetAsync("/api/cart", UserId);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, view.StatusCode);

        var add = await client.PostAsync(
            "/api/cart/items",
            new { product_id = productId, variant_id = variantId, quantity = 1 },
            UserId);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, add.StatusCode);

        var update = await client.PutAsync(
            $"/api/cart/items/{variantId}",
            new { quantity = 2 },
            UserId);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, update.StatusCode);
    }

    [Fact]
    public async Task Internal_endpoint_returns_checkout_snapshot_and_requires_key()
    {
        using var factory = new CartApiFactory();
        var client = new CartTestClient(factory);
        var variantId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        factory.Catalog.Add(TestVariants.Create(variantId, productId, price: 75m));

        await client.PostAsync(
            "/api/cart/items",
            new { product_id = productId, variant_id = variantId, quantity = 2 },
            UserId);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.GetAsync($"/api/internal/carts/{UserId}")).StatusCode);

        var response = await client.GetAsync(
            $"/api/internal/carts/{UserId}",
            internalApiKey: CartTestClient.InternalApiKey);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var snapshot = (await client.ReadAsync<InternalCartBody>(response))!;
        Assert.Equal(UserId, snapshot.UserId);
        Assert.Equal(2, snapshot.ItemCount);
        Assert.Equal(150m, snapshot.Total);

        var item = Assert.Single(snapshot.Items);
        Assert.Equal(variantId, item.VariantId);
        Assert.Equal(2, item.Quantity);
        Assert.Equal(75m, item.UnitPrice);
    }

    [Fact]
    public async Task CartCleared_event_empties_the_redis_cart()
    {
        using var factory = new CartApiFactory();
        var client = new CartTestClient(factory);
        var variantId = Guid.NewGuid();
        var productId = Guid.NewGuid();

        factory.Catalog.Add(TestVariants.Create(variantId, productId));

        await client.PostAsync(
            "/api/cart/items",
            new { product_id = productId, variant_id = variantId, quantity = 1 },
            UserId);

        await factory.PublishAsync(
            new CartCleared(UserId, Guid.NewGuid(), DateTimeOffset.UtcNow));

        CartBody? cart = null;

        for (var attempt = 0; attempt < 100; attempt++)
        {
            cart = await client.ReadAsync<CartBody>(
                await client.GetAsync("/api/cart", UserId));

            if (cart!.Items.Count == 0)
            {
                break;
            }

            await Task.Delay(50);
        }

        Assert.Empty(cart!.Items);
    }
}
