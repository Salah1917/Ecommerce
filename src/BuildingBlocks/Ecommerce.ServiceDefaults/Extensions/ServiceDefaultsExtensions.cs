using System.Text.Json;
using System.Text.Json.Serialization;
using Ecommerce.ServiceDefaults.Observability;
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
        builder.Services.AddTransient<CorrelationIdHandler>();
        builder.Services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = context =>
            {
                var requestId = CorrelationId.Get(context.HttpContext)
                    ?? context.HttpContext.TraceIdentifier;

                context.ProblemDetails.Extensions["service"] = serviceName;
                context.ProblemDetails.Extensions["request_id"] = requestId;
                context.ProblemDetails.Extensions["trace_id"] = requestId;
            };
        });

        // Maps unhandled exceptions to ProblemDetails and logs them once;
        // consumed by UseExceptionHandler() in UseEcommerceObservability.
        builder.Services.AddExceptionHandler<LoggingExceptionHandler>();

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
                var requestId = CorrelationId.Get(context.HttpContext)
                    ?? context.HttpContext.TraceIdentifier;

                problem.Extensions["service"] = serviceName;
                problem.Extensions["request_id"] = requestId;
                problem.Extensions["trace_id"] = requestId;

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
    /// Adds correlation-id/request logging, exception-to-ProblemDetails
    /// handling, and Prometheus HTTP metrics. The logging middleware runs
    /// outermost so its scope (and the response <c>X-Request-Id</c> header)
    /// covers exception handling. Call after <c>Build()</c> and before
    /// mapping endpoints.
    /// </summary>
    public static WebApplication UseEcommerceObservability(this WebApplication app)
    {
        app.UseMiddleware<RequestLoggingMiddleware>();
        app.UseExceptionHandler();
        app.UseHttpMetrics();

        return app;
    }

    /// <summary>
    /// Propagates the ambient <c>X-Request-Id</c> correlation id to the
    /// downstream service called by this HTTP client. Chain onto any
    /// <c>AddHttpClient(...)</c> registration.
    /// </summary>
    public static IHttpClientBuilder AddCorrelationIdPropagation(
        this IHttpClientBuilder builder) =>
        builder.AddHttpMessageHandler<CorrelationIdHandler>();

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
