using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Common.Interfaces;

public interface IHandler<in TRequest, TResponse>
{
    Task<Result<TResponse>> HandleAsync(TRequest request, CancellationToken ct = default);
}