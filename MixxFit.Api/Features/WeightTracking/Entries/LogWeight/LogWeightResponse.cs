using System.Linq.Expressions;
using MixxFit.Api.Domain.Entities.WeightEntries;

namespace MixxFit.Api.Features.WeightTracking.Entries.LogWeight;

public record LogWeightResponse
{
    public Guid Id { get; init; }
    public decimal Weight { get; init; }
    public DateTime MeasuredAt { get; init; }
    public string? Note { get; init; }
    public uint Version { get; init; }
    public bool CompletedGoal { get; init; }
    public Guid? CompletedGoalId { get; init; }

    public static LogWeightResponse MapToResponse(WeightEntry we, Guid? completedGoalId = null)
    {
        return new LogWeightResponse
        {
            Id = we.Id,
            Weight = we.Weight.Value,
            MeasuredAt = we.MeasuredAt,
            Note = we.Note,
            Version = we.Version,
            CompletedGoal = completedGoalId is not null,
            CompletedGoalId = completedGoalId
        };
    }
    
    public static readonly Expression<Func<WeightEntry, LogWeightResponse>>
        Projection = we => new LogWeightResponse
        {
            Id = we.Id,
            Weight = we.Weight.Value,
            MeasuredAt = we.MeasuredAt,
            Note = we.Note,
            Version = we.Version
        };
    
    private static readonly Func<WeightEntry, LogWeightResponse> Mapper = Projection.Compile();

};