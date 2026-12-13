using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.Users;
using MixxFit.Api.Infrastructure.Security;

namespace MixxFit.Api.Infrastructure.Persistence;

public class DatabaseSeeder(
    RoleManager<IdentityRole> roleManager,
    UserManager<User> userManager,
    AppDbContext context,
    IOptions<AdminSeedOptions> adminOptions,
    IOptions<CoachSeedOptions> coachOptions,
    IOptions<ClientSeedOptions> clientOptions,
    ILogger<DatabaseSeeder> logger)
{
    public async Task SeedRolesAsync()
    {
        var existingRoles = await roleManager.Roles.Select(r => r.Name!).ToListAsync();
        List<string> createdRoles = [];

        foreach (var role in UserRoles.All.Except(existingRoles))
        {
            var result = await roleManager.CreateAsync(new IdentityRole(role));
            result.EnsureSucceeded($"Failed to create role '{role}'");
            createdRoles.Add(role);
        }

        if (createdRoles.Count == 0)
        {
            logger.LogInformation("No new roles were created, all predefined roles already exist");
            return;
        }

        logger.LogInformation("Created roles: {Roles}", string.Join(", ", createdRoles));
    }

    public Task SeedAdminAsync() => SeedUserAsync(adminOptions.Value, UserRoles.Admin, User.CreateAdmin);

    public Task SeedCoachAsync() => SeedUserAsync(coachOptions.Value, UserRoles.Coach, User.CreateCoach);

    public Task SeedClientAsync() => SeedUserAsync(clientOptions.Value, UserRoles.Client, User.CreateClient);

    private async Task SeedUserAsync(
        SeedUserOptions options,
        string role,
        Func<string, string, string, Result<User>> createUser)
    {
        var email = options.Email.Trim();
        var existingUser = await userManager.FindByEmailAsync(email);

        if (existingUser is not null)
        {
            if (!await userManager.IsInRoleAsync(existingUser, role))
                throw new InvalidOperationException(
                    $"A user with email '{email}' already exists and is not in the '{role}' role.");

            logger.LogInformation("{Role} with email '{Email}' already exists, skipping creation", role, email);
            return;
        }

        var user = createUser(options.FirstName, options.LastName, email) switch
        {
            User created => created,
            Error error => throw new InvalidOperationException(
                $"Invalid seed data for {role} '{email}': {error.Description}")
        };
        
        await using var transaction = await context.Database.BeginTransactionAsync();

        (await userManager.CreateAsync(user, options.Password)).EnsureSucceeded($"Failed to create {role} '{email}'");
        (await userManager.AddToRoleAsync(user, role)).EnsureSucceeded($"Failed to add '{email}' to the '{role}' role");

        await transaction.CommitAsync();

        logger.LogInformation("{Role} with email '{Email}' has been created successfully", role, email);
    }
}
