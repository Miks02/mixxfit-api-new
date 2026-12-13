using Microsoft.Extensions.Options;
using MixxFit.Api.Common.Interfaces;
using Resend;

namespace MixxFit.Api.Infrastructure.Emails;

public static class EmailServicesRegistration
{
    public static void AddEmailServices(this IServiceCollection services)
    {
        services.AddOptions<ResendOptions>()
            .BindConfiguration(ResendOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<WebClientOptions>()
            .BindConfiguration(WebClientOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<ResendClientOptions>()
            .Configure<IOptions<ResendOptions>>((client, resend) =>
            {
                client.ApiToken = resend.Value.ApiToken;
                client.ThrowExceptions = true;
            });

        services.AddHttpClient<IResend, ResendClient>();
        services.AddTransient<IAuthEmailSender, AuthEmailSender>();
    }
}
