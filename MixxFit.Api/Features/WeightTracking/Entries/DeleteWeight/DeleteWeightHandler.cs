using Microsoft.EntityFrameworkCore;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.WeightEntries;
using MixxFit.Api.Infrastructure.Persistence;

namespace MixxFit.Api.Features.WeightTracking.Entries.DeleteWeight;

public class DeleteWeightHandler(
    AppDbContext context,
    IUserProvider userProvider,
    TimeProvider timeProvider) 
    : IHandler<DeleteWeightRequest, Deleted>
{
    public async Task<Result<Deleted>> HandleAsync(DeleteWeightRequest request, CancellationToken ct = default)
    {
        var userId = userProvider.GetUserId();
        
        try
        {
            var entry = await context.WeightEntries
                    .FirstOrDefaultAsync(we => we.Id == request.Id &&
                                               we.FitnessProfileId == userId, ct);

            if (entry is null)
                return new Deleted();
            
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            var deleteResult = entry.Delete(utcNow);

            if (deleteResult is not Deleted)
                return deleteResult.GetErrorOrThrow();
            
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            var stillExists = await context.WeightEntries
                .AnyAsync(we => we.Id == request.Id && we.FitnessProfileId == userId, ct);
            
            if (!stillExists)
                return new Deleted();
            
            return WeightEntryError.ConcurrencyError();
        }

        return new Deleted();
    }
}