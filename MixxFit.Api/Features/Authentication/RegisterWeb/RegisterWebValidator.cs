using FluentValidation;
using MixxFit.Api.Domain.Entities.Users;

namespace MixxFit.Api.Features.Authentication.RegisterWeb;

public class RegisterWebValidator : AbstractValidator<RegisterWebRequest>
{
    public RegisterWebValidator()
    {
        RuleFor(x => x.FirstName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("First name is required.")
            .Must(name => name.Trim().Length <= UserConstants.MaxNameLength)
            .WithMessage($"First name cannot exceed {UserConstants.MaxNameLength} characters.");

        RuleFor(x => x.LastName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Last name is required.")
            .Must(name => name.Trim().Length <= UserConstants.MaxNameLength)
            .WithMessage($"Last name cannot exceed {UserConstants.MaxNameLength} characters.");

        RuleFor(x => x.Email)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Email is required.")
            .Must(email => email.Trim().Length <= UserConstants.MaxEmailLength)
            .WithMessage($"Email cannot exceed {UserConstants.MaxEmailLength} characters.")
            .EmailAddress().WithMessage("Email is in invalid format.");

        RuleFor(x => x.Password)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Password is required.")
            .MinimumLength(UserConstants.MinPasswordLength)
            .WithMessage($"Password must be at least {UserConstants.MinPasswordLength} characters long.")
            .MaximumLength(UserConstants.MaxPasswordLength)
            .WithMessage($"Password cannot exceed {UserConstants.MaxPasswordLength} characters.");

        RuleFor(x => x.ConfirmPassword)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Password confirmation is required.")
            .Equal(x => x.Password).WithMessage("Passwords do not match.");
    }
}
