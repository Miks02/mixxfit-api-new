using Microsoft.EntityFrameworkCore;
using MixxFit.Api.Infrastructure.Persistence.Interceptors;

namespace MixxFit.Api.Infrastructure.Persistence;

public static class PersistenceRegistration
{
    public static void AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<AuditInterceptor>();
        
        services.AddDbContext<AppDbContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection"))
                .AddInterceptors(serviceProvider.GetRequiredService<AuditInterceptor>());
            if(configuration.GetValue<string>("Environment") == "Development")
            {
                options.EnableSensitiveDataLogging();
                options.EnableDetailedErrors();
            }
        });
    }
}