using FluentValidation;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Domain.Entities.ValueObjects.Weights;
using MixxFit.Api.Domain.Entities.WeightEntries;

namespace MixxFit.Api.Features.WeightTracking.Entries.LogWeight;

public class LogWeightValidator : AbstractValidator<LogWeightRequest>
{
    public LogWeightValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage("Identifier is required.");
        
        RuleFor(x => x.Weight)
            .NotEmpty()
            .WithMessage("Weight is required.")
            .GreaterThanOrEqualTo(WeightConstants.MinimumBodyWeight)
            .WithMessage($"Weight must be greater than or equal to {WeightConstants.MinimumBodyWeight}")
            .LessThanOrEqualTo(WeightConstants.MaximumBodyWeight)
            .WithMessage($"Weight must be less than or equal to {WeightConstants.MaximumBodyWeight}");
        
        RuleFor(x => x.MeasuredAt)
            .NotEmpty()
            .WithMessage("Measured at is required.")
            .LessThanOrEqualTo(_ => timeProvider.GetUtcNow())
            .WithMessage("Measured at must be less than or equal to the current time.");

        RuleFor(x => x.Note)
            .MaximumLength(WeightEntryConstants.MaxNoteLength)
            .WithMessage($"Note must not exceed {WeightEntryConstants.MaxNoteLength} characters.");
    }
}