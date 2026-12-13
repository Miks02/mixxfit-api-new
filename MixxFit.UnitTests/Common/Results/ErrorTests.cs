using AwesomeAssertions;
using MixxFit.Api.Common.Results;

namespace MixxFit.UnitTests.Common.Results;

public class ErrorTests
{
    private const string Code = "Area.Reason";
    private const string Description = "Something went wrong.";

    public static TheoryData<ErrorType> AllErrorTypes => new(Enum.GetValues<ErrorType>());

    #region Construction

    [Theory]
    [MemberData(nameof(AllErrorTypes))]
    public void Constructor_WithValidValues_ShouldMapThem(ErrorType type)
    {
        var error = new Error(Code, Description, type);

        error.Code.Should().Be(Code);
        error.Description.Should().Be(Description);
        error.Type.Should().Be(type);
    }

    [Fact]
    public void Constructor_WithNullCode_ShouldThrowArgumentNull()
    {
        var act = () => new Error(null!, Description, ErrorType.Validation);

        act.Should().Throw<ArgumentNullException>().WithParameterName("code");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\n")]
    public void Constructor_WithBlankCode_ShouldThrowArgument(string code)
    {
        var act = () => new Error(code, Description, ErrorType.Validation);

        act.Should().Throw<ArgumentException>().WithParameterName("code");
    }

    [Fact]
    public void Constructor_WithNullDescription_ShouldThrowArgumentNull()
    {
        var act = () => new Error(Code, null!, ErrorType.Validation);

        act.Should().Throw<ArgumentNullException>().WithParameterName("description");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\n")]
    public void Constructor_WithBlankDescription_ShouldThrowArgument(string description)
    {
        var act = () => new Error(Code, description, ErrorType.Validation);

        act.Should().Throw<ArgumentException>().WithParameterName("description");
    }

    [Fact]
    public void Constructor_WithSurroundingWhitespace_ShouldKeepValuesAsGiven()
    {
        var error = new Error(" Area.Reason ", " Description ", ErrorType.Conflict);

        error.Code.Should().Be(" Area.Reason ");
        error.Description.Should().Be(" Description ");
    }

    #endregion

    #region Equality

    [Fact]
    public void Equals_WithSameValues_ShouldBeEqual()
    {
        var first = new Error(Code, Description, ErrorType.NotFound);
        var second = new Error(Code, Description, ErrorType.NotFound);

        first.Should().Be(second);
        (first == second).Should().BeTrue();
        first.GetHashCode().Should().Be(second.GetHashCode());
    }

    [Theory]
    [InlineData("Area.Other", Description, ErrorType.NotFound)]
    [InlineData(Code, "Other description.", ErrorType.NotFound)]
    [InlineData(Code, Description, ErrorType.Conflict)]
    public void Equals_WithAnyDifferentValue_ShouldNotBeEqual(string code, string description, ErrorType type)
    {
        var error = new Error(Code, Description, ErrorType.NotFound);

        error.Should().NotBe(new Error(code, description, type));
    }

    [Fact]
    public void Equals_WithCodeInDifferentCase_ShouldNotBeEqual()
    {
        new Error("Area.Reason", Description, ErrorType.NotFound)
            .Should().NotBe(new Error("area.reason", Description, ErrorType.NotFound));
    }

    #endregion
}
