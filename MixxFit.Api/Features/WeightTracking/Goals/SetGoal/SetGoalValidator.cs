using FluentValidation;
using MixxFit.Api.Common.Interfaces;

namespace MixxFit.Api.Features.WeightTracking.Goals.SetGoal;

public class SetGoalValidator : AbstractValidator<SetGoalRequest>
{
    public SetGoalValidator(TimeProvider timeProvider)
    {
        var today = timeProvider.GetUtcNow();
        
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage("Identifier is required for weight goal.");
        
        RuleFor(x => x.StartingWeight.Id)
            .NotEmpty()
            .WithMessage("Identifier is required for starting weight.");
        
        RuleFor(x => x.StartingWeight.Weight)
            .NotEmpty()
            .WithMessage("Starting weight is required.")
            .GreaterThanOrEqualTo(0)
            .WithMessage("Starting weight must be greater than or equal to zero.");
        
        RuleFor(x => x.TargetWeight)
            .NotEmpty()
            .WithMessage("Target weight is required.")
            .GreaterThanOrEqualTo(0)
            .WithMessage("Target weight must be greater than or equal to zero.");

        RuleFor(x => x.GoalType)
            .NotNull()
            .WithMessage("Goal type is required.")
            .IsInEnum()
            .WithMessage("Goal type is not valid.");
        
        RuleFor(x => x.GoalSetAt)
            .NotEmpty()
            .WithMessage("Goal set date is required.")
            .LessThanOrEqualTo(today)
            .WithMessage("Goal set date cannot be in the future.");
        
        
        
    }
}