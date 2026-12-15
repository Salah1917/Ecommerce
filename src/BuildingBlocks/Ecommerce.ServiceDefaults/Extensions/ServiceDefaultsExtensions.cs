using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Prometheus;

namespace Ecommerce.ServiceDefaults.Extensions;

/// <summary>
/// Shared web-host conventions: snake_case JSON, ProblemDetails/422 validation,
/// health endpoints, and Prometheus metrics.
/// </summary>
public static class ServiceDefaultsExtensions
{
    public static IHostApplicationBuilder AddEcommerceServiceDefaults(
        this IHostApplicationBuilder builder,
        string serviceName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = context =>
            {
                context.ProblemDetails.Extensions["service"] = serviceName;
                context.ProblemDetails.Extensions["trace_id"] = context.HttpContext.TraceIdentifier;
            };
        });

        builder.Services
            .AddControllers()
            .AddJsonOptions(options =>
            {
                var json = options.JsonSerializerOptions;
                json.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
                json.DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower;
                json.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
                json.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower));
            });

        builder.Services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                var problem = new ValidationProblemDetails(context.ModelState)
                {
                    Status = StatusCodes.Status422UnprocessableEntity,
                    Title = "Validation failed",
                    Type = "https://tools.ietf.org/html/rfc4918#section-11.2"
                };
                problem.Extensions["service"] = serviceName;
                problem.Extensions["trace_id"] = context.HttpContext.TraceIdentifier;

                return new ObjectResult(problem)
                {
                    StatusCode = StatusCodes.Status422UnprocessableEntity,
                    ContentTypes = { "application/problem+json" }
                };
            };
        });

        builder.Services
            .AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live", "ready"]);

        return builder;
    }

    /// <summary>
    /// Adds exception-to-ProblemDetails handling and Prometheus HTTP metrics.
    /// Call after <c>Build()</c> and before mapping endpoints.
    /// </summary>
    public static WebApplication UseEcommerceObservability(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseHttpMetrics();

        return app;
    }

    /// <summary>
    /// Maps the shared <c>/health</c>, <c>/ready</c>, and <c>/metrics</c> endpoints.
    /// </summary>
    public static WebApplication MapEcommerceServiceEndpoints(this WebApplication app)
    {
        app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains("live")
        });

        app.MapHealthChecks("/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains("ready")
        });

        app.MapMetrics("/metrics");

        return app;
    }
}
