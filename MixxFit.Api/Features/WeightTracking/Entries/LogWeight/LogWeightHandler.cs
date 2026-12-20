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
            measuredAt,
            utcNow);

        if (weightEntryResult is not WeightEntry newWeightEntry)
            return weightEntryResult.GetErrorOrThrow();

        context.WeightEntries.Add(newWeightEntry);

        var activeGoal = await ResolveGoalAsync(
            userId,
            newWeightEntry.Weight,
            newWeightEntry.MeasuredAt,
            ct);

        if (activeGoal is Error goalError)
            return goalError;

        var completedGoal = activeGoal is WeightGoal;

        try
        {
            try
            {
                await context.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException ex) when (
                activeGoal is WeightGoal goal &&
                ex.Entries.Count == 1 &&
                ReferenceEquals(ex.Entries[0].Entity, goal))
            {
                context.Entry(goal).State = EntityState.Detached;

                existing = await GetExistingEntryAsync(
                    request.Id, userId, ct);

                if (existing is not null)
                {
                    context.Entry(newWeightEntry).State =
                        EntityState.Detached;

                    return ResolveExistingEntry(existing, request);
                }

                var resolveGoalResult = await ResolveGoalAsync(
                    userId,
                    newWeightEntry.Weight,
                    newWeightEntry.MeasuredAt,
                    ct);

                if (resolveGoalResult is Error error)
                    return error;

                completedGoal = resolveGoalResult is WeightGoal;

                await context.SaveChangesAsync(ct);
            }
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
            newWeightEntry, completedGoal);
    }

    private static Result<LogWeightResponse> ResolveExistingEntry(
        LogWeightResponse existing,
        LogWeightRequest request)
    {
        if (existing.Id == request.Id &&
            existing.MeasuredAt.Date == request.MeasuredAt.UtcDateTime.Date &&
            existing.Weight == request.Weight)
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
        return await context.WeightEntries
            .Where(we =>
                we.FitnessProfileId == userId &&
                we.Id == id)
            .Select(LogWeightResponse.Projection)
            .FirstOrDefaultAsync(ct);
    }

    private async Task<Result<WeightGoal?>> ResolveGoalAsync(
        string userId,
        Weight weight,
        DateTime measuredAt,
        CancellationToken ct)
    {
        var activeGoal = await context.WeightGoals
            .Where(wg =>
                wg.FitnessProfileId == userId &&
                wg.GoalSetAt <= measuredAt &&
                wg.GoalStatus == GoalStatus.InProgress)
            .FirstOrDefaultAsync(ct);
    
        if (activeGoal is null)
            return (WeightGoal?)null;

        var completionResult = activeGoal.ResolveCompletionStatus(weight, measuredAt);

        if (completionResult is Error error)
            return error;

        return activeGoal.GoalStatus == GoalStatus.Reached
            ? activeGoal
            : null;
    }
}