using System.Net;
using Ecommerce.Contracts.Enums;
using Ecommerce.Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProductService.Api.Data;
using ProductService.Api.Services;
using ProductService.Tests.Infrastructure;
using Xunit;

namespace ProductService.Tests;

public sealed class StockReservationTests
{
    [Fact]
    public async Task Reserve_decrements_stock_and_release_restores_it()
    {
        using var factory = new ProductApiFactory();
        var client = new ProductTestClient(factory);
        var product = await CreateProductAsync(client, stock: 5);
        var variantId = product.Variants[0].Id;
        var orderId = Guid.NewGuid();

        var response = await client.PostAsync(
            "/api/internal/products/stock/reserve",
            Reserve(orderId, variantId, 2),
            internalApiKey: ProductTestClient.InternalApiKey);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var reservation = (await client.ReadAsync<StockReservationBody>(response))!;
        Assert.Equal(orderId, reservation.OrderId);
        Assert.Equal("reserved", reservation.Status);

        Assert.Equal(3, await GetStockAsync(client, variantId));

        var released = await client.PostAsync(
            "/api/internal/products/stock/release",
            new
            {
                order_id = orderId,
                reservation_id = reservation.ReservationId,
                reason = "payment_failed"
            },
            internalApiKey: ProductTestClient.InternalApiKey);

        Assert.Equal(HttpStatusCode.OK, released.StatusCode);
        Assert.Equal(5, await GetStockAsync(client, variantId));

        var again = await client.PostAsync(
            "/api/internal/products/stock/release",
            new
            {
                order_id = orderId,
                reservation_id = reservation.ReservationId
            },
            internalApiKey: ProductTestClient.InternalApiKey);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(5, await GetStockAsync(client, variantId));
    }

    [Fact]
    public async Task Reserve_reports_unavailable_items_without_changing_stock()
    {
        using var factory = new ProductApiFactory();
        var client = new ProductTestClient(factory);
        var product = await CreateProductAsync(client, stock: 1);
        var variantId = product.Variants[0].Id;
        var orderId = Guid.NewGuid();

        var response = await client.PostAsync(
            "/api/internal/products/stock/reserve",
            Reserve(orderId, variantId, 3),
            internalApiKey: ProductTestClient.InternalApiKey);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var conflict = (await client.ReadAsync<StockConflictBody>(response))!;
        var unavailable = Assert.Single(conflict.UnavailableItems);

        Assert.Equal(variantId, unavailable.VariantId);
        Assert.Equal(3, unavailable.RequestedQuantity);
        Assert.Equal(1, unavailable.AvailableQuantity);
        Assert.Equal(1, await GetStockAsync(client, variantId));

        Assert.Single(
            factory.Publisher.MessagesOf<StockReservationFailed>(),
            message => message.OrderId == orderId);
    }

    [Fact]
    public async Task Commit_keeps_stock_and_prevents_release()
    {
        using var factory = new ProductApiFactory();
        var client = new ProductTestClient(factory);
        var product = await CreateProductAsync(client, stock: 5);
        var variantId = product.Variants[0].Id;
        var orderId = Guid.NewGuid();

        var reserved = await client.PostAsync(
            "/api/internal/products/stock/reserve",
            Reserve(orderId, variantId, 2),
            internalApiKey: ProductTestClient.InternalApiKey);

        var reservation = (await client.ReadAsync<StockReservationBody>(reserved))!;

        var committed = await client.PostAsync(
            "/api/internal/products/stock/commit",
            new
            {
                order_id = orderId,
                reservation_id = reservation.ReservationId
            },
            internalApiKey: ProductTestClient.InternalApiKey);

        Assert.Equal(HttpStatusCode.OK, committed.StatusCode);

        var body = (await client.ReadAsync<StockReservationBody>(committed))!;
        Assert.Equal("committed", body.Status);
        Assert.Equal(3, await GetStockAsync(client, variantId));

        var release = await client.PostAsync(
            "/api/internal/products/stock/release",
            new
            {
                order_id = orderId,
                reservation_id = reservation.ReservationId
            },
            internalApiKey: ProductTestClient.InternalApiKey);

        Assert.Equal(HttpStatusCode.Conflict, release.StatusCode);
        Assert.Equal(3, await GetStockAsync(client, variantId));
    }

    [Fact]
    public async Task Internal_endpoints_require_the_api_key()
    {
        using var factory = new ProductApiFactory();
        var client = new ProductTestClient(factory);
        var product = await CreateProductAsync(client, stock: 5);
        var variantId = product.Variants[0].Id;

        var reserve = Reserve(Guid.NewGuid(), variantId, 1);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsync(
                "/api/internal/products/stock/reserve", reserve)).StatusCode);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsync(
                "/api/internal/products/stock/reserve",
                reserve,
                internalApiKey: "wrong-key")).StatusCode);

        var lookupUrl = $"/api/internal/products/variants?ids={variantId}";

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.GetAsync(lookupUrl)).StatusCode);

        var found = await client.ReadAsync<List<VariantLookupBody>>(
            await client.GetAsync(
                lookupUrl,
                internalApiKey: ProductTestClient.InternalApiKey));

        var variant = Assert.Single(found!);
        Assert.Equal(variantId, variant.VariantId);
        Assert.Equal("runner", variant.ProductSlug);
        Assert.Equal("active", variant.ProductStatus);
        Assert.Equal(5, variant.Stock);
    }

    [Fact]
    public async Task Restock_returns_committed_stock_once()
    {
        using var factory = new ProductApiFactory();
        var client = new ProductTestClient(factory);
        var product = await CreateProductAsync(client, stock: 5);
        var variantId = product.Variants[0].Id;
        var orderId = Guid.NewGuid();

        var reserved = await client.PostAsync(
            "/api/internal/products/stock/reserve",
            Reserve(orderId, variantId, 2),
            internalApiKey: ProductTestClient.InternalApiKey);

        var reservation = (await client.ReadAsync<StockReservationBody>(reserved))!;

        var tooEarly = await client.PostAsync(
            "/api/internal/products/stock/restock",
            new
            {
                order_id = orderId,
                reservation_id = reservation.ReservationId
            },
            internalApiKey: ProductTestClient.InternalApiKey);

        Assert.Equal(HttpStatusCode.Conflict, tooEarly.StatusCode);

        await client.PostAsync(
            "/api/internal/products/stock/commit",
            new
            {
                order_id = orderId,
                reservation_id = reservation.ReservationId
            },
            internalApiKey: ProductTestClient.InternalApiKey);

        Assert.Equal(3, await GetStockAsync(client, variantId));

        var restocked = await client.PostAsync(
            "/api/internal/products/stock/restock",
            new
            {
                order_id = orderId,
                reservation_id = reservation.ReservationId
            },
            internalApiKey: ProductTestClient.InternalApiKey);

        Assert.Equal(HttpStatusCode.OK, restocked.StatusCode);
        Assert.Equal(5, await GetStockAsync(client, variantId));

        var again = await client.PostAsync(
            "/api/internal/products/stock/restock",
            new
            {
                order_id = orderId,
                reservation_id = reservation.ReservationId
            },
            internalApiKey: ProductTestClient.InternalApiKey);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(5, await GetStockAsync(client, variantId));
    }

    [Fact]
    public async Task Sweep_expires_abandoned_reservations_and_restores_stock()
    {
        using var factory = new ProductApiFactory();
        var client = new ProductTestClient(factory);
        var product = await CreateProductAsync(client, stock: 4);
        var variantId = product.Variants[0].Id;
        var orderId = Guid.NewGuid();

        var reserved = await client.PostAsync(
            "/api/internal/products/stock/reserve",
            Reserve(orderId, variantId, 3),
            internalApiKey: ProductTestClient.InternalApiKey);

        var reservation = (await client.ReadAsync<StockReservationBody>(reserved))!;
        Assert.Equal(1, await GetStockAsync(client, variantId));

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ProductDbContext>();
            var stored = await db.StockReservations.SingleAsync(
                item => item.Id == reservation.ReservationId);

            stored.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        using (var sweepScope = factory.Services.CreateScope())
        {
            var stock = sweepScope.ServiceProvider.GetRequiredService<StockManager>();
            var expired = await stock.SweepExpiredAsync(CancellationToken.None);
            Assert.Equal(1, expired);
        }

        Assert.Equal(4, await GetStockAsync(client, variantId));

        using var verifyScope = factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<ProductDbContext>();
        var swept = await verifyDb.StockReservations.SingleAsync(
            item => item.Id == reservation.ReservationId);

        Assert.Equal(StockReservationStatus.Expired, swept.Status);
    }

    [Fact]
    public async Task Reserve_validates_order_and_items()
    {
        using var factory = new ProductApiFactory();
        var client = new ProductTestClient(factory);

        Assert.Equal(
            HttpStatusCode.UnprocessableEntity,
            (await client.PostAsync(
                "/api/internal/products/stock/reserve",
                new { order_id = Guid.NewGuid(), items = Array.Empty<object>() },
                internalApiKey: ProductTestClient.InternalApiKey)).StatusCode);

        Assert.Equal(
            HttpStatusCode.UnprocessableEntity,
            (await client.PostAsync(
                "/api/internal/products/stock/reserve",
                new
                {
                    order_id = Guid.Empty,
                    items = new[] { new { variant_id = Guid.NewGuid(), quantity = 1 } }
                },
                internalApiKey: ProductTestClient.InternalApiKey)).StatusCode);
    }

    private static object Reserve(Guid orderId, Guid variantId, int quantity) => new
    {
        order_id = orderId,
        items = new[] { new { variant_id = variantId, quantity } }
    };

    private static async Task<ProductDetailBody> CreateProductAsync(
        ProductTestClient client,
        int stock)
    {
        var category = await ProductTestData.CreateCategoryAsync(client, "Shoes");

        return await ProductTestData.CreateProductAsync(
            client, category.Id, "Runner", 100m, stock, sku: "RUN-1");
    }

    private static async Task<int> GetStockAsync(
        ProductTestClient client,
        Guid variantId)
    {
        var found = await client.ReadAsync<List<VariantLookupBody>>(
            await client.GetAsync(
                $"/api/internal/products/variants?ids={variantId}",
                internalApiKey: ProductTestClient.InternalApiKey));

        return Assert.Single(found!).Stock;
    }
}
