using Microsoft.EntityFrameworkCore;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.ValueObjects.Weights;
using MixxFit.Api.Domain.Entities.WeightEntries;
using MixxFit.Api.Domain.Entities.WeightGoals;
using MixxFit.Api.Infrastructure.Persistence;
using MixxFit.Api.Infrastructure.Persistence.Constants;
using MixxFit.Api.Infrastructure.Persistence.Extensions;

namespace MixxFit.Api.Features.WeightTracking.Goals.SetGoal;

public class SetGoalHandler(
    AppDbContext context,
    IUserProvider userProvider,
    TimeProvider timeProvider) : IHandler<SetGoalRequest, SetGoalResponse>
{
    public async Task<Result<SetGoalResponse>> HandleAsync(SetGoalRequest request, CancellationToken ct = default)
    {
        var userId = userProvider.GetUserId();
        
        var existingGoal = await context.WeightGoals
            .Where(wg => wg.FitnessProfileId == userId && wg.Id == request.Id)
            .Select(SetGoalResponse.Projection)
            .FirstOrDefaultAsync(ct);

        if (existingGoal is not null) 
            return existingGoal;
        
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var goalSetAt = request.GoalSetAt.UtcDateTime;
        var oldestAcceptedMeasurement = goalSetAt.AddDays(-WeightGoalConstants.StartingWeightMaxAgeInDays);

        // The window is anchored to the goal, not to the arrival time: an offline request may arrive days later.
        var startingWeight = await context.WeightEntries
            .Where(we => we.FitnessProfileId == userId &&
                         we.MeasuredAt <= goalSetAt &&
                         we.MeasuredAt > oldestAcceptedMeasurement)
            .OrderByDescending(we => we.MeasuredAt)
            .ThenByDescending(we => we.CreatedAt)
            .Select(we => we.Weight)
            .FirstOrDefaultAsync(ct);

        if (startingWeight is null)
        {
            var weightResult = Weight.FromKilograms(request.StartingWeight.Weight);
            
            if (weightResult is not Weight start)
                return weightResult.GetErrorOrThrow();

            var startingWeightResult = WeightEntry.Create(request.StartingWeight.Id, userId, start,
                request.StartingWeight.Note, goalSetAt, utcNow);
            
            if (startingWeightResult is not WeightEntry current)
                return startingWeightResult.GetErrorOrThrow();
            
            
            context.WeightEntries.Add(current);

            startingWeight = current.Weight;
        }
        
        var targetWeight = Weight.FromKilograms(request.TargetWeight);

        if (targetWeight is not Weight target)
            return targetWeight.GetErrorOrThrow();
        
        var newWeightGoalResult = WeightGoal.Create(
            request.Id,
            userId, 
            target,
            startingWeight,
            request.GoalType,
            goalSetAt,
            utcNow);
        
        if (newWeightGoalResult is not WeightGoal goal)
            return newWeightGoalResult.GetErrorOrThrow();

        var latestActiveGoal = await context.WeightGoals
            .Where(wg => wg.FitnessProfileId == userId &&
                         wg.GoalStatus == GoalStatus.InProgress)
            .FirstOrDefaultAsync(ct);

        if (latestActiveGoal is not null)
        {
            if (latestActiveGoal.Id == request.Id)
                return SetGoalResponse.MapToResponse(latestActiveGoal);
            
            var deactivationResult = latestActiveGoal.Deactivate(goalSetAt);
            if(deactivationResult is not Updated)
                return deactivationResult.GetErrorOrThrow();
        }
        
        context.WeightGoals.Add(goal);
        
        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException ||
                                           ex.IsUniqueViolation(WeightGoalDbConstants.PrimaryKey) ||
                                           ex.IsUniqueViolation(WeightGoalDbConstants.IndexOneActivePerProfile) || 
                                           ex.IsUniqueViolation(WeightEntryDbConstants.PrimaryKey) ||
                                           ex.IsUniqueViolation(WeightEntryDbConstants.IndexOnePerDay))
        {
            var existing = await context.WeightGoals
                .Where(wg => wg.FitnessProfileId == userId && wg.Id == request.Id)
                .Select(SetGoalResponse.Projection)
                .FirstOrDefaultAsync(ct);

            if (existing is not null)
                return existing;

            return WeightGoalError.ConcurrencyError();
        }
        
        return SetGoalResponse.MapToResponse(goal);
    }
}