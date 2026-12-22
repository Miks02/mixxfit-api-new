using Microsoft.EntityFrameworkCore;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Pagination;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.WeightEntries;
using MixxFit.Api.Infrastructure.Persistence;

namespace MixxFit.Api.Features.WeightTracking.Entries.GetWeightHistory;

public class GetWeightHistoryHandler(
    AppDbContext context,
    IUserProvider userProvider)
    : IHandler<GetWeightHistoryRequest, CursorPage<GetWeightHistoryResponse>>
{
    public async Task<Result<CursorPage<GetWeightHistoryResponse>>> HandleAsync(GetWeightHistoryRequest request, CancellationToken ct = default)
    {
        var limit = Cursor.ClampLimit(request.Limit);

        var userId = userProvider.GetUserId();

        var query = context.WeightEntries
            .Where(we => we.FitnessProfileId == userId)
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Cursor))
        {
            var c = Cursor.Decode(request.Cursor);

            if (c is null)
                return PageError.InvalidLimit();

            query = query.Where(we => we.MeasuredAt < c.CreatedAt ||
                                      (we.MeasuredAt == c.CreatedAt && we.Id < c.Id));

        }

        var items = await query
            .OrderByDescending(we => we.MeasuredAt)
            .ThenByDescending(we => we.Id)
            .Select(we => new GetWeightHistoryResponse
            {
                Id = we.Id,
                Weight = we.Weight.Value,
                Note = we.Note,
                MeasuredAt = we.MeasuredAt
            })
            .Take(limit + 1)
            .ToListAsync(ct);

        string? next = null;
        if (items.Count > limit)
        {
            items.RemoveAt(limit);
            var last = items[^1];
            next = new Cursor(last.MeasuredAt, last.Id).Encode();

        }


        return new CursorPage<GetWeightHistoryResponse>(items, next);
    }
};
