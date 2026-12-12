using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Domain.Entities.Users;
using MixxFit.Api.Infrastructure.Persistence;

namespace MixxFit.Api.Infrastructure.Security;

public static class SecurityRegistration
{
    public static void AddSecurity(this IServiceCollection services)
    {
        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<RefreshTokenOptions>()
            .BindConfiguration(RefreshTokenOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate(o => o.MobileExpirationInDays >= o.ExpirationInDays,
                $"{RefreshTokenOptions.SectionName}:MobileExpirationInDays must be greater than or equal to ExpirationInDays.")
            .ValidateOnStart();

        services.AddOptions<AuthCookieOptions>()
            .BindConfiguration(AuthCookieOptions.SectionName)
            .Validate(o => string.IsNullOrWhiteSpace(o.Domain)
                           || Uri.CheckHostName(o.Domain.TrimStart('.')) == UriHostNameType.Dns,
                $"{AuthCookieOptions.SectionName}:Domain must be a host name like '.mixxfit.com' (no scheme, port or path).")
            .ValidateOnStart();

        services.AddIdentity<User, IdentityRole>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequireDigit = false;
                options.Password.RequiredLength = 8;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.SignIn.RequireConfirmedEmail = false;
                options.SignIn.RequireConfirmedAccount = false;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        services.Configure<DataProtectionTokenProviderOptions>(options =>
        {
            options.TokenLifespan = TimeSpan.FromHours(1);
        });

        services.Configure<IdentityOptions>(options =>
        {
            options.Tokens.ChangeEmailTokenProvider = TokenOptions.DefaultEmailProvider;
        });
        
        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;

                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ClockSkew = TimeSpan.Zero,
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Token))
                };

                bearer.Events = new JwtBearerEvents
                {
                    OnMessageReceived = ctx =>
                    {
                        ctx.Request.Cookies.TryGetValue(AuthCookies.AccessToken, out var accessToken);
                        if (!string.IsNullOrWhiteSpace(accessToken))
                            ctx.Token = accessToken;
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorization(options =>
        {
            options.AddPolicy("Admin", policy => policy.RequireRole("Admin"));
            options.AddPolicy("Client", policy => policy.RequireRole("Client"));
        });

        
        services.AddScoped<IUserProvider, UserProvider>();
        services.AddScoped<ICookieProvider, CookieProvider>();
        services.AddScoped<ITokenService, TokenService>();
    }
}