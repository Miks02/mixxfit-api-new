using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.Json;
using MixxFit.Api.Infrastructure.ProblemDetails;
using UAParser;

namespace MixxFit.Api.Infrastructure;

public static class InfrastructureRegistration
{
    public static void AddInfrastructure(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddOpenApi(); 
        services.AddCustomProblemDetails();
        services.AddSingleton(Parser.GetDefault(new ParserOptions { UseCompiledRegex = true }));
        
        services.Configure<JsonOptions>(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
    }
    
}