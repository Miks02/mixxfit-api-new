using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Infrastructure.BackgroundServices;
using MixxFit.Api.Infrastructure.Decorators;
using MixxFit.Api.Infrastructure.Emails;
using MixxFit.Api.Infrastructure.Exceptions.Handlers;
using MixxFit.Api.Infrastructure.Persistence;
using MixxFit.Api.Infrastructure.ProblemDetails;
using MixxFit.Api.Infrastructure.RateLimiting;
using MixxFit.Api.Infrastructure.Security;
using MixxFit.Api.Infrastructure.Utility;
using UAParser;

namespace MixxFit.Api.Infrastructure;

public static class InfrastructureRegistration
{
    public static void AddInfrastructure(this IServiceCollection services, IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSecurity(environment);
        services.AddHttpContextAccessor();
        services.AddUtility();
        services.AddOpenApi();
        services.AddCustomProblemDetails();
        services.AddGlobalRateLimiter();
        services.AddAuthRateLimiter();
        services.AddForgotPasswordRateLimiter();
        services.AddEmailServices();
        services.AddHostedService<CleanExpiredTokensJob>();
        services.AddExceptionHandler<UnauthorizedAccessExceptionHandler>();
        services.AddExceptionHandler<TokensRevokedExceptionHandler>();
        services.AddExceptionHandler<RefreshTokenReuseExceptionHandler>();
        services.AddExceptionHandler<SecurityDbUpdateExceptionHandler>();
        services.AddExceptionHandler<AmazonS3ExceptionHandler>();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddValidatorsFromAssemblyContaining<Program>();
        services.AddSingleton(Parser.GetDefault(new ParserOptions { UseCompiledRegex = true }));
        services.AddPersistence(configuration, environment);
        services.AddHandlers();
        services.AddDecorators();
        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        });
    }

    private static void AddHandlers(this IServiceCollection services)
    {
        services.Scan(scan => scan.FromAssemblyOf<Program>()
            .AddClasses(classes => classes.AssignableTo(typeof(IHandler<,>)))
            .AsImplementedInterfaces()
            .WithScopedLifetime());
    }
}