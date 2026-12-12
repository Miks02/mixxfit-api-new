using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Http.Json;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Infrastructure.Decorators;
using MixxFit.Api.Infrastructure.ProblemDetails;
using UAParser;

namespace MixxFit.Api.Infrastructure;

public static class InfrastructureRegistration
{
    public static void AddInfrastructure(this IServiceCollection services)
    {
        services.AddAuthentication();
        services.AddAuthorization();
        services.AddHttpContextAccessor();
        services.AddOpenApi(); 
        services.AddCustomProblemDetails();
        services.AddValidatorsFromAssemblyContaining<Program>();
        services.AddSingleton(Parser.GetDefault(new ParserOptions { UseCompiledRegex = true }));
        //services.AddHandlers();
        //services.AddDecorators();
        services.Configure<JsonOptions>(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
    }

    private static void AddHandlers(this IServiceCollection services)
    {
        services.Scan(scan => scan.FromAssemblyOf<Program>()
            .AddClasses(classes => classes.AssignableTo(typeof(IHandler<,>)))
            .AsImplementedInterfaces()
            .WithScopedLifetime()); 
    }
    
}