using Ecommerce.ServiceDefaults.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Ecommerce.ServiceDefaults.Extensions;

/// <summary>
/// Health-check registrations shared by every service. Checks tagged <c>live</c>
/// back <c>/health</c>; checks tagged <c>ready</c> back <c>/ready</c>.
/// </summary>
public static class HealthCheckExtensions
{
    public static IHealthChecksBuilder AddEcommerceRedisHealthCheck(
        this IHealthChecksBuilder builder)
    {
        return builder.AddCheck<RedisHealthCheck>("redis", tags: ["ready"]);
    }
}
