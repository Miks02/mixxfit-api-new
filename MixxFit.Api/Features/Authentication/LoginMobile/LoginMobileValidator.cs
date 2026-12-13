using FluentValidation;
using MixxFit.Api.Domain.Entities.RefreshTokens;

namespace MixxFit.Api.Features.Authentication.LoginMobile;

public class LoginMobileValidator : AbstractValidator<LoginMobileRequest>
{
    public LoginMobileValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Email is in invalid format.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.");

        RuleFor(x => x.DeviceName)
            .NotEmpty().WithMessage("Device name is required.")
            .MaximumLength(RefreshTokenConstants.MaxDeviceNameLength)
            .WithMessage($"Device name cannot exceed {RefreshTokenConstants.MaxDeviceNameLength} characters.");

        RuleFor(x => x.Platform)
            .IsInEnum().WithMessage("Platform is invalid.");
    }
}
