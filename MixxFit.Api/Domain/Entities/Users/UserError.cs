using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Domain.Entities.Users;

public static class UserError
{
    public static Error FirstNameRequired()
        => new("User.FirstNameRequired", "First name is required", ErrorType.Validation);

    public static Error FirstNameTooLong()
        => new("User.FirstNameTooLong", $"First name cannot exceed {UserConstants.MaxNameLength} characters", ErrorType.Validation);

    public static Error LastNameRequired()
        => new("User.LastNameRequired", "Last name is required", ErrorType.Validation);

    public static Error LastNameTooLong()
        => new("User.LastNameTooLong", $"Last name cannot exceed {UserConstants.MaxNameLength} characters", ErrorType.Validation);

    public static Error EmailRequired()
        => new("User.EmailRequired", "Email is required", ErrorType.Validation);

    public static Error EmailTooLong()
        => new("User.EmailTooLong", $"Email cannot exceed {UserConstants.MaxEmailLength} characters", ErrorType.Validation);

    public static Error EmailInvalid()
        => new("User.EmailInvalid", "Email is not a valid email address", ErrorType.Validation);

    public static Error NotFound()
        => new("User.NotFound", "User was not found", ErrorType.NotFound);
}
