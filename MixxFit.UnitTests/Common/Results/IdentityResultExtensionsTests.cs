using AwesomeAssertions;
using Microsoft.AspNetCore.Identity;
using MixxFit.Api.Common.Results;

namespace MixxFit.UnitTests.Common.Results;

public class IdentityResultExtensionsTests
{
    private const string Email = "user@test.com";

    // Real Identity errors, so the test also catches a change in Identity's codes.
    private static readonly IdentityErrorDescriber Describer = new();

    private static IdentityResult Failed(params IdentityError[] errors) => IdentityResult.Failed(errors);

    public static TheoryData<string, string> SingleErrorMappings => new()
    {
        { nameof(IdentityErrorDescriber.DuplicateEmail), "Auth.EmailAlreadyInUse" },
        { nameof(IdentityErrorDescriber.DuplicateUserName), "Auth.EmailAlreadyInUse" },
        { nameof(IdentityErrorDescriber.InvalidToken), "Auth.InvalidPasswordResetToken" },
        { nameof(IdentityErrorDescriber.PasswordTooShort), "Auth.PasswordTooShort" },
        { nameof(IdentityErrorDescriber.PasswordRequiresDigit), "Auth.PasswordRequiresDigit" },
        { nameof(IdentityErrorDescriber.PasswordRequiresUpper), "Auth.PasswordRequiresUpper" },
        { nameof(IdentityErrorDescriber.PasswordRequiresNonAlphanumeric), "Auth.PasswordRequiresNonAlphanumeric" }
    };

    private static IdentityError Describe(string code) => code switch
    {
        nameof(IdentityErrorDescriber.DuplicateEmail) => Describer.DuplicateEmail(Email),
        nameof(IdentityErrorDescriber.DuplicateUserName) => Describer.DuplicateUserName(Email),
        nameof(IdentityErrorDescriber.InvalidToken) => Describer.InvalidToken(),
        nameof(IdentityErrorDescriber.PasswordTooShort) => Describer.PasswordTooShort(8),
        nameof(IdentityErrorDescriber.PasswordRequiresDigit) => Describer.PasswordRequiresDigit(),
        nameof(IdentityErrorDescriber.PasswordRequiresUpper) => Describer.PasswordRequiresUpper(),
        nameof(IdentityErrorDescriber.PasswordRequiresNonAlphanumeric) => Describer.PasswordRequiresNonAlphanumeric(),
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, null)
    };

    #region ToError

    [Theory]
    [MemberData(nameof(SingleErrorMappings))]
    public void ToError_WithKnownIdentityError_ShouldMapToAuthError(string identityCode, string expectedCode)
    {
        var error = Failed(Describe(identityCode)).ToError(Email);

        error.Code.Should().Be(expectedCode);
    }

    [Fact]
    public void ToError_WithDuplicateEmail_ShouldMentionEmailAndBeValidationError()
    {
        var error = Failed(Describer.DuplicateEmail(Email)).ToError(Email);

        error.Description.Should().Contain(Email);
        error.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public void ToError_WithDuplicateAndPasswordErrors_ShouldReportDuplicateFirst()
    {
        var error = Failed(Describer.PasswordTooShort(8), Describer.DuplicateUserName(Email)).ToError(Email);

        error.Code.Should().Be("Auth.EmailAlreadyInUse");
    }

    [Fact]
    public void ToError_WithSeveralPasswordErrors_ShouldReportTooShortFirst()
    {
        var error = Failed(Describer.PasswordRequiresDigit(), Describer.PasswordTooShort(8)).ToError(Email);

        error.Code.Should().Be("Auth.PasswordTooShort");
    }

    [Fact]
    public void ToError_WithKnownErrorAmongUnknownOnes_ShouldMapTheKnownOne()
    {
        var error = Failed(Describer.InvalidUserName("x y"), Describer.DuplicateEmail(Email)).ToError(Email);

        error.Code.Should().Be("Auth.EmailAlreadyInUse");
    }

    [Fact]
    public void ToError_WithOnlyUnexpectedErrors_ShouldThrowNamingTheCodes()
    {
        var act = () => Failed(Describer.InvalidUserName("x y"), Describer.ConcurrencyFailure()).ToError(Email);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{nameof(IdentityErrorDescriber.InvalidUserName)}*{nameof(IdentityErrorDescriber.ConcurrencyFailure)}*");
    }

    [Fact]
    public void ToError_WithFailedResultWithoutErrors_ShouldThrow()
    {
        var act = () => IdentityResult.Failed().ToError(Email);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ToError_WithSucceededResult_ShouldThrow()
    {
        var act = () => IdentityResult.Success.ToError(Email);

        act.Should().Throw<InvalidOperationException>().WithMessage("*succeeded*");
    }

    #endregion

    #region EnsureSucceeded

    [Fact]
    public void EnsureSucceeded_WithSucceededResult_ShouldNotThrow()
    {
        var act = () => IdentityResult.Success.EnsureSucceeded("Failed to create role");

        act.Should().NotThrow();
    }

    [Fact]
    public void EnsureSucceeded_WithFailedResult_ShouldThrowWithMessageAndEveryError()
    {
        var duplicate = Describer.DuplicateRoleName("Client");
        var invalid = Describer.InvalidRoleName("");

        var act = () => Failed(duplicate, invalid).EnsureSucceeded("Failed to create role 'Client'");

        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"Failed to create role 'Client'. Errors: {duplicate.Code}: {duplicate.Description}, {invalid.Code}: {invalid.Description}");
    }

    [Fact]
    public void EnsureSucceeded_WithFailedResultWithoutErrors_ShouldStillThrow()
    {
        var act = () => IdentityResult.Failed().EnsureSucceeded("Failed to assign role");

        act.Should().Throw<InvalidOperationException>().WithMessage("Failed to assign role.*");
    }

    #endregion
}
