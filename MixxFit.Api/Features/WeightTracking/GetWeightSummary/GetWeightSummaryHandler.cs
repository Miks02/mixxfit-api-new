using Microsoft.EntityFrameworkCore;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Pagination;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Features.WeightTracking.Common;
using MixxFit.Api.Infrastructure.Persistence;

namespace MixxFit.Api.Features.WeightTracking.GetWeightSummary;

public class GetWeightSummaryHandler(
    AppDbContext context,
    IUserProvider userProvider) : IHandler<GetWeightSummaryRequest, GetWeightSummaryResponse>
{
    public async Task<Result<GetWeightSummaryResponse>> HandleAsync(GetWeightSummaryRequest request,
        CancellationToken ct = default)
    {
        var userId = userProvider.GetUserId();

        var activeGoal = await context.WeightGoals
            .OrderByDescending(wg => wg.GoalSetAt)
            .Where(wg => wg.FitnessProfileId == userId)
            .Select(GoalItem.Projection)
            .SingleOrDefaultAsync(ct);

        var limit = Cursor.ClampLimit(request.Limit);

        var items = await context.WeightEntries
            .OrderByDescending(we => we.MeasuredAt)
            .ThenByDescending(we => we.Id)
            .Select(WeightEntryItem.Projection)
            .Take(limit + 1)
            .ToListAsync(ct);
        
        string? next = null;
        if (items.Count > limit)
        {
            items.RemoveAt(limit);
            var last = items[^1];
            next = new Cursor(last.MeasuredAt, last.Id).Encode();

        }
        
        var cursorPage = new CursorPage<WeightEntryItem>(items, next);

        return new GetWeightSummaryResponse
        {
            ActiveGoal = activeGoal,
            WeightEntries = cursorPage
        };
    }
}