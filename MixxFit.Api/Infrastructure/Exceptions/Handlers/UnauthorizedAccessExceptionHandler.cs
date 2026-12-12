using Microsoft.AspNetCore.Diagnostics;

namespace MixxFit.Api.Infrastructure.Exceptions.Handlers;

public class UnauthorizedAccessExceptionHandler(
    ILogger<UnauthorizedAccessExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not UnauthorizedAccessException ex)
            return false;

        var userIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown IP";
        var traceId = httpContext.TraceIdentifier;

        logger.LogWarning(ex, "Unauthorized access attempt from IP: {UserIp}, TraceID: {TraceId}", userIp, traceId);

        httpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new Microsoft.AspNetCore.Mvc.ProblemDetails
            {
                Type = "urn:mixxfit-api:error:Auth.Unauthorized",
                Title = "Unauthorized",
                Status = StatusCodes.Status401Unauthorized,
                Detail = "User does not have access to the requested resource.",
                Instance = httpContext.Request.Path,
                Extensions = { ["errorCode"] = "Auth.Unauthorized" }
            }
        });
    }
}
