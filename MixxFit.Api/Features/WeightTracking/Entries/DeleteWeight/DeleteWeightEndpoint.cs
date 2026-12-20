using Microsoft.AspNetCore.Mvc;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Features.WeightTracking.Entries.DeleteWeight;

public class DeleteWeightEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("/weight-tracking/entries/{id:guid}", async (
                Guid id,
                IHandler<DeleteWeightRequest, Deleted> handler,
                CancellationToken ct) =>
            {
                var result = await handler.HandleAsync(new DeleteWeightRequest { Id = id }, ct);
                return result.ToNoContent();
            })
            .WithTags("Weight Tracking")
            .ProducesProblem(StatusCodes.Status409Conflict);
        
    }
}