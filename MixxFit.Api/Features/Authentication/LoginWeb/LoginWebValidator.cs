using FluentValidation;

namespace MixxFit.Api.Features.Authentication.LoginWeb;

public class LoginWebValidator : AbstractValidator<LoginWebRequest>
{
    public LoginWebValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Email is in invalid format.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.");
    }
}
