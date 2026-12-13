using AwesomeAssertions;
using MixxFit.Api.Common.Results;
using Xunit.Sdk;

namespace MixxFit.UnitTests.Common.Results;

public class ResultTests
{
    private static readonly Error SampleError = new("Area.Reason", "Something went wrong.", ErrorType.Validation);

    private static string Describe<T>(Result<T> result) where T : notnull => result switch
    {
        T value => $"value:{value}",
        Error error => $"error:{error.Code}",
        _ => "empty"
    };

    #region Implicit conversion

    [Fact]
    public void ImplicitConversion_FromValue_ShouldMatchValuePattern()
    {
        Result<string> result = "hello";

        result.Should().NotBeNull();
        Describe(result).Should().Be("value:hello");
    }

    [Fact]
    public void ImplicitConversion_FromError_ShouldMatchErrorPattern()
    {
        Result<string> result = SampleError;

        Describe(result).Should().Be($"error:{SampleError.Code}");
    }

    [Fact]
    public void ImplicitConversion_FromError_ShouldKeepTheSameErrorInstance()
    {
        Result<string> result = SampleError;

        var error = result switch
        {
            Error e => e,
            _ => throw new XunitException("Expected an error.")
        };

        error.Should().BeSameAs(SampleError);
    }

    [Fact]
    public void ImplicitConversion_FromValueTypeDefault_ShouldStillBeAValue()
    {
        Result<int> result = 0;

        Describe(result).Should().Be("value:0");
    }

    [Fact]
    public void ImplicitConversion_FromEmptyString_ShouldStillBeAValue()
    {
        Result<string> result = string.Empty;

        Describe(result).Should().Be("value:");
    }

    [Fact]
    public void ImplicitConversion_FromNoDataMarker_ShouldBeAValue()
    {
        Result<Updated> updated = new Updated();
        Result<Deleted> deleted = new Deleted();

        (updated is Updated).Should().BeTrue();
        (deleted is Deleted).Should().BeTrue();
    }

    [Fact]
    public void ImplicitConversion_FromReturnStatement_ShouldWorkForBothCases()
    {
        static Result<int> Parse(string input) => int.TryParse(input, out var number) ? number : SampleError;

        Describe(Parse("42")).Should().Be("value:42");
        Describe(Parse("x")).Should().Be($"error:{SampleError.Code}");
    }

    #endregion

    #region Pattern matching

    [Fact]
    public void IsPattern_OnValue_ShouldNotMatchError()
    {
        Result<string> result = "hello";

        (result is Error).Should().BeFalse();
    }

    [Fact]
    public void IsPattern_OnError_ShouldNotMatchValue()
    {
        Result<string> result = SampleError;

        (result is string).Should().BeFalse();
    }

    [Fact]
    public void Default_ShouldMatchNeitherValueNorError()
    {
        Result<string> result = default;

        Describe(result).Should().Be("empty");
    }

    #endregion

    #region No-data markers

    [Fact]
    public void Updated_Instances_ShouldBeEqual()
    {
        new Updated().Should().Be(new Updated());
    }

    [Fact]
    public void Deleted_Instances_ShouldBeEqual()
    {
        new Deleted().Should().Be(new Deleted());
    }

    #endregion
}
