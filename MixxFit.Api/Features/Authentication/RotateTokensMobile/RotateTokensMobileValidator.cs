using FluentValidation;

namespace MixxFit.Api.Features.Authentication.RotateTokensMobile;

public class RotateTokensMobileValidator : AbstractValidator<RotateTokensMobileRequest>
{
    public RotateTokensMobileValidator()
    {
        RuleFor(x => x.RefreshToken)
            .NotEmpty().WithMessage("Refresh token is required.");
    }
}
