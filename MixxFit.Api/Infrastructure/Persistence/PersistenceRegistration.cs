using Microsoft.EntityFrameworkCore;
using MixxFit.Api.Infrastructure.Persistence.Interceptors;

namespace MixxFit.Api.Infrastructure.Persistence;

public static class PersistenceRegistration
{
    public static void AddPersistence(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddSingleton<AuditInterceptor>();
        
        services.AddDbContext<AppDbContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection"))
                .AddInterceptors(serviceProvider.GetRequiredService<AuditInterceptor>());
            if (environment.IsDevelopment())
            {
                options.EnableSensitiveDataLogging();
                options.EnableDetailedErrors();
            }
        });

        services.AddScoped<DatabaseSeeder>();
    }

    public static async Task MapSeeders(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();

        await context.Database.MigrateAsync();

        await seeder.SeedRolesAsync();
        await seeder.SeedAdminAsync();

        if (app.Environment.IsDevelopment())
        {
            await seeder.SeedCoachAsync();
            await seeder.SeedClientAsync();
        }
    }
}