using FluentValidation;

namespace MixxFit.Api.Features.Authentication.LogoutBySessionId;

public class LogoutBySessionIdValidator : AbstractValidator<LogoutBySessionIdRequest>
{
    public LogoutBySessionIdValidator()
    {
        RuleFor(x => x.SessionId)
            .NotEmpty().WithMessage("Session ID is required.");
    }
}
