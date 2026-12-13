using AwesomeAssertions;
using MixxFit.Api.Infrastructure.Emails;

namespace MixxFit.UnitTests.Infrastructure.Emails;

public class AuthEmailSenderTests
{
    private const string UserId = "3f2b8c1e-7d4a-4e9b-9c61-2a5d8e0f1b7c";

    #region BuildResetUrl

    [Theory]
    [InlineData("https://app.mixxfit.com")]
    [InlineData("https://app.mixxfit.com/")]
    public void BuildResetUrl_ShouldPointToResetPageWithoutDoubleSlash(string clientUrl)
    {
        var url = AuthEmailSender.BuildResetUrl(clientUrl, UserId, "token");

        url.Should().Be($"https://app.mixxfit.com/reset-password?token=token&userId={UserId}");
    }

    [Fact]
    public void BuildResetUrl_ShouldEncodeReservedCharactersOfTheToken()
    {
        const string token = "CfDJ8+abc/def==&x=1 y";

        var url = new Uri(AuthEmailSender.BuildResetUrl("https://app.mixxfit.com", UserId, token));

        url.Query.Should().NotContain("+").And.NotContain(" ");
        var query = System.Web.HttpUtility.ParseQueryString(url.Query);
        query["token"].Should().Be(token);
        query["userId"].Should().Be(UserId);
    }

    #endregion

    #region DescribeLifetime

    [Theory]
    [InlineData(60, "1 hour")]
    [InlineData(120, "2 hours")]
    [InlineData(1440, "24 hours")]
    [InlineData(30, "30 minutes")]
    [InlineData(1, "1 minute")]
    [InlineData(90, "90 minutes")]
    public void DescribeLifetime_ShouldUseHoursOnlyForWholeHours(int minutes, string expected)
    {
        AuthEmailSender.DescribeLifetime(TimeSpan.FromMinutes(minutes)).Should().Be(expected);
    }

    #endregion
}
