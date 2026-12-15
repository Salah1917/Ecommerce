namespace Ecommerce.ServiceDefaults.Security;

/// <summary>
/// Authentication scheme, policy, and claim names used to protect internal
/// service-to-service endpoints with <c>X-Internal-Api-Key</c>.
/// </summary>
public static class InternalApiKeyDefaults
{
    public const string Scheme = "InternalApiKey";

    public const string Policy = "InternalService";

    public const string ClaimType = "internal_service";
}
