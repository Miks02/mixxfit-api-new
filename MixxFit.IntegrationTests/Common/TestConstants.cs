namespace MixxFit.IntegrationTests.Common;

public static class TestConstants
{
    public const string AdminEmail = "admin@test.com";
    public const string AdminPassword = "AdminPassword123";
    public const string AdminFirstName = "Admin";
    public const string AdminLastName = "Test";

    public const string ClientEmail = "client@test.com";
    public const string ClientPassword = "ClientPassword123";
    public const string ClientFirstName = "Client";
    public const string ClientLastName = "Test";

    public const string MobileDeviceName = "Test Device";

    // Far in the future on purpose: HttpClient's CookieContainer checks cookie expiry against the real clock
    // and drops cookies that look expired, so fake time must never be behind it.
    public static readonly DateTimeOffset StartTime = new(2100, 1, 1, 12, 0, 0, TimeSpan.Zero);
}
