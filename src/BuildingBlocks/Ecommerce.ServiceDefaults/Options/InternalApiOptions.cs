namespace Ecommerce.ServiceDefaults.Options;

/// <summary>
/// Settings for the service-to-service API key that protects <c>/api/internal/*</c>.
/// Bind from the <c>InternalApi</c> configuration section.
/// </summary>
public sealed class InternalApiOptions
{
    public const string SectionName = "InternalApi";

    public string HeaderName { get; set; } = "X-Internal-Api-Key";

    public string Key { get; set; } = string.Empty;
}
