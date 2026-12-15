namespace ApiGateway.Configuration;

/// <summary>
/// Downstream service base addresses. Every value is an absolute http(s) URL;
/// the gateway appends <c>/health</c> when probing and forwards the original
/// path and query to the service root.
/// </summary>
public sealed class GatewayServicesOptions
{
    public const string SectionName = "Services";

    public string Auth { get; set; } = "http://auth-service:8080";

    public string User { get; set; } = "http://user-service:8080";

    public string Product { get; set; } = "http://product-service:8080";

    public string Cart { get; set; } = "http://cart-service:8080";

    public string Order { get; set; } = "http://order-service:8080";

    public string Payment { get; set; } = "http://payment-service:8080";

    public string Notification { get; set; } = "http://notification-service:8080";

    public string Search { get; set; } = "http://search-service:8080";

    public string Media { get; set; } = "http://media-service:8080";

    public string AddressFor(string service) => service switch
    {
        "auth" => Auth,
        "user" => User,
        "product" => Product,
        "cart" => Cart,
        "order" => Order,
        "payment" => Payment,
        "notification" => Notification,
        "search" => Search,
        "media" => Media,
        _ => throw new ArgumentOutOfRangeException(nameof(service), service, null)
    };

    public IReadOnlyList<(string Name, string Address)> All() =>
    [
        ("auth", Auth),
        ("user", User),
        ("product", Product),
        ("cart", Cart),
        ("order", Order),
        ("payment", Payment),
        ("notification", Notification),
        ("search", Search),
        ("media", Media)
    ];
}

/// <summary>
/// Sliding-window limits. Values map to the acceptance criteria: 30/min per IP
/// on auth routes, 100/min per authenticated user, and 500/min for admins.
/// </summary>
public sealed class GatewayRateLimitOptions
{
    public const string SectionName = "RateLimiting";

    public int AuthPerMinute { get; set; } = 30;

    public int UserPerMinute { get; set; } = 100;

    public int AdminPerMinute { get; set; } = 500;

    public int PublicPerMinute { get; set; } = 100;

    public int WindowSeconds { get; set; } = 60;
}

/// <summary>
/// Browser origins allowed to call the gateway. When empty, any origin is
/// accepted so local development and preview deployments keep working.
/// </summary>
public sealed class GatewayCorsOptions
{
    public const string SectionName = "Cors";

    public string[] AllowedOrigins { get; set; } = [];
}

/// <summary>
/// Name of the single CORS policy applied by the gateway.
/// </summary>
public static class GatewayCorsPolicy
{
    public const string Name = "gateway";
}
