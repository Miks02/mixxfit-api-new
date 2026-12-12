using Microsoft.AspNetCore.WebUtilities;

namespace MixxFit.Api.Infrastructure.ProblemDetails;

public static class CustomProblemDetails
{
    public static void AddCustomProblemDetails(this IServiceCollection services)
    {
        services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = ctx =>
            {
                var status = ctx.ProblemDetails.Status ?? ctx.HttpContext.Response.StatusCode;
                var (code, title) = DescribeStatus(status);

                ctx.ProblemDetails.Status = status;
                ctx.ProblemDetails.Title = title;
                ctx.ProblemDetails.Extensions.TryAdd("errorCode", code);  
                ctx.ProblemDetails.Instance = ctx.HttpContext.Request.Path;
                ctx.ProblemDetails.Type = $"urn:mixxfit-api:error:{ctx.ProblemDetails.Extensions["errorCode"]}";
            };
        });
    }
    
    private static (string Code, string Title) DescribeStatus(int status) => status switch
    {
        400 => ("General.BadRequest", "Bad request"),
        401 => ("General.Unauthorized", "Unauthorized"),
        403 => ("General.Forbidden", "Forbidden"),
        404 => ("General.NotFound", "Not found"),
        405 => ("General.MethodNotAllowed", "Method not allowed"),
        406 => ("General.NotAcceptable", "Not acceptable"),
        408 => ("General.RequestTimeout", "Request timeout"),
        409 => ("General.Conflict", "Conflict"),
        412 => ("General.PreconditionFailed", "Precondition failed"),
        413 => ("General.PayloadTooLarge", "Payload too large"),
        415 => ("General.UnsupportedMediaType", "Unsupported media type"),
        422 => ("General.UnprocessableEntity", "Unprocessable entity"),
        429 => ("General.TooManyRequests", "Too many requests"),
        500 => ("General.InternalServerError", "Internal server error"),
        503 => ("General.ServiceUnavailable", "Service unavailable"),
        504 => ("General.GatewayTimeout", "Gateway timeout"),
        >= 400 and < 500 => ("General.ClientError", ReasonPhrases.GetReasonPhrase(status)),
        _ => ("General.ServerError", ReasonPhrases.GetReasonPhrase(status))
    };
}