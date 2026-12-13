using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MixxFit.Api.Domain.Entities.RefreshTokens;
using MixxFit.Api.Domain.Entities.Users;
using MixxFit.Api.Infrastructure.Persistence;
using MixxFit.IntegrationTests.Common;

namespace MixxFit.IntegrationTests.Features.Authentication;

public static class AuthTestUtilities
{
    public const string DesktopChromeUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36";

    public static async Task<User> GetUserAsync(this IntegrationTestFactory factory, string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await context.Users
            .AsNoTracking()
            .SingleAsync(u => u.NormalizedEmail == email.ToUpperInvariant());
    }

    public static async Task<List<RefreshToken>> GetRefreshTokensAsync(this IntegrationTestFactory factory, string userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await context.RefreshTokens
            .AsNoTracking()
            .Where(rt => rt.UserId == userId)
            .ToListAsync();
    }

    public static int GetMaxFailedAccessAttempts(this IntegrationTestFactory factory)
        => factory.Services.GetRequiredService<IOptions<IdentityOptions>>().Value.Lockout.MaxFailedAccessAttempts;

    public static async Task<HttpValidationProblemDetails> ReadValidationProblemAsync(this HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(HttpResponseExtensions.JsonOptions))!;
}
