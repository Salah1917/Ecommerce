using System.Net;
using ApiGateway.Tests.Infrastructure;
using Xunit;

namespace ApiGateway.Tests;

public sealed class GatewayRoutingTests
{
    [Fact]
    public async Task Notification_settings_is_routed_to_the_notification_service()
    {
        using var factory = new GatewayApiFactory();
        var client = new GatewayTestClient(factory);

        var response = await client.GetAsync(
            "/api/users/me/notification-settings", TestTokens.Customer);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var forwarded = Assert.Single(factory.Forwarder.Requests);

        Assert.Equal("notification-service", forwarded.Destination);
        Assert.Equal(
            "/api/users/me/notification-settings",
            forwarded.PathAndQuery);
    }

    [Fact]
    public async Task Other_user_routes_still_go_to_the_user_service()
    {
        using var factory = new GatewayApiFactory();
        var client = new GatewayTestClient(factory);

        var response = await client.GetAsync(
            "/api/users/me", TestTokens.Customer);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.Equal(
            "user-service",
            Assert.Single(factory.Forwarder.Requests).Destination);
    }

    [Theory]
    [InlineData("GET", "/api/admin/users", "user-service")]
    [InlineData("GET", "/api/admin/orders", "order-service")]
    [InlineData("GET", "/api/admin/products", "product-service")]
    [InlineData("GET", "/api/admin/categories", "product-service")]
    [InlineData("POST", "/api/admin/search/reindex", "search-service")]
    public async Task Admin_routes_are_fanned_out_to_the_owning_service(
        string method,
        string path,
        string expectedDestination)
    {
        using var factory = new GatewayApiFactory();
        var client = new GatewayTestClient(factory);

        var response = method == "POST"
            ? await client.PostAsync(path, TestTokens.Admin)
            : await client.GetAsync(path, TestTokens.Admin);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var forwarded = Assert.Single(factory.Forwarder.Requests);

        Assert.Equal(expectedDestination, forwarded.Destination);
        Assert.Equal(path, forwarded.PathAndQuery);
    }

    [Theory]
    [InlineData("/api/internal/users")]
    [InlineData("/api/internal/products")]
    [InlineData("/api/internal/carts")]
    [InlineData("/api/internal/auth")]
    public async Task Internal_routes_are_not_exposed(string path)
    {
        using var factory = new GatewayApiFactory();
        var client = new GatewayTestClient(factory);

        var response = await client.GetAsync(path, TestTokens.Admin);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(factory.Forwarder.Requests);
    }

    [Theory]
    [InlineData("/api/payments/initiate")]
    [InlineData("/api/payments/refund")]
    public async Task Payment_management_endpoints_are_not_exposed(string path)
    {
        using var factory = new GatewayApiFactory();
        var client = new GatewayTestClient(factory);

        var response = await client.PostAsync(
            path,
            TestTokens.Admin,
            new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(factory.Forwarder.Requests);
    }

    [Fact]
    public async Task Payment_webhook_is_public()
    {
        using var factory = new GatewayApiFactory();
        var client = new GatewayTestClient(factory);

        var response = await client.PostAsync(
            "/api/payments/webhook",
            token: null,
            new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var forwarded = Assert.Single(factory.Forwarder.Requests);

        Assert.Equal("payment-service", forwarded.Destination);
        Assert.Equal("/api/payments/webhook", forwarded.PathAndQuery);
    }

    [Fact]
    public async Task Protected_routes_reject_missing_and_invalid_tokens()
    {
        using var factory = new GatewayApiFactory();
        var client = new GatewayTestClient(factory);

        var anonymous = await client.GetAsync("/api/orders");
        var forged = await client.GetAsync("/api/orders", "not-a-token");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, forged.StatusCode);
        Assert.Empty(factory.Forwarder.Requests);
    }

    [Fact]
    public async Task Admin_routes_reject_customers()
    {
        using var factory = new GatewayApiFactory();
        var client = new GatewayTestClient(factory);

        var response = await client.GetAsync("/api/admin/users", TestTokens.Customer);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(factory.Forwarder.Requests);
    }

    [Theory]
    [InlineData("/api/products")]
    [InlineData("/api/categories")]
    [InlineData("/api/search")]
    [InlineData("/api/media/products/2026/12/pic.png")]
    public async Task Public_routes_do_not_require_a_token(string path)
    {
        using var factory = new GatewayApiFactory();
        var client = new GatewayTestClient(factory);

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(factory.Forwarder.Requests);
    }
}
