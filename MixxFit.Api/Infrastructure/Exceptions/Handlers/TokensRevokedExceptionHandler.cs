using Microsoft.AspNetCore.Diagnostics;
using MixxFit.Api.Common.Interfaces;

namespace MixxFit.Api.Infrastructure.Exceptions.Handlers;

public class TokensRevokedExceptionHandler(
    ILogger<TokensRevokedExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not TokensRevokedException ex)
            return false;

        var userIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown IP";
        var traceId = httpContext.TraceIdentifier;

        logger.LogWarning("Security breach detected! All user's sessions have been revoked. User ID: {UserId}, User IP: {UserIp}, TraceID: {TraceId}",
            ex.UserId, userIp, traceId);

        httpContext.RequestServices.GetRequiredService<ICookieProvider>().RemoveAuthCookies();

        httpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new Microsoft.AspNetCore.Mvc.ProblemDetails
            {
                Type = "urn:mixxfit-api:error:Auth.SecurityBreach",
                Title = "Possible security breach",
                Status = StatusCodes.Status401Unauthorized,
                Detail = "All client sessions have been revoked due to possible security breach.",
                Instance = httpContext.Request.Path,
                Extensions = { ["errorCode"] = "Auth.SecurityBreach" }
            }
        });
    }
}
