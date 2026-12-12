using Microsoft.AspNetCore.Diagnostics;

namespace MixxFit.Api.Infrastructure.Exceptions.Handlers;

public class SecurityDbUpdateExceptionHandler(
    ILogger<SecurityDbUpdateExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not SecurityDbUpdateException ex)
            return false;

        var userIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown IP";
        var traceId = httpContext.TraceIdentifier;

        logger.LogCritical(exception,
            "SecurityDbUpdateException occurred - Manual intervention required. TraceID: {TraceId}, User IP: {UserIp}, User ID: {UserId}",
            traceId, userIp, ex.UserId);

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
                Detail = "An unexpected error occurred while processing your request. Please try again later.",
                Instance = httpContext.Request.Path,
                Extensions = { ["errorCode"] = "General.InternalServerError" }
            }
        });
    }
}
