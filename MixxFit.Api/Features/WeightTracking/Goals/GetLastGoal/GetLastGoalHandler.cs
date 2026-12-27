using Microsoft.EntityFrameworkCore;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Features.WeightTracking.Common;
using MixxFit.Api.Infrastructure.Persistence;

namespace MixxFit.Api.Features.WeightTracking.Goals.GetLastGoal;

public class GetLastGoalHandler(
    AppDbContext context,
    IUserProvider userProvider) : IHandler<GetLastGoalRequest, GetLastGoalResponse>
{
    public async Task<Result<GetLastGoalResponse>> HandleAsync(GetLastGoalRequest request,
        CancellationToken ct = default)
    {
        var userId = userProvider.GetUserId();

        var goal = await context.WeightGoals
            .OrderByDescending(wg => wg.GoalSetAt)
            .Where(wg => wg.FitnessProfileId == userId)
            .Select(GoalItem.Projection)
            .FirstOrDefaultAsync(ct);

        var currentWeight = await context.WeightEntries
            .OrderByDescending(we => we.MeasuredAt)
            .Where(wg => wg.FitnessProfileId == userId)
            .Select(we => we.Weight.Value)
            .FirstOrDefaultAsync(ct);

        return new GetLastGoalResponse
        {
            CurrentWeight = currentWeight,
            Goal = goal
        };
    }
}