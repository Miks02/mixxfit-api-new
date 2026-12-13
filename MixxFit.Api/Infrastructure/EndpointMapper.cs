using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Infrastructure.Filters;

namespace MixxFit.Api.Infrastructure;

public static class EndpointMapper
{
    public static void MapEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/")
            .RequireAuthorization()
            .AddEndpointFilter<ValidationFilter>()
            .AddEndpointFilter<ProblemDetailsFilter>()
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        var endpointTypes = typeof(Program).Assembly
            .GetTypes()
            .Where(t => !t.IsAbstract && t.IsClass && typeof(IEndpoint).IsAssignableFrom(t));

        foreach (var endpoint in endpointTypes)
        {
            var instance = Activator.CreateInstance(endpoint) as IEndpoint;
            instance?.MapEndpoint(group);
        }
    }
}