using Microsoft.AspNetCore.Mvc;

namespace MixxFit.IntegrationTests.Common;

public record EndpointResponse<TData>(HttpResponseMessage Response, TData? Data, ProblemDetails? ProblemDetails)
    where TData : class;

public record EndpointResponse(HttpResponseMessage Response, ProblemDetails? ProblemDetails);
