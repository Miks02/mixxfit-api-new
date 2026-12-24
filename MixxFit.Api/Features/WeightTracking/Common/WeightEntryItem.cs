using System.Linq.Expressions;
using MixxFit.Api.Domain.Entities.WeightEntries;

namespace MixxFit.Api.Features.WeightTracking.Common;

public record WeightEntryItem
{
    public Guid Id { get; init; }
    public decimal Weight { get; init; }
    public string? Note { get; init; }
    public DateTime MeasuredAt { get; init; }
    
    public static Expression<Func<WeightEntry, WeightEntryItem>> Projection
        => we => new WeightEntryItem
        {
            Id = we.Id,
            Weight = we.Weight.Value,
            Note = we.Note,
            MeasuredAt = we.MeasuredAt
        };
};