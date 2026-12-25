using ApiGateway.Configuration;
using ApiGateway.Proxy;
using Xunit;

namespace ApiGateway.Tests;

public sealed class GatewayRouteTableTests
{
    private static readonly Lazy<(Yarp.ReverseProxy.Configuration.RouteConfig[] Routes, Yarp.ReverseProxy.Configuration.ClusterConfig[] Clusters)> Table =
        new(() => GatewayRouteTable.Build(new GatewayServicesOptions()));

    [Fact]
    public void Notification_settings_route_precedes_the_generic_users_route()
    {
        var notification = Assert.Single(
            Table.Value.Routes,
            route => route.RouteId == "notification-settings");
        var users = Assert.Single(
            Table.Value.Routes,
            route => route.RouteId == "users");

        Assert.Equal("notification", notification.ClusterId);
        Assert.Equal("user", users.ClusterId);
        Assert.True(notification.Order < users.Order);
        Assert.Equal(GatewayRouteTable.AuthenticatedPolicy, notification.AuthorizationPolicy);
    }

    [Theory]
    [InlineData("admin-users", "user")]
    [InlineData("admin-orders", "order")]
    [InlineData("admin-products", "product")]
    [InlineData("admin-categories", "product")]
    [InlineData("admin-search", "search")]
    public void Admin_routes_fan_out_to_the_owning_service(
        string routeId,
        string expectedCluster)
    {
        var route = Assert.Single(
            Table.Value.Routes,
            candidate => candidate.RouteId == routeId);

        Assert.Equal(expectedCluster, route.ClusterId);
        Assert.Equal(GatewayRouteTable.AdminPolicy, route.AuthorizationPolicy);
    }

    [Theory]
    [InlineData("/api/internal/users")]
    [InlineData("/api/internal/products")]
    [InlineData("/api/internal/carts")]
    [InlineData("/api/internal/auth")]
    [InlineData("/api/payments/initiate")]
    [InlineData("/api/payments/refund")]
    public void Internal_and_payment_management_paths_have_no_route(string path)
    {
        Assert.DoesNotContain(
            Table.Value.Routes,
            route => route.Match.Path == path ||
                     route.Match.Path == $"{path}/{{**catch-all}}");
    }

    [Fact]
    public void Payment_webhook_is_the_only_public_payment_route()
    {
        var webhook = Assert.Single(
            Table.Value.Routes,
            route => route.Match.Path!.StartsWith("/api/payments", StringComparison.Ordinal));

        Assert.Equal("payments-webhook", webhook.RouteId);
        Assert.Equal("payment", webhook.ClusterId);
        Assert.Null(webhook.AuthorizationPolicy);
        Assert.Equal(["POST"], webhook.Match.Methods);
    }

    [Theory]
    [InlineData("/api/auth", "auth")]
    [InlineData("/api/products", "product")]
    [InlineData("/api/categories", "product")]
    [InlineData("/api/search", "search")]
    [InlineData("/api/media", "media")]
    public void Public_routes_do_not_require_a_token(string path, string cluster)
    {
        var route = Assert.Single(
            Table.Value.Routes,
            candidate => candidate.Match.Path == $"{path}/{{**catch-all}}");

        Assert.Equal(cluster, route.ClusterId);
        Assert.Null(route.AuthorizationPolicy);
    }

    [Fact]
    public void Clusters_point_at_all_nine_downstream_services()
    {
        Assert.Equal(9, Table.Value.Clusters.Length);
        Assert.All(
            Table.Value.Clusters,
            cluster => Assert.Single(cluster.Destinations!));
    }
}
