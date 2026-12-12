using AwesomeAssertions;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.RefreshTokens;
using MixxFit.Api.Domain.Entities.Users;
using Xunit.Sdk;

namespace MixxFit.UnitTests.Domain.Entities.Users;

public class UserTests
{
    private const string FirstName = "Petar";
    private const string LastName = "Petrovic";
    private const string Email = "petar@example.com";

    public static TheoryData<string> Roles => [UserRoles.Admin, UserRoles.Coach, UserRoles.Client];

    private static Result<User> Create(string role, string firstName = FirstName, string lastName = LastName, string email = Email)
        => role switch
        {
            UserRoles.Admin => User.CreateAdmin(firstName, lastName, email),
            UserRoles.Coach => User.CreateCoach(firstName, lastName, email),
            UserRoles.Client => User.CreateClient(firstName, lastName, email),
            _ => throw new ArgumentOutOfRangeException(nameof(role), role, null)
        };

    private static User CreateValid(string role, string firstName = FirstName, string lastName = LastName, string email = Email)
        => Create(role, firstName, lastName, email) switch
        {
            User user => user,
            Error error => throw new XunitException($"Expected a user, but got error '{error.Code}'.")
        };

    private static Error CreateInvalid(
        string firstName = FirstName,
        string lastName = LastName,
        string email = Email,
        string role = UserRoles.Client)
        => Create(role, firstName, lastName, email) switch
        {
            Error error => error,
            User => throw new XunitException("Expected a validation error, but a user was created.")
        };

    #region Creation

    [Theory]
    [MemberData(nameof(Roles))]
    public void Create_ShouldMapProvidedValues(string role)
    {
        var user = CreateValid(role);

        user.FirstName.Should().Be(FirstName);
        user.LastName.Should().Be(LastName);
        user.Email.Should().Be(Email);
    }

    [Theory]
    [MemberData(nameof(Roles))]
    public void Create_ShouldUseEmailAsUserName(string role)
    {
        var user = CreateValid(role);

        user.UserName.Should().Be(user.Email);
    }

    [Theory]
    [MemberData(nameof(Roles))]
    public void Create_WithSurroundingWhitespace_ShouldTrimNamesAndEmail(string role)
    {
        var user = CreateValid(role, $"  {FirstName}\t", $" {LastName}  ", $"  {Email} ");

        user.FirstName.Should().Be(FirstName);
        user.LastName.Should().Be(LastName);
        user.Email.Should().Be(Email);
        user.UserName.Should().Be(Email);
    }

    [Theory]
    [MemberData(nameof(Roles))]
    public void Create_ShouldPreserveEmailCasing(string role)
    {
        const string mixedCaseEmail = "Petar.Petrovic@Example.com";

        var user = CreateValid(role, email: mixedCaseEmail);

        user.Email.Should().Be(mixedCaseEmail);
        user.UserName.Should().Be(mixedCaseEmail);
    }

    [Theory]
    [MemberData(nameof(Roles))]
    public void Create_ShouldGenerateUniqueNonEmptyId(string role)
    {
        var first = CreateValid(role);
        var second = CreateValid(role);

        first.Id.Should().NotBeNullOrWhiteSpace();
        first.Id.Should().NotBe(second.Id);
    }

    [Theory]
    [MemberData(nameof(Roles))]
    public void Create_ShouldStartWithoutPasswordAndRefreshTokens(string role)
    {
        var user = CreateValid(role);

        user.PasswordHash.Should().BeNull();
        user.RefreshTokens.Should().BeEmpty();
    }

    [Fact]
    public void CreateAdmin_ShouldHaveConfirmedEmail()
    {
        CreateValid(UserRoles.Admin).EmailConfirmed.Should().BeTrue();
    }

    [Theory]
    [InlineData(UserRoles.Coach)]
    [InlineData(UserRoles.Client)]
    public void CreateCoachOrClient_ShouldHaveUnconfirmedEmail(string role)
    {
        CreateValid(role).EmailConfirmed.Should().BeFalse();
    }

    [Fact]
    public void CreateAdmin_ShouldAttachOnlyAdminProfileLinkedToUser()
    {
        var user = CreateValid(UserRoles.Admin);

        user.Admin.Should().NotBeNull();
        user.Admin!.UserId.Should().Be(user.Id);
        user.Admin.User.Should().BeSameAs(user);
        user.Coach.Should().BeNull();
        user.Client.Should().BeNull();
    }

    [Fact]
    public void CreateCoach_ShouldAttachOnlyCoachProfileLinkedToUser()
    {
        var user = CreateValid(UserRoles.Coach);

        user.Coach.Should().NotBeNull();
        user.Coach!.UserId.Should().Be(user.Id);
        user.Coach.User.Should().BeSameAs(user);
        user.Admin.Should().BeNull();
        user.Client.Should().BeNull();
    }

    [Fact]
    public void CreateClient_ShouldAttachOnlyClientProfileLinkedToUser()
    {
        var user = CreateValid(UserRoles.Client);

        user.Client.Should().NotBeNull();
        user.Client!.UserId.Should().Be(user.Id);
        user.Client.User.Should().BeSameAs(user);
        user.Admin.Should().BeNull();
        user.Coach.Should().BeNull();
    }

    [Fact]
    public void RefreshTokens_ShouldNotBeCastableToMutableList()
    {
        var user = CreateValid(UserRoles.Client);

        user.RefreshTokens.Should().NotBeAssignableTo<List<RefreshToken>>();
    }

    #endregion

    #region Validation

    [Theory]
    [MemberData(nameof(Roles))]
    public void Create_WithInvalidData_ShouldReturnErrorForEveryRole(string role)
    {
        CreateInvalid(firstName: "", role: role).Should().Be(UserError.FirstNameRequired());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankFirstName_ShouldReturnFirstNameRequired(string? firstName)
    {
        CreateInvalid(firstName: firstName!).Should().Be(UserError.FirstNameRequired());
    }

    [Fact]
    public void Create_WithTooLongFirstName_ShouldReturnFirstNameTooLong()
    {
        var firstName = new string('a', UserConstants.MaxNameLength + 1);

        CreateInvalid(firstName: firstName).Should().Be(UserError.FirstNameTooLong());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankLastName_ShouldReturnLastNameRequired(string? lastName)
    {
        CreateInvalid(lastName: lastName!).Should().Be(UserError.LastNameRequired());
    }

    [Fact]
    public void Create_WithTooLongLastName_ShouldReturnLastNameTooLong()
    {
        var lastName = new string('a', UserConstants.MaxNameLength + 1);

        CreateInvalid(lastName: lastName).Should().Be(UserError.LastNameTooLong());
    }

    [Fact]
    public void Create_WithNamesAtMaxLength_ShouldSucceed()
    {
        var name = new string('a', UserConstants.MaxNameLength);

        var user = CreateValid(UserRoles.Client, name, name);

        user.FirstName.Should().Be(name);
        user.LastName.Should().Be(name);
    }

    [Fact]
    public void Create_WithMaxLengthNamesSurroundedByWhitespace_ShouldMeasureLengthAfterTrim()
    {
        var name = new string('a', UserConstants.MaxNameLength);

        var user = CreateValid(UserRoles.Client, $"  {name}  ", $"  {name}  ");

        user.FirstName.Should().Be(name);
        user.LastName.Should().Be(name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankEmail_ShouldReturnEmailRequired(string? email)
    {
        CreateInvalid(email: email!).Should().Be(UserError.EmailRequired());
    }

    [Fact]
    public void Create_WithTooLongEmail_ShouldReturnEmailTooLong()
    {
        const string domain = "@example.com";
        var email = new string('a', UserConstants.MaxEmailLength + 1 - domain.Length) + domain;

        CreateInvalid(email: email).Should().Be(UserError.EmailTooLong());
    }

    [Fact]
    public void Create_WithEmailAtMaxLength_ShouldSucceed()
    {
        const string domain = "@example.com";
        var email = new string('a', UserConstants.MaxEmailLength - domain.Length) + domain;

        CreateValid(UserRoles.Client, email: email).Email.Should().Be(email);
    }

    [Theory]
    [InlineData("plainaddress")]
    [InlineData("missing-at.example.com")]
    [InlineData("@example.com")]
    [InlineData("petar@")]
    [InlineData("petar@@example.com")]
    [InlineData("petar petrovic@example.com")]
    [InlineData("Petar <petar@example.com>")]
    public void Create_WithMalformedEmail_ShouldReturnEmailInvalid(string email)
    {
        CreateInvalid(email: email).Should().Be(UserError.EmailInvalid());
    }

    [Fact]
    public void Create_WithSeveralInvalidFields_ShouldReturnFirstErrorInOrder()
    {
        CreateInvalid(firstName: "", lastName: "", email: "").Should().Be(UserError.FirstNameRequired());
    }

    [Fact]
    public void Create_ValidationErrors_ShouldBeOfValidationType()
    {
        Error[] errors =
        [
            CreateInvalid(firstName: ""),
            CreateInvalid(lastName: new string('a', UserConstants.MaxNameLength + 1)),
            CreateInvalid(email: "not-an-email")
        ];

        errors.Should().AllSatisfy(error => error.Type.Should().Be(ErrorType.Validation));
    }

    #endregion
}
