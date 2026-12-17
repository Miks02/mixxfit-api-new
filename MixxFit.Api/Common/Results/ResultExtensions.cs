using System.Diagnostics;

namespace MixxFit.Api.Common.Results;

public static class ResultExtensions
{
    public static Error GetErrorOrThrow<T>(this Result<T> result)
    {
        return result switch
        {
            Error error => error,
            _ => throw new UnreachableException("An error could not have been extracted from result")
        };
    }
}