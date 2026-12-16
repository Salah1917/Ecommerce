using System.Net;
using System.Text;
using ApiGateway.Tests.Infrastructure;
using Xunit;

namespace ApiGateway.Tests;

public sealed class GatewayCrossCuttingTests
{
    [Fact]
    public async Task Requests_get_a_correlation_id_that_is_forwarded()
    {
        using var factory = new GatewayApiFactory();
        var client = new GatewayTestClient(factory);

        var response = await client.GetAsync("/api/products");
        var responseId = Header(response, "X-Request-Id");
        var forwardedId = Header(factory.Forwarder.LastRequest, "X-Request-Id");

        Assert.False(string.IsNullOrWhiteSpace(responseId));
        Assert.Equal(responseId, forwardedId);
    }

    [Fact]
    public async Task Client_request_id_is_preserved()
    {
        using var factory = new GatewayApiFactory();
        var client = new GatewayTestClient(factory);

        var response = await client.GetAsync(
            "/api/products",
            configure: request => request.Headers.TryAddWithoutValidation(
                "X-Request-Id", "client-abc_123"));

        Assert.Equal("client-abc_123", Header(response, "X-Request-Id"));
        Assert.Equal(
            "client-abc_123",
            Header(factory.Forwarder.LastRequest, "X-Request-Id"));
    }

    [Fact]
    public async Task Identity_headers_from_clients_are_replaced_with_validated_claims()
    {
        using var factory = new GatewayApiFactory();
        var client = new GatewayTestClient(factory);

        await client.GetAsync(
            "/api/orders",
            TestTokens.Customer,
            request =>
            {
                request.Headers.TryAddWithoutValidation(
                    "X-User-Id", Guid.NewGuid().ToString());
                request.Headers.TryAddWithoutValidation("X-User-Role", "admin");
                request.Headers.TryAddWithoutValidation(
                    "X-Internal-Api-Key", "stolen-key");
            });

        var forwarded = factory.Forwarder.LastRequest;

        Assert.Equal(
            TestTokens.CustomerId.ToString(),
            Header(forwarded, "X-User-Id"));
        Assert.Equal("customer", Header(forwarded, "X-User-Role"));
        Assert.False(Header(forwarded, "X-Internal-Api-Key") is not null);
    }

    [Fact]
    public async Task Public_requests_cannot_smuggle_identity_headers_downstream()
    {
        using var factory = new GatewayApiFactory();
        var client = new GatewayTestClient(factory);

        await client.GetAsync(
            "/api/products",
            configure: request =>
            {
                request.Headers.TryAddWithoutValidation(
                    "X-User-Id", Guid.NewGuid().ToString());
                request.Headers.TryAddWithoutValidation("X-User-Role", "admin");
            });

        var forwarded = factory.Forwarder.LastRequest;

        Assert.Null(Header(forwarded, "X-User-Id"));
        Assert.Null(Header(forwarded, "X-User-Role"));
    }

    [Fact]
    public async Task Downstream_5xx_is_mapped_to_502()
    {
        using var factory = new GatewayApiFactory();

        factory.Forwarder.Responder = _ => new HttpResponseMessage(
            HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("downstream exploded", Encoding.UTF8, "text/plain")
        };

        var client = new GatewayTestClient(factory);
        var response = await client.GetAsync("/api/products");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("downstream-5xx", Header(response, "X-Gateway-Error"));
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Health_reports_aggregated_service_state()
    {
        using var factory = new GatewayApiFactory();
        var client = new GatewayTestClient(factory);

        var healthy = await client.GetAsync("/health");
        var healthyBody = (await client.ReadAsync<HealthBody>(healthy))!;

        Assert.Equal(HttpStatusCode.OK, healthy.StatusCode);
        Assert.Equal("ok", healthyBody.Gateway);
        Assert.Equal(9, healthyBody.Services.Count);
        Assert.All(healthyBody.Services.Values, status => Assert.Equal("ok", status));

        factory.Health.Services["search"] = "down";

        var degraded = await client.GetAsync("/health");
        var degradedBody = (await client.ReadAsync<HealthBody>(degraded))!;

        Assert.Equal(HttpStatusCode.OK, degraded.StatusCode);
        Assert.Equal("degraded", degradedBody.Gateway);
        Assert.Equal("down", degradedBody.Services["search"]);
    }

    [Fact]
    public async Task Ready_and_metrics_are_exposed()
    {
        using var factory = new GatewayApiFactory();
        var client = new GatewayTestClient(factory);

        var ready = await client.GetAsync("/ready");
        var metrics = await client.GetAsync("/metrics");
        var metricsBody = await metrics.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        Assert.Equal(HttpStatusCode.OK, metrics.StatusCode);
        Assert.Contains("http_requests_received_total", metricsBody);
    }

    [Fact]
    public async Task Cors_preflight_is_answered_by_the_gateway()
    {
        using var factory = new GatewayApiFactory();
        var client = new GatewayTestClient(factory);

        var response = await client.OptionsAsync(
            "/api/orders", "http://frontend.test");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(
            "http://frontend.test",
            Header(response, "Access-Control-Allow-Origin"));
        Assert.Empty(factory.Forwarder.Requests);
    }

    [Fact]
    public async Task Cors_headers_are_added_to_normal_requests()
    {
        using var factory = new GatewayApiFactory();
        var client = new GatewayTestClient(factory);

        var response = await client.GetAsync(
            "/api/products",
            configure: request => request.Headers.TryAddWithoutValidation(
                "Origin", "http://frontend.test"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "http://frontend.test",
            Header(response, "Access-Control-Allow-Origin"));
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values)
            ? string.Join(",", values)
            : null;

    private static string? Header(ForwardedRequest request, string name) =>
        request.Headers.TryGetValue(name, out var value) ? value : null;
}
