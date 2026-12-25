using System.Net;
using ApiGateway.Tests.Infrastructure;
using Xunit;

namespace ApiGateway.Tests;

public sealed class GatewayRateLimitTests
{
    [Fact]
    public async Task Auth_routes_are_limited_per_ip_and_return_rate_headers()
    {
        using var factory = new GatewayApiFactory { AuthPerMinute = 2 };
        var client = new GatewayTestClient(factory);
        var content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");

        var first = await client.PostAsync("/api/auth/login", token: null, content);
        var second = await client.PostAsync("/api/auth/login", token: null, content);
        var third = await client.PostAsync("/api/auth/login", token: null, content);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);

        Assert.Equal("2", Header(third, "X-RateLimit-Limit"));
        Assert.Equal("0", Header(third, "X-RateLimit-Remaining"));
        Assert.Equal("auth", Header(third, "X-RateLimit-Tier"));
        Assert.False(string.IsNullOrWhiteSpace(Header(third, "X-RateLimit-Reset")));
        Assert.NotNull(Header(third, "Retry-After"));

        var problem = (await client.ReadAsync<ProblemBody>(third))!;

        Assert.Equal(429, problem.Status);
    }

    [Fact]
    public async Task Authenticated_users_have_a_one_hundred_per_minute_tier()
    {
        using var factory = new GatewayApiFactory { UserPerMinute = 2 };
        var client = new GatewayTestClient(factory);

        var first = await client.GetAsync("/api/orders", TestTokens.Customer);
        var third = await client.GetAsync("/api/orders", TestTokens.Customer);
        var rejected = await client.GetAsync("/api/orders", TestTokens.Customer);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, third.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal("user", Header(rejected, "X-RateLimit-Tier"));
        Assert.Equal("2", Header(rejected, "X-RateLimit-Limit"));
    }

    [Fact]
    public async Task Admins_get_the_five_hundred_per_minute_tier()
    {
        using var factory = new GatewayApiFactory { AdminPerMinute = 2 };
        var client = new GatewayTestClient(factory);

        var first = await client.GetAsync("/api/admin/users", TestTokens.Admin);
        var second = await client.GetAsync("/api/admin/orders", TestTokens.Admin);
        var rejected = await client.GetAsync("/api/admin/products", TestTokens.Admin);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal("admin", Header(rejected, "X-RateLimit-Tier"));
        Assert.Equal("2", Header(rejected, "X-RateLimit-Limit"));
    }

    [Fact]
    public async Task User_and_admin_budgets_are_independent()
    {
        using var factory = new GatewayApiFactory
        {
            UserPerMinute = 1,
            AdminPerMinute = 5
        };
        var client = new GatewayTestClient(factory);

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync("/api/orders", TestTokens.Customer)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync("/api/admin/users", TestTokens.Admin)).StatusCode);

        var customerAgain = await client.GetAsync("/api/orders", TestTokens.Customer);

        Assert.Equal(HttpStatusCode.TooManyRequests, customerAgain.StatusCode);
        Assert.Equal("user", Header(customerAgain, "X-RateLimit-Tier"));
    }

    [Fact]
    public async Task Public_routes_use_the_ip_budget()
    {
        using var factory = new GatewayApiFactory { PublicPerMinute = 1 };
        var client = new GatewayTestClient(factory);

        var first = await client.GetAsync("/api/products");
        var second = await client.GetAsync("/api/products");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Equal("public", Header(second, "X-RateLimit-Tier"));
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values)
            ? string.Join(",", values)
            : null;
}
