using Microsoft.AspNetCore.Diagnostics;

namespace MixxFit.Api.Infrastructure.Exceptions.Handlers;

public class RefreshTokenReuseExceptionHandler(
    ILogger<RefreshTokenReuseExceptionHandler> logger,
    IProblemDetailsService problemDetailsService,
    IConfiguration configuration) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not RefreshTokenReuseException ex)
            return false;

        var userIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown IP";
        var traceId = httpContext.TraceIdentifier;

        logger.LogWarning(
            "Security breach detected! Rotated refresh token reused, all user's sessions have been revoked. User ID: {UserId}, Session ID: {SessionId}, User IP: {UserIp}, TraceID: {TraceId}",
            ex.UserId, ex.SessionId, userIp, traceId);

        // TODO: replace with ICookieProvider.RemoveAuthCookies() once it exists in MixxFit
        var deleteOptions = new CookieOptions
        {
            Path = "/",
            Domain = configuration["CookieConfig:Domain"],
            Secure = true,
            SameSite = SameSiteMode.Lax
        };
        httpContext.Response.Cookies.Delete("AccessToken", deleteOptions);
        httpContext.Response.Cookies.Delete("RefreshToken", deleteOptions);
        httpContext.Response.Cookies.Delete("Session", deleteOptions);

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
