using Microsoft.AspNetCore.Diagnostics;

namespace MixxFit.Api.Infrastructure.Exceptions.Handlers;

public class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var traceId = httpContext.TraceIdentifier;
        var instance = httpContext.Request.Path;

        logger.LogError(exception, "An unhandled exception has occurred while executing the request. TraceID: {TraceId}, Instance: {Instance}",
            traceId, instance);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new Microsoft.AspNetCore.Mvc.ProblemDetails
            {
                Type = "urn:mixxfit-api:error:General.InternalServerError",
                Title = "Internal server error",
                Status = StatusCodes.Status500InternalServerError,
                Detail = "An unexpected error occurred while processing the request. Please try again later or contact support if the problem persists.",
                Instance = instance,
                Extensions = { ["errorCode"] = "General.InternalServerError" }
            }
        });
    }
}
