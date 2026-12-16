using System.Net;
using Ecommerce.Contracts.Enums;
using Ecommerce.Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderService.Api.Clients;
using OrderService.Api.Data;
using OrderService.Api.Entities;
using OrderService.Api.Services;
using OrderService.Tests.Infrastructure;
using Xunit;

namespace OrderService.Tests;

public sealed class OrderFlowTests
{
    private static readonly Guid CustomerId =
        Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private static readonly Guid OtherCustomerId =
        Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private static readonly Guid AdminId =
        Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid AddressId =
        Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    private static readonly Guid ProductId =
        Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    private static readonly Guid VariantId =
        Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    [Fact]
    public async Task Empty_cart_is_rejected()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);
        factory.Cart.SetLines();

        var response = await CheckoutAsync(client);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = (await client.ReadAsync<ProblemBody>(response))!;
        Assert.Equal("Cart is empty", problem.Detail);
        Assert.Equal(0, await CountOrdersAsync(factory));
        Assert.Empty(factory.Products.ReservedOrders);
    }

    [Fact]
    public async Task Invalid_coupon_is_rejected()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);

        var response = await client.PostAsync(
            "/api/orders",
            CheckoutPayload(coupon: "DOES-NOT-EXIST"),
            CustomerId);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);

        var problem = (await client.ReadAsync<ProblemBody>(response))!;
        Assert.Equal("Coupon invalid or expired", problem.Detail);
        Assert.Equal(0, await CountOrdersAsync(factory));
        Assert.Empty(factory.Products.ReservedOrders);
    }

    [Fact]
    public async Task Insufficient_stock_returns_conflict_payload()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);
        factory.Products.ReserveConflict =
        [
            new UnavailableItemSnapshot(VariantId, RequestedQuantity: 2, AvailableQuantity: 1)
        ];

        var response = await CheckoutAsync(client);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var conflict = (await client.ReadAsync<StockConflictBody>(response))!;

        Assert.Single(conflict.UnavailableItems);
        Assert.Equal(VariantId, conflict.UnavailableItems[0].VariantId);
        Assert.Equal(2, conflict.UnavailableItems[0].RequestedQuantity);
        Assert.Equal(1, conflict.UnavailableItems[0].AvailableQuantity);
        Assert.Equal(0, await CountOrdersAsync(factory));
    }

    [Fact]
    public async Task Checkout_creates_pending_order_and_clears_cart()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);

        var response = await CheckoutAsync(client);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = (await client.ReadAsync<CreateOrderBody>(response))!;

        Assert.NotEqual(Guid.Empty, created.OrderId);
        Assert.Equal("pending_payment", created.Status);
        Assert.Equal("pending", created.PaymentStatus);
        Assert.Equal("cs_integration", created.PaymentClientSecret);
        Assert.Equal(100m, created.Total);
        Assert.Single(factory.Products.ReservedOrders);
        Assert.Equal([(VariantId, 2)], factory.Products.LastReservedItems);

        var detail = await GetDetailAsync(client, created.OrderId);

        Assert.Equal("pending_payment", detail.Status);
        Assert.Equal(100m, detail.Subtotal);
        Assert.Equal(0m, detail.Discount);
        Assert.Equal(100m, detail.Total);
        Assert.Equal("Home", detail.Address.Label);
        Assert.Single(detail.Items);
        Assert.Equal(2, detail.Items[0].Quantity);
        Assert.Equal(50m, detail.Items[0].UnitPrice);
        Assert.Equal(100m, detail.Items[0].LineTotal);
        Assert.Equal("pending", detail.PaymentSummary.Status);

        var orderCreated = factory.Publisher.MessagesOf<OrderCreated>().ToList();
        Assert.Single(orderCreated);
        Assert.Equal(created.OrderId, orderCreated[0].OrderId);
        Assert.Single(orderCreated[0].Items);

        var cleared = factory.Publisher.MessagesOf<CartCleared>().ToList();
        Assert.Single(cleared);
        Assert.Equal(CustomerId, cleared[0].UserId);
        Assert.Equal(created.OrderId, cleared[0].OrderId);

        Assert.Empty(factory.Products.CommittedOrders);
    }

    [Fact]
    public async Task Coupon_discount_is_applied_to_total()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);

        var response = await client.PostAsync(
            "/api/orders",
            CheckoutPayload(coupon: "SAVE10"),
            CustomerId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = (await client.ReadAsync<CreateOrderBody>(response))!;

        Assert.Equal(90m, created.Total);

        var detail = await GetDetailAsync(client, created.OrderId);

        Assert.Equal(100m, detail.Subtotal);
        Assert.Equal(10m, detail.Discount);
        Assert.Equal(90m, detail.Total);
        Assert.Equal("SAVE10", detail.CouponCode);
    }

    [Fact]
    public async Task Free_order_is_paid_immediately_and_commits_stock()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);
        factory.Payments.Status = "free";
        factory.Payments.ClientSecret = null;

        var response = await CheckoutAsync(client);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = (await client.ReadAsync<CreateOrderBody>(response))!;

        Assert.Equal("paid", created.Status);
        Assert.Equal("free", created.PaymentStatus);
        Assert.Null(created.PaymentClientSecret);

        var detail = await GetDetailAsync(client, created.OrderId);

        Assert.Equal("paid", detail.Status);
        Assert.NotNull(detail.PaidAt);

        Assert.Contains(created.OrderId, factory.Products.CommittedOrders);
        Assert.Single(factory.Publisher.MessagesOf<OrderPaid>());
    }

    [Fact]
    public async Task Payment_service_failure_cancels_order_and_releases_stock()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);
        factory.Payments.Unavailable = true;

        var response = await CheckoutAsync(client);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);

        var order = await SingleOrderAsync(factory);

        Assert.Equal(OrderStatus.Cancelled, order.Status);

        Assert.Contains(order.Id, factory.Products.ReleasedOrders);
        Assert.Empty(factory.Products.CommittedOrders);

        var saga = await GetSagaAsync(factory, order.Id);

        Assert.Equal(OrderSagaStatus.Failed, saga.State);
        Assert.Equal("payment_service_unavailable", saga.FailureReason);
    }

    [Fact]
    public async Task Checkout_is_idempotent_for_the_same_key()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);

        var first = await client.PostAsync(
            "/api/orders",
            CheckoutPayload(),
            CustomerId,
            idempotencyKey: "checkout-key-1");

        var second = await client.PostAsync(
            "/api/orders",
            CheckoutPayload(),
            CustomerId,
            idempotencyKey: "checkout-key-1");

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var firstBody = (await client.ReadAsync<CreateOrderBody>(first))!;
        var secondBody = (await client.ReadAsync<CreateOrderBody>(second))!;

        Assert.Equal(firstBody.OrderId, secondBody.OrderId);
        Assert.Equal(1, await CountOrdersAsync(factory));
        Assert.Single(factory.Products.ReservedOrders);
    }

    [Fact]
    public async Task Reused_idempotency_key_with_different_request_is_rejected()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);

        await client.PostAsync(
            "/api/orders",
            CheckoutPayload(),
            CustomerId,
            idempotencyKey: "checkout-key-2");

        var response = await client.PostAsync(
            "/api/orders",
            CheckoutPayload(coupon: "SAVE10"),
            CustomerId,
            idempotencyKey: "checkout-key-2");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(1, await CountOrdersAsync(factory));
    }

    [Fact]
    public async Task Customers_cannot_read_another_users_order()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);

        var created = await CreateOrderAsync(factory, client);

        var forbidden = await client.GetAsync(
            $"/api/orders/{created.OrderId}", OtherCustomerId);

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var asAdmin = await client.GetAsync(
            $"/api/orders/{created.OrderId}", AdminId, "admin");

        Assert.Equal(HttpStatusCode.OK, asAdmin.StatusCode);

        var history = await client.GetAsync(
            "/api/orders", OtherCustomerId);

        var page = (await client.ReadAsync<PagedOrdersBody>(history))!;

        Assert.Equal(0, page.Total);
    }

    [Fact]
    public async Task Admin_list_filters_by_status_and_reports_revenue()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);

        var paid = await CreateOrderAsync(factory, client);
        await ConfirmPaidAsync(factory, paid.OrderId, 100m);

        factory.Cart.SetLines((VariantId, ProductId, 1, 50m));
        await CreateOrderAsync(factory, client);

        var paidOnly = await client.GetAsync(
            "/api/admin/orders?status=paid", AdminId, "admin");

        Assert.Equal(HttpStatusCode.OK, paidOnly.StatusCode);

        var paidPage = (await client.ReadAsync<PagedAdminOrdersBody>(paidOnly))!;

        Assert.Equal(1, paidPage.Total);
        Assert.Equal(100m, paidPage.TotalRevenue);
        Assert.Equal("paid", paidPage.Items[0].Status);

        var all = await client.GetAsync(
            "/api/admin/orders?per_page=1&page=2", AdminId, "admin");

        var allPage = (await client.ReadAsync<PagedAdminOrdersBody>(all))!;

        Assert.Equal(2, allPage.Total);
        Assert.Single(allPage.Items);
        Assert.Equal(100m, allPage.TotalRevenue);

        var future = Uri.EscapeDataString(
            DateTimeOffset.UtcNow.AddDays(1).ToString("O"));

        var empty = await client.GetAsync(
            $"/api/admin/orders?date_from={future}&user_id={CustomerId}",
            AdminId,
            "admin");

        var emptyPage = (await client.ReadAsync<PagedAdminOrdersBody>(empty))!;

        Assert.Equal(0, emptyPage.Total);
        Assert.Equal(0m, emptyPage.TotalRevenue);
    }

    [Fact]
    public async Task Shipping_requires_paid_status_and_tracking_number()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);

        var created = await CreateOrderAsync(factory, client);

        var tooEarly = await UpdateStatusAsync(
            client, created.OrderId, new { status = "shipped", tracking_number = "TRK-1" });

        Assert.Equal(HttpStatusCode.Conflict, tooEarly.StatusCode);

        await ConfirmPaidAsync(factory, created.OrderId, 100m);

        var missingTracking = await UpdateStatusAsync(
            client, created.OrderId, new { status = "shipped" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, missingTracking.StatusCode);

        var shipped = await UpdateStatusAsync(
            client,
            created.OrderId,
            new { status = "shipped", tracking_number = "TRK-1", carrier = "UPS" });

        Assert.Equal(HttpStatusCode.OK, shipped.StatusCode);

        var shippedBody = (await client.ReadAsync<OrderDetailBody>(shipped))!;

        Assert.Equal("shipped", shippedBody.Status);
        Assert.Equal("TRK-1", shippedBody.TrackingNumber);
        Assert.Equal("UPS", shippedBody.Carrier);
        Assert.Single(factory.Publisher.MessagesOf<OrderShipped>());

        var delivered = await UpdateStatusAsync(
            client, created.OrderId, new { status = "delivered" });

        Assert.Equal(HttpStatusCode.OK, delivered.StatusCode);

        var deliveredBody = (await client.ReadAsync<OrderDetailBody>(delivered))!;

        Assert.Equal("delivered", deliveredBody.Status);
        Assert.NotNull(deliveredBody.DeliveredAt);
        Assert.Single(factory.Publisher.MessagesOf<OrderDelivered>());

        var backwards = await UpdateStatusAsync(
            client, created.OrderId, new { status = "shipped", tracking_number = "TRK-2" });

        Assert.Equal(HttpStatusCode.Conflict, backwards.StatusCode);
    }

    [Fact]
    public async Task Cancelling_paid_order_restocks_and_refunds()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);

        var created = await CreateOrderAsync(factory, client);
        await ConfirmPaidAsync(factory, created.OrderId, 100m);

        var response = await UpdateStatusAsync(
            client,
            created.OrderId,
            new { status = "cancelled", reason = "customer_request" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var detail = (await client.ReadAsync<OrderDetailBody>(response))!;

        Assert.Equal("cancelled", detail.Status);
        Assert.Contains(created.OrderId, factory.Products.RestockedOrders);

        var refund = Assert.Single(factory.Payments.Refunds);
        Assert.Equal("pi_integration", refund.PaymentIntentId);
        Assert.Equal(100m, refund.Amount);

        var cancelled = Assert.Single(factory.Publisher.MessagesOf<OrderCancelled>());
        Assert.Contains("customer_request", cancelled.Reason);
    }

    [Fact]
    public async Task Cancelling_pending_order_releases_stock_without_refund()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);

        var created = await CreateOrderAsync(factory, client);

        var response = await UpdateStatusAsync(
            client, created.OrderId, new { status = "cancelled" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var detail = (await client.ReadAsync<OrderDetailBody>(response))!;

        Assert.Equal("cancelled", detail.Status);
        Assert.Contains(created.OrderId, factory.Products.ReleasedOrders);
        Assert.Empty(factory.Payments.Refunds);
        Assert.Single(factory.Publisher.MessagesOf<OrderCancelled>());
    }

    [Fact]
    public async Task Cancellation_outside_window_is_rejected()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);

        var created = await CreateOrderAsync(factory, client);
        await ConfirmPaidAsync(factory, created.OrderId, 100m);
        await SetPaidAtAsync(factory, created.OrderId, DateTimeOffset.UtcNow.AddDays(-40));

        var response = await UpdateStatusAsync(
            client, created.OrderId, new { status = "cancelled" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var problem = (await client.ReadAsync<ProblemBody>(response))!;

        Assert.Equal("Cancellation window has expired.", problem.Detail);
        Assert.Empty(factory.Products.RestockedOrders);
        Assert.Empty(factory.Payments.Refunds);
    }

    [Fact]
    public async Task Disputed_order_freezes_refunds()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);

        var created = await CreateOrderAsync(factory, client);
        await ConfirmPaidAsync(factory, created.OrderId, 100m);

        var disputed = await UpdateStatusAsync(
            client, created.OrderId, new { status = "disputed", reason = "chargeback" });

        Assert.Equal(HttpStatusCode.OK, disputed.StatusCode);

        var cancel = await UpdateStatusAsync(
            client, created.OrderId, new { status = "cancelled" });

        Assert.Equal(HttpStatusCode.Conflict, cancel.StatusCode);
        Assert.Empty(factory.Payments.Refunds);
    }

    [Fact]
    public async Task Payment_succeeded_commits_stock_and_marks_paid_once()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);

        var created = await CreateOrderAsync(factory, client);

        Assert.True(await ConfirmPaidAsync(factory, created.OrderId, 100m));
        Assert.False(await ConfirmPaidAsync(factory, created.OrderId, 100m));

        var detail = await GetDetailAsync(client, created.OrderId);

        Assert.Equal("paid", detail.Status);
        Assert.NotNull(detail.PaidAt);
        Assert.Contains(created.OrderId, factory.Products.CommittedOrders);
        Assert.Single(factory.Publisher.MessagesOf<OrderPaid>());
    }

    [Fact]
    public async Task Payment_failed_releases_stock_and_cancels()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);

        var created = await CreateOrderAsync(factory, client);

        using (var scope = factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<OrderManager>();

            var failed = await manager.FailPaymentAsync(
                new PaymentFailed(
                    Guid.NewGuid(),
                    created.OrderId,
                    "pi_integration",
                    "card_declined",
                    DateTimeOffset.UtcNow),
                CancellationToken.None);

            Assert.True(failed);
        }

        var detail = await GetDetailAsync(client, created.OrderId);

        Assert.Equal("cancelled", detail.Status);
        Assert.Contains(created.OrderId, factory.Products.ReleasedOrders);
        Assert.Single(factory.Publisher.MessagesOf<OrderCancelled>());

        var saga = await GetSagaAsync(factory, created.OrderId);

        Assert.Equal(OrderSagaStatus.Failed, saga.State);
    }

    [Fact]
    public async Task Expired_checkout_is_cancelled_by_sweeper()
    {
        using var factory = CreateFactory();
        var client = new OrderTestClient(factory);

        var created = await CreateOrderAsync(factory, client);
        await ExpireSagaAsync(factory, created.OrderId);

        using (var scope = factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<OrderManager>();

            var swept = await manager.SweepExpiredAsync(CancellationToken.None);

            Assert.Equal(1, swept);
        }

        var detail = await GetDetailAsync(client, created.OrderId);

        Assert.Equal("cancelled", detail.Status);
        Assert.Contains(created.OrderId, factory.Products.ReleasedOrders);
        Assert.Single(factory.Publisher.MessagesOf<OrderCancelled>());

        var saga = await GetSagaAsync(factory, created.OrderId);

        Assert.Equal(OrderSagaStatus.Expired, saga.State);
    }

    private static OrderApiFactory CreateFactory()
    {
        var factory = new OrderApiFactory();

        factory.Addresses.Add(
            CustomerId,
            new AddressSnapshot(
                AddressId,
                "Home",
                "1 Main Street",
                "Springfield",
                "IL",
                "62701",
                "US"));

        factory.Products.AddVariant(new VariantSnapshot(
            VariantId,
            ProductId,
            "Runner",
            "runner",
            "SKU-1",
            "M",
            "black",
            50m,
            100,
            "published",
            null));

        factory.Cart.SetLines((VariantId, ProductId, 2, 50m));

        return factory;
    }

    private static object CheckoutPayload(Guid? addressId = null, string? coupon = null) =>
        new
        {
            address_id = addressId ?? AddressId,
            payment_method_id = "pm_card_visa",
            coupon_code = coupon
        };

    private static Task<HttpResponseMessage> CheckoutAsync(OrderTestClient client) =>
        client.PostAsync("/api/orders", CheckoutPayload(), CustomerId);

    private static async Task<CreateOrderBody> CreateOrderAsync(
        OrderApiFactory factory,
        OrderTestClient client)
    {
        var response = await CheckoutAsync(client);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return (await client.ReadAsync<CreateOrderBody>(response))!;
    }

    private static async Task<OrderDetailBody> GetDetailAsync(
        OrderTestClient client,
        Guid orderId)
    {
        var response = await client.GetAsync($"/api/orders/{orderId}", CustomerId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await client.ReadAsync<OrderDetailBody>(response))!;
    }

    private static Task<HttpResponseMessage> UpdateStatusAsync(
        OrderTestClient client,
        Guid orderId,
        object body) =>
        client.PutAsync(
            $"/api/admin/orders/{orderId}/status", body, AdminId, "admin");

    private static async Task<bool> ConfirmPaidAsync(
        OrderApiFactory factory,
        Guid orderId,
        decimal amount)
    {
        using var scope = factory.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<OrderManager>();

        return await manager.ConfirmPaymentAsync(
            new PaymentSucceeded(
                Guid.NewGuid(),
                orderId,
                "pi_integration",
                amount,
                "USD",
                DateTimeOffset.UtcNow),
            CancellationToken.None);
    }

    private static async Task<int> CountOrdersAsync(OrderApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();

        return await db.Orders.CountAsync();
    }

    private static async Task<Order> SingleOrderAsync(OrderApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();

        return await db.Orders.SingleAsync();
    }

    private static async Task<OrderSagaState> GetSagaAsync(
        OrderApiFactory factory,
        Guid orderId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();

        return await db.SagaStates.SingleAsync(saga => saga.OrderId == orderId);
    }

    private static async Task SetPaidAtAsync(
        OrderApiFactory factory,
        Guid orderId,
        DateTimeOffset paidAt)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();

        var order = await db.Orders.SingleAsync(item => item.Id == orderId);
        order.PaidAt = paidAt;

        await db.SaveChangesAsync();
    }

    private static async Task ExpireSagaAsync(
        OrderApiFactory factory,
        Guid orderId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();

        var saga = await db.SagaStates.SingleAsync(item => item.OrderId == orderId);
        saga.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1);

        await db.SaveChangesAsync();
    }
}
