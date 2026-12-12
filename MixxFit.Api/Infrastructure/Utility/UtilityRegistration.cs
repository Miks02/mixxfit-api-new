using MixxFit.Api.Common.Interfaces;

namespace MixxFit.Api.Infrastructure.Utility;

public static class UtilityRegistration
{
    public static void AddUtility(this IServiceCollection services)
    {
        services.AddScoped<IUserClock, UserClock>();
    }
}