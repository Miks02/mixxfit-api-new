using System.Diagnostics;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using MixxFit.Api.Common.Results;

namespace MixxFit.UnitTests.Common.Results;

public class ResultHttpExtensionsTests
{
    private const string ErrorCode = "Test.Reason";
    private const string ErrorDescription = "Something specific went wrong.";
    private const string GenericFailureDetail = "An unexpected error occurred.";

    private sealed record Payload(Guid Id, string Name);

    private static readonly Payload Value = new(Guid.Parse("8f14e45f-ceea-4e67-a3f1-5c1f3a2b9d10"), "Test");

    public static TheoryData<ErrorType, int> ErrorStatusCodes => new()
    {
        { ErrorType.Validation, StatusCodes.Status400BadRequest },
        { ErrorType.Unauthorized, StatusCodes.Status401Unauthorized },
        { ErrorType.Forbidden, StatusCodes.Status403Forbidden },
        { ErrorType.NotFound, StatusCodes.Status404NotFound },
        { ErrorType.Conflict, StatusCodes.Status409Conflict },
        { ErrorType.TooManyRequests, StatusCodes.Status429TooManyRequests },
        { ErrorType.Failure, StatusCodes.Status500InternalServerError }
    };

    public static TheoryData<ErrorType> ClientErrorTypes =>
    [
        ErrorType.Validation,
        ErrorType.Unauthorized,
        ErrorType.Forbidden,
        ErrorType.NotFound,
        ErrorType.Conflict,
        ErrorType.TooManyRequests
    ];

    private static Error CreateError(ErrorType type = ErrorType.NotFound) => new(ErrorCode, ErrorDescription, type);

    private static Result<Payload> Success() => Value;

    private static Result<Payload> Failure(ErrorType type = ErrorType.NotFound) => CreateError(type);

    #region ToOk

    [Fact]
    public void ToOk_WhenSuccess_ShouldReturnOkWithValue()
    {
        var httpResult = Success().ToOk().Result;

        var ok = httpResult.Should().BeOfType<Ok<Payload>>().Subject;
        ok.StatusCode.Should().Be(StatusCodes.Status200OK);
        ok.Value.Should().BeSameAs(Value);
    }

    [Fact]
    public void ToOk_WhenSuccessWithDefaultValueType_ShouldReturnOkWithValue()
    {
        Result<int> result = 0;

        var ok = result.ToOk().Result.Should().BeOfType<Ok<int>>().Subject;

        ok.Value.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(ErrorStatusCodes))]
    public void ToOk_WhenError_ShouldReturnProblemWithMappedStatus(ErrorType type, int expectedStatus)
    {
        var problem = Failure(type).ToOk().Result.Should().BeOfType<ProblemHttpResult>().Subject;

        problem.StatusCode.Should().Be(expectedStatus);
        problem.ProblemDetails.Status.Should().Be(expectedStatus);
    }

    [Theory]
    [MemberData(nameof(ErrorStatusCodes))]
    public void ToOk_WhenError_ShouldIncludeErrorCodeExtension(ErrorType type, int _)
    {
        var problem = Failure(type).ToOk().Result.Should().BeOfType<ProblemHttpResult>().Subject;

        problem.ProblemDetails.Extensions.Should().ContainKey("errorCode")
            .WhoseValue.Should().Be(ErrorCode);
    }

    [Theory]
    [MemberData(nameof(ClientErrorTypes))]
    public void ToOk_WhenClientError_ShouldExposeDescriptionAsDetail(ErrorType type)
    {
        var problem = Failure(type).ToOk().Result.Should().BeOfType<ProblemHttpResult>().Subject;

        problem.ProblemDetails.Detail.Should().Be(ErrorDescription);
    }

    [Fact]
    public void ToOk_WhenFailure_ShouldHideDescription()
    {
        var problem = Failure(ErrorType.Failure).ToOk().Result.Should().BeOfType<ProblemHttpResult>().Subject;

        problem.ProblemDetails.Detail.Should().Be(GenericFailureDetail);
        problem.ProblemDetails.Detail.Should().NotContain(ErrorDescription);
    }

    [Fact]
    public void ToOk_WhenUndefinedErrorType_ShouldReturnInternalServerError()
    {
        Result<Payload> result = new Error(ErrorCode, ErrorDescription, (ErrorType)999);

        var problem = result.ToOk().Result.Should().BeOfType<ProblemHttpResult>().Subject;

        problem.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
    }

    #endregion

    #region ToCreated

    [Fact]
    public void ToCreated_WhenSuccess_ShouldReturnCreatedWithValueAndLocation()
    {
        var httpResult = Success().ToCreated(p => $"/payloads/{p.Id}").Result;

        var created = httpResult.Should().BeOfType<Created<Payload>>().Subject;
        created.StatusCode.Should().Be(StatusCodes.Status201Created);
        created.Value.Should().BeSameAs(Value);
        created.Location.Should().Be($"/payloads/{Value.Id}");
    }

    [Fact]
    public void ToCreated_WhenSuccess_ShouldPassValueToLocationFactoryOnce()
    {
        var calls = new List<Payload>();

        Success().ToCreated(p =>
        {
            calls.Add(p);
            return "/payloads";
        });

        calls.Should().ContainSingle().Which.Should().BeSameAs(Value);
    }

    [Theory]
    [MemberData(nameof(ErrorStatusCodes))]
    public void ToCreated_WhenError_ShouldReturnProblemWithMappedStatus(ErrorType type, int expectedStatus)
    {
        var problem = Failure(type).ToCreated(_ => "/payloads").Result
            .Should().BeOfType<ProblemHttpResult>().Subject;

        problem.StatusCode.Should().Be(expectedStatus);
        problem.ProblemDetails.Extensions["errorCode"].Should().Be(ErrorCode);
    }

    [Fact]
    public void ToCreated_WhenError_ShouldNotInvokeLocationFactory()
    {
        var invoked = false;

        Failure().ToCreated(_ =>
        {
            invoked = true;
            return "/payloads";
        });

        invoked.Should().BeFalse();
    }

    #endregion

    #region ToNoContent

    [Fact]
    public void ToNoContent_WhenSuccess_ShouldReturnNoContent()
    {
        var noContent = Success().ToNoContent().Result.Should().BeOfType<NoContent>().Subject;

        noContent.StatusCode.Should().Be(StatusCodes.Status204NoContent);
    }

    [Fact]
    public void ToNoContent_WhenDeleted_ShouldReturnNoContent()
    {
        Result<Deleted> result = new Deleted();

        result.ToNoContent().Result.Should().BeOfType<NoContent>();
    }

    [Fact]
    public void ToNoContent_WhenUpdated_ShouldReturnNoContent()
    {
        Result<Updated> result = new Updated();

        result.ToNoContent().Result.Should().BeOfType<NoContent>();
    }

    [Theory]
    [MemberData(nameof(ErrorStatusCodes))]
    public void ToNoContent_WhenError_ShouldReturnProblemWithMappedStatus(ErrorType type, int expectedStatus)
    {
        var problem = Failure(type).ToNoContent().Result.Should().BeOfType<ProblemHttpResult>().Subject;

        problem.StatusCode.Should().Be(expectedStatus);
        problem.ProblemDetails.Extensions["errorCode"].Should().Be(ErrorCode);
    }

    #endregion

    #region Default result

    // default(Result<T>) holds neither a value nor an error; it only appears through programmer error.
    [Fact]
    public void AnyExtension_OnDefaultResult_ShouldThrowUnreachable()
    {
        Result<Payload> result = default;

        result.Invoking(r => r.ToOk()).Should().Throw<UnreachableException>();
        result.Invoking(r => r.ToCreated(_ => "/payloads")).Should().Throw<UnreachableException>();
        result.Invoking(r => r.ToNoContent()).Should().Throw<UnreachableException>();
    }

    #endregion
}
