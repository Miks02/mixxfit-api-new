using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.Extensions.Hosting;
using MixxFit.Api.Common.Interfaces;
using MixxFit.Api.Infrastructure.BackgroundServices;
using MixxFit.Api.Domain.Entities.RefreshTokens;
using MixxFit.Api.Features.Authentication.LoginMobile;
using MixxFit.Api.Features.Authentication.LoginWeb;
using MixxFit.Api.Infrastructure.Persistence;
using MixxFit.IntegrationTests.Common;
using Npgsql;
using Respawn;
using Testcontainers.PostgreSql;

namespace MixxFit.IntegrationTests;

public class IntegrationTestFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17").Build();

    private Respawner _respawner = null!;
    private NpgsqlConnection _connection = null!;

    /// <summary>
    /// The application clock. It starts at <see cref="TestConstants.StartTime"/>, stands still and moves only through
    /// <c>Time.Advance(...)</c> or <c>Time.SetUtcNow(...)</c>. It cannot go back, so each reset only moves it to the next
    /// whole minute: compute expectations from <c>Time.GetUtcNow()</c>, never from fixed dates.
    /// </summary>
    public FakeTimeProvider Time { get; } = new(TestConstants.StartTime);

    /// <summary>Emails "sent" by the app; cleared by <see cref="ResetDatabaseAsync"/>.</summary>
    public FakeAuthEmailSender Emails { get; } = new();

    /// <summary>Synchronizes concurrent saves for race tests; disarmed by <see cref="ResetDatabaseAsync"/>.</summary>
    public SaveChangesBarrier SaveBarrier { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.UseSetting("ConnectionStrings:DefaultConnection", _db.GetConnectionString());

        builder.UseSetting("JwtConfig:Token", "test-secret-key-that-is-long-enough-1234567890");
        builder.UseSetting("JwtConfig:Issuer", "test");
        builder.UseSetting("JwtConfig:Audience", "test");
        builder.UseSetting("JwtConfig:ExpirationInMinutes", "15");

        builder.UseSetting("RefreshConfig:ExpirationInDays", "7");
        builder.UseSetting("RefreshConfig:MobileExpirationInDays", "30");
        builder.UseSetting("RefreshConfig:RetentionThresholdInDays", "7");
        builder.UseSetting("RefreshConfig:CleanupIntervalInDays", "1");
        builder.UseSetting("RefreshConfig:ReuseGracePeriodInSeconds", "10");

        builder.UseSetting("Seed:Admin:Email", TestConstants.AdminEmail);
        builder.UseSetting("Seed:Admin:Password", TestConstants.AdminPassword);
        builder.UseSetting("Seed:Admin:FirstName", TestConstants.AdminFirstName);
        builder.UseSetting("Seed:Admin:LastName", TestConstants.AdminLastName);

        builder.UseSetting("Web:ClientUrl", "https://web.test");
        builder.UseSetting("Resend:ApiToken", "test-resend-token");
        builder.UseSetting("Resend:EmailSender", "noreply@test.com");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);

            services.AddSingleton<IStartupFilter, TestRemoteIpStartupFilter>();

            // Tests run the cleanup explicitly; a background run could delete tokens while a test moves the clock.
            var cleanupJob = services.Single(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(CleanExpiredTokensJob));
            services.Remove(cleanupJob);

            services.RemoveAll<IAuthEmailSender>();
            services.AddSingleton<IAuthEmailSender>(Emails);

            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(SaveBarrier));
        });
    }

    /// <summary>Header that pins the remote IP of a request, for tests of the per-IP rate limiters.</summary>
    public const string RemoteIpHeader = "X-Test-Remote-Ip";

    /// <summary>
    /// TestServer requests have no remote IP, so every request would share one rate limit partition and tests
    /// would start failing with 429. Each request gets a unique IP instead, unless it sets <see cref="RemoteIpHeader"/>.
    /// </summary>
    private sealed class TestRemoteIpStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = context.Request.Headers.TryGetValue(RemoteIpHeader, out var ip)
                    ? IPAddress.Parse(ip.ToString())
                    : new IPAddress(Guid.NewGuid().ToByteArray());

                return nextMiddleware(context);
            });

            next(app);
        };
    }

    public async ValueTask InitializeAsync()
    {
        await _db.StartAsync();

        // Builds the host, which applies migrations and seeds roles and the admin.
        _ = Services;

        _connection = new NpgsqlConnection(_db.GetConnectionString());
        await _connection.OpenAsync();

        _respawner = await Respawner.CreateAsync(_connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public"],
            TablesToIgnore = ["__EFMigrationsHistory"]
        });
    }

    /// <summary>
    /// Empties every table and seeds roles and the admin again, so each test starts from the same state.
    /// Also moves the clock to the next whole minute: a previous test may have left it at a sub-microsecond value,
    /// which Postgres (microseconds) and JWT <c>exp</c> (seconds) would round and so make boundary checks order dependent.
    /// </summary>
    public async Task ResetDatabaseAsync()
    {
        var now = Time.GetUtcNow();
        Time.SetUtcNow(new DateTimeOffset(now.Ticks - now.Ticks % TimeSpan.TicksPerMinute, TimeSpan.Zero).AddMinutes(1));

        Emails.Reset();
        SaveBarrier.Reset();
        await _respawner.ResetAsync(_connection);

        await using var scope = Services.CreateAsyncScope();
        var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();

        await seeder.SeedRolesAsync();
        await seeder.SeedAdminAsync();
    }

    /// <summary>Client that keeps cookies between requests. HTTPS is required because auth cookies are Secure.</summary>
    public HttpClient CreateHttpsClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = true
    });

    /// <summary>Logs in through <c>/auth/login</c>; the returned client carries the auth cookies.</summary>
    public async Task<(HttpClient Client, LoginWebResponse Login)> CreateWebClientAsync(string email, string password)
    {
        var client = CreateHttpsClient();

        var response = await client.PostAsJsonAsync("/auth/login", new { email, password }, HttpResponseExtensions.JsonOptions);
        response.EnsureSuccessStatusCode();

        var login = (await response.Content.ReadFromJsonAsync<LoginWebResponse>(HttpResponseExtensions.JsonOptions))!;

        return (client, login);
    }

    /// <summary>Logs in through <c>/auth/mobile/login</c>; the returned client sends the access token as a bearer header.</summary>
    public async Task<(HttpClient Client, LoginMobileResponse Login)> CreateMobileClientAsync(
        string email,
        string password,
        MobilePlatform platform = MobilePlatform.Android)
    {
        var client = CreateHttpsClient();

        var response = await client.PostAsJsonAsync("/auth/mobile/login",
            new { email, password, deviceName = TestConstants.MobileDeviceName, platform },
            HttpResponseExtensions.JsonOptions);
        response.EnsureSuccessStatusCode();

        var login = (await response.Content.ReadFromJsonAsync<LoginMobileResponse>(HttpResponseExtensions.JsonOptions))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);

        return (client, login);
    }

    public Task<(HttpClient Client, LoginWebResponse Login)> CreateAdminWebClientAsync()
        => CreateWebClientAsync(TestConstants.AdminEmail, TestConstants.AdminPassword);

    public Task<(HttpClient Client, LoginMobileResponse Login)> CreateAdminMobileClientAsync()
        => CreateMobileClientAsync(TestConstants.AdminEmail, TestConstants.AdminPassword);

    public override async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
        await base.DisposeAsync();
        await _db.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}
