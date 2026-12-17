namespace MixxFit.Api.Common.Results;

public enum ErrorType
{
    Failure,
    Validation,
    NotFound,
    Unauthorized,
    Forbidden,
    Conflict,
    TooManyRequests
}

public record Error
{
    public string Code { get; }
    public string Description { get; }
    public ErrorType Type { get; }

    public Error(string code, string description, ErrorType type)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        Code = code;
        Description = description;
        Type = type;
    }
}

public union Result<T>(T, Error);

// These records are used when certain operations have completed successfully but there is no data to return
public sealed record Deleted;
public sealed record Updated;

public sealed record Validated;


