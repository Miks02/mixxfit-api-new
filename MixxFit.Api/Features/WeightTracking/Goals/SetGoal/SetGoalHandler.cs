using Microsoft.EntityFrameworkCore;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.ValueObjects.Weights;
using MixxFit.Api.Domain.Entities.WeightEntries;
using MixxFit.Api.Domain.Entities.WeightGoals;
using MixxFit.Api.Infrastructure.Persistence;

namespace MixxFit.Api.Features.WeightTracking.Goals.SetGoal;

public class SetGoalHandler(
    AppDbContext context,
    IUserProvider userProvider,
    TimeProvider timeProvider) : IHandler<SetGoalRequest, SetGoalResponse>
{
    public async Task<Result<SetGoalResponse>> HandleAsync(SetGoalRequest request, CancellationToken ct = default)
    {
        if (await context.WeightGoals.AnyAsync(wg => wg.Id == request.Id, ct))
            return WeightGoalError.AlreadyExists();
        
        var userId = userProvider.GetUserId();
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        
        var startingWeight = await context.WeightEntries
            .Where(wg => wg.FitnessProfileId == userId)
            .OrderByDescending(wg => wg.MeasuredAt)
            .Select(we => we.Weight)
            .FirstOrDefaultAsync(ct);

        if (startingWeight is null)
        {
            var weightResult = Weight.FromKilograms(request.StartingWeight.Weight);
            
            if (weightResult is not Weight start)
                return weightResult.GetErrorOrThrow();

            var startingWeightResult = WeightEntry.Create(request.StartingWeight.Id, userId, start,
                request.GoalSetAt.UtcDateTime, utcNow);
            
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
            request.GoalSetAt.UtcDateTime,
            utcNow);
        
        if (newWeightGoalResult is not WeightGoal goal)
            return newWeightGoalResult.GetErrorOrThrow();

        var latestActiveGoal = await context.WeightGoals
            .Where(wg => wg.FitnessProfileId == userId &&
                         wg.GoalStatus == GoalStatus.InProgress)
            .FirstOrDefaultAsync(ct);

        if (latestActiveGoal is not null)
        {
            var deactivationResult = latestActiveGoal.Deactivate(request.GoalSetAt.UtcDateTime);
            if(deactivationResult is not Updated)
                return deactivationResult.GetErrorOrThrow();
        }
        
        context.WeightGoals.Add(goal);
        await context.SaveChangesAsync(ct);
        
        return new SetGoalResponse
        {
            Id = goal.Id,
            TargetWeight = goal.TargetWeight.Value,
            StartingWeight = goal.StartingWeight.Value,
            GoalSetAt = goal.GoalSetAt,
            GoalType = goal.GoalType
        };
    }
}