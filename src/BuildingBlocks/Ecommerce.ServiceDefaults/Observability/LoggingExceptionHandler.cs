using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Ecommerce.ServiceDefaults.Observability;

/// <summary>
/// Logs unhandled exceptions once (method/path only, never the query string
/// or body) and maps them to a <c>ProblemDetails</c> 500 response through
/// the shared <see cref="IProblemDetailsService"/>, so the service/trace
/// extensions from <c>CustomizeProblemDetails</c> are included. Exception
/// details are never exposed to the client.
/// </summary>
public sealed class LoggingExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetails;
    private readonly ILogger<LoggingExceptionHandler> _logger;

    public LoggingExceptionHandler(
        IProblemDetailsService problemDetails,
        ILogger<LoggingExceptionHandler> logger)
    {
        _problemDetails = problemDetails;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext context,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // A client disconnect surfaces as OperationCanceledException tied to
        // the request token; there is nobody left to answer, so let the
        // hosting layer abort instead of logging a spurious server error.
        if (exception is OperationCanceledException &&
            context.RequestAborted.IsCancellationRequested)
        {
            return false;
        }

        _logger.LogError(
            exception,
            "Unhandled exception while handling {Method} {Path}",
            context.Request.Method,
            context.Request.Path.Value);

        var requestId = CorrelationId.Get(context) ?? context.TraceIdentifier;

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
            Type = "https://tools.ietf.org/html/rfc9110#section-15.6.1",
            Extensions =
            {
                ["request_id"] = requestId,
                ["trace_id"] = requestId
            }
        };

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;

        await _problemDetails.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = problem
        });

        return true;
    }
}
