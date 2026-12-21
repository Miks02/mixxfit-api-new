using Microsoft.EntityFrameworkCore;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.ValueObjects.Weights;
using MixxFit.Api.Domain.Entities.WeightEntries;
using MixxFit.Api.Domain.Entities.WeightGoals;
using MixxFit.Api.Infrastructure.Persistence;
using MixxFit.Api.Infrastructure.Persistence.Constants;
using MixxFit.Api.Infrastructure.Persistence.Extensions;

namespace MixxFit.Api.Features.WeightTracking.Entries.LogWeight;

public class LogWeightHandler(
    AppDbContext context,
    IUserProvider userProvider,
    TimeProvider timeProvider) : IHandler<LogWeightRequest, LogWeightResponse>
{
    public async Task<Result<LogWeightResponse>> HandleAsync(
        LogWeightRequest request,
        CancellationToken ct = default)
    {
        var userId = userProvider.GetUserId();
        var measuredAt = request.MeasuredAt.UtcDateTime;
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var existing = await GetExistingEntryAsync(
            request.Id, userId, ct);

        if (existing is not null)
            return ResolveExistingEntry(existing, request);

        var dayStart = measuredAt.Date;
        var dayEnd = dayStart.AddDays(1);

        var hasOverlappingEntry = await context.WeightEntries
            .AnyAsync(we =>
                we.FitnessProfileId == userId &&
                we.MeasuredAt >= dayStart &&
                we.MeasuredAt < dayEnd, ct);

        if (hasOverlappingEntry)
        {
            existing = await GetExistingEntryAsync(
                request.Id, userId, ct);

            if (existing is not null)
                return ResolveExistingEntry(existing, request);

            return WeightEntryError.OverlappingWeightEntry();
        }

        var weightResult = Weight.FromKilograms(request.Weight);

        if (weightResult is not Weight newWeight)
            return weightResult.GetErrorOrThrow();

        var weightEntryResult = WeightEntry.Create(
            request.Id,
            userId,
            newWeight,
            request.Note,
            measuredAt,
            utcNow);

        if (weightEntryResult is not WeightEntry newWeightEntry)
            return weightEntryResult.GetErrorOrThrow();

        var goal = await context.WeightGoals
            .Where(wg =>
                wg.FitnessProfileId == userId &&
                wg.GoalSetAt <= measuredAt &&
                (wg.GoalReachedAt == null || measuredAt <= wg.GoalReachedAt) &&
                (wg.DeactivatedAt == null || measuredAt < wg.DeactivatedAt))
            .OrderByDescending(wg => wg.GoalSetAt)
            .FirstOrDefaultAsync(ct);

        Guid? completedGoalId = null;

        if (goal is not null && goal.ResolveCompletionStatus(newWeightEntry.Weight, newWeightEntry.MeasuredAt))
            completedGoalId = goal.Id;

        context.WeightEntries.Add(newWeightEntry);
        
        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return WeightEntryError.ConcurrencyError();
        }
        catch (DbUpdateException ex) when (
            ex.IsUniqueViolation(WeightEntryDbConstants.PrimaryKey) ||
            ex.IsUniqueViolation(WeightEntryDbConstants.IndexOnePerDay))
        {
            existing = await GetExistingEntryAsync(
                request.Id, userId, ct);

            if (existing is not null)
                return ResolveExistingEntry(existing, request);

            return ex.IsUniqueViolation(WeightEntryDbConstants.PrimaryKey)
                ? WeightEntryError.AlreadyExists()
                : WeightEntryError.OverlappingWeightEntry();
        }

        return LogWeightResponse.MapToResponse(
            newWeightEntry, completedGoalId);
    }

    private static Result<LogWeightResponse> ResolveExistingEntry(
        LogWeightResponse existing,
        LogWeightRequest request)
    {
        if (existing.Id == request.Id &&
            existing.MeasuredAt.Date == request.MeasuredAt.UtcDateTime.Date &&
            existing.Weight == request.Weight &&
            existing.Note == WeightEntry.NormalizeNote(request.Note))
        {
            return existing;
        }

        return WeightEntryError.AlreadyExists();
    }

    private async Task<LogWeightResponse?> GetExistingEntryAsync(
        Guid id,
        string userId,
        CancellationToken ct)
    {
        var existing = await context.WeightEntries
            .Where(we =>
                we.FitnessProfileId == userId &&
                we.Id == id)
            .Select(LogWeightResponse.Projection)
            .FirstOrDefaultAsync(ct);

        if (existing is null)
            return null;

        // The goal an entry completed is the one reached at the entry's MeasuredAt.
        var completedGoalId = await context.WeightGoals
            .Where(wg =>
                wg.FitnessProfileId == userId &&
                wg.GoalReachedAt == existing.MeasuredAt)
            .Select(wg => (Guid?)wg.Id)
            .FirstOrDefaultAsync(ct);

        return existing with
        {
            CompletedGoal = completedGoalId is not null,
            CompletedGoalId = completedGoalId
        };
    }
    
}