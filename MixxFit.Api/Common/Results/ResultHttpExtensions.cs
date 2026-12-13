using System.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace MixxFit.Api.Common.Results;

public static class ResultHttpExtensions
{
    public static Results<Ok<T>, ProblemHttpResult> ToOk<T>(this Result<T> result)
    {
        return result switch
        {
            T value => TypedResults.Ok(value),
            Error error => error.ToProblem(),
            _ => throw new UnreachableException(nameof(result)) 
        };
    }

    public static Results<Created<T>, ProblemHttpResult> ToCreated<T>(this Result<T> result, Func<T, string> location)
    {
        return result switch
        {
            T value => TypedResults.Created(location(value), value),
            Error error => error.ToProblem(),
            _ => throw new UnreachableException(nameof(result))
        };
    }

    public static Results<NoContent, ProblemHttpResult> ToNoContent<T>(this Result<T> result)
    {
        return result switch
        {
            T => TypedResults.NoContent(),
            Error error => error.ToProblem(),
            _ => throw new UnreachableException(nameof(result))
        };
    }
    
    private static ProblemHttpResult ToProblem(this Error error)
    {
        return TypedResults.Problem(new ProblemDetails
        {
            Status = error.Type switch
            {
                ErrorType.Validation => StatusCodes.Status400BadRequest,
                ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
                ErrorType.Forbidden => StatusCodes.Status403Forbidden,
                ErrorType.NotFound => StatusCodes.Status404NotFound,
                ErrorType.Conflict => StatusCodes.Status409Conflict,
                ErrorType.TooManyRequests => StatusCodes.Status429TooManyRequests,
                _ => StatusCodes.Status500InternalServerError
            },
            Detail = error.Type == ErrorType.Failure ? "An unexpected error occurred." : error.Description,
            Extensions = { ["errorCode"] = error.Code }
        });
    }
        
}