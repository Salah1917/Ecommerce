using ApiGateway.Configuration;
using Yarp.ReverseProxy.Configuration;

namespace ApiGateway.Proxy;

/// <summary>
/// Declarative route table. Keeping it in code (instead of JSON) makes route
/// precedence and the public/protected split explicit and testable.
/// </summary>
public static class GatewayRouteTable
{
    public const string AuthenticatedPolicy = "authenticated";

    public const string AdminPolicy = "admin";

    public static (RouteConfig[] Routes, ClusterConfig[] Clusters) Build(
        GatewayServicesOptions services)
    {
        var clusters = services
            .All()
            .Select(service => new ClusterConfig
            {
                ClusterId = service.Name,
                Destinations = new Dictionary<string, DestinationConfig>(StringComparer.Ordinal)
                {
                    ["primary"] = new() { Address = Normalize(service.Address) }
                }
            })
            .ToArray();

        var routes = new[]
        {
            Route("auth", "auth", "/api/auth/{**catch-all}"),
            Route(
                "notification-settings",
                "notification",
                "/api/users/me/notification-settings",
                AuthenticatedPolicy,
                order: -10),
            Route("users", "user", "/api/users/{**catch-all}", AuthenticatedPolicy),
            Route("products", "product", "/api/products/{**catch-all}"),
            Route("categories", "product", "/api/categories/{**catch-all}"),
            Route("cart", "cart", "/api/cart/{**catch-all}", AuthenticatedPolicy),
            Route("orders", "order", "/api/orders/{**catch-all}", AuthenticatedPolicy),
            Route(
                "payments-webhook",
                "payment",
                "/api/payments/webhook",
                methods: ["POST"]),
            Route("search", "search", "/api/search/{**catch-all}"),
            Route("media", "media", "/api/media/{**catch-all}"),
            Route(
                "admin-users",
                "user",
                "/api/admin/users/{**catch-all}",
                AdminPolicy,
                order: -5),
            Route(
                "admin-orders",
                "order",
                "/api/admin/orders/{**catch-all}",
                AdminPolicy,
                order: -5),
            Route(
                "admin-products",
                "product",
                "/api/admin/products/{**catch-all}",
                AdminPolicy,
                order: -5),
            Route(
                "admin-categories",
                "product",
                "/api/admin/categories/{**catch-all}",
                AdminPolicy,
                order: -5),
            Route(
                "admin-search",
                "search",
                "/api/admin/search/{**catch-all}",
                AdminPolicy,
                order: -5)
        };

        return (routes, clusters);
    }

    private static RouteConfig Route(
        string id,
        string cluster,
        string path,
        string? policy = null,
        int order = 0,
        string[]? methods = null) =>
        new()
        {
            RouteId = id,
            ClusterId = cluster,
            Order = order,
            AuthorizationPolicy = policy,
            Match = new RouteMatch
            {
                Path = path,
                Methods = methods
            }
        };

    private static string Normalize(string address) =>
        string.IsNullOrWhiteSpace(address)
            ? throw new InvalidOperationException(
                "Every downstream service must have an address.")
            : address.TrimEnd('/');
}
