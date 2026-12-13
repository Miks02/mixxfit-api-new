using FluentValidation;
using MixxFit.Api.Domain.Entities.Users;

namespace MixxFit.Api.Features.Authentication.ForgotPassword;

public class ForgotPasswordValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordValidator()
    {
        RuleFor(x => x.Email)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Email is required.")
            .Must(email => email.Trim().Length <= UserConstants.MaxEmailLength)
            .WithMessage($"Email cannot exceed {UserConstants.MaxEmailLength} characters.")
            .EmailAddress().WithMessage("Email is in invalid format.");
    }
}
