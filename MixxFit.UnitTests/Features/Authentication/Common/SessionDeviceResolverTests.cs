using AwesomeAssertions;
using MixxFit.Api.Features.Authentication.Common;
using UAParser;

namespace MixxFit.UnitTests.Features.Authentication.Common;

public class SessionDeviceResolverTests
{
    // The same parser the API registers; it is a real object, not a mock.
    private static readonly Parser UaParser = Parser.GetDefault();

    private static SessionDevice Resolve(string userAgent) => SessionDeviceResolver.Resolve(UaParser.Parse(userAgent));

    #region Tablet

    [Theory]
    [InlineData("Mozilla/5.0 (iPad; CPU OS 17_4 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.4 Mobile/15E148 Safari/604.1")]
    [InlineData("Mozilla/5.0 (Linux; Android 9; KFTRWI) AppleWebKit/537.36 (KHTML, like Gecko) Silk/120.4.1 like Chrome/120.0.6099.230 Safari/537.36")]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64; Tablet PC 2.0) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36")]
    public void Resolve_TabletUserAgent_ShouldReturnTablet(string userAgent)
    {
        Resolve(userAgent).Should().Be(SessionDevice.Tablet);
    }

    [Fact]
    public void Resolve_AndroidWithoutMobileToken_ShouldReturnTablet()
    {
        // Android tablets omit "Mobile"; phones include it.
        const string galaxyTab = "Mozilla/5.0 (Linux; Android 13; SM-X710) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36";

        Resolve(galaxyTab).Should().Be(SessionDevice.Tablet);
    }

    [Fact]
    public void Resolve_TabletCheck_ShouldWinOverMobileTokens()
    {
        // An iPad UA also contains "Mobile/"; it must still count as a tablet.
        const string iPad = "Mozilla/5.0 (iPad; CPU OS 16_6 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Mobile/15E148";

        Resolve(iPad).Should().Be(SessionDevice.Tablet);
    }

    #endregion

    #region Mobile

    [Theory]
    [InlineData("Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Mobile Safari/537.36")]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 17_4 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.4 Mobile/15E148 Safari/604.1")]
    [InlineData("Mozilla/5.0 (Windows Phone 10.0; Android 6.0.1; Microsoft; Lumia 950) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/52.0.2743.116 Mobile Safari/537.36 Edge/15.15063")]
    [InlineData("Mozilla/5.0 (Mobile; rv:48.0) Gecko/48.0 Firefox/48.0 KAIOS/2.5")]
    public void Resolve_PhoneUserAgent_ShouldReturnMobile(string userAgent)
    {
        Resolve(userAgent).Should().Be(SessionDevice.Mobile);
    }

    [Fact]
    public void Resolve_AndroidMobileTokenInDifferentCase_ShouldReturnMobile()
    {
        const string userAgent = "Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 MOBILE Safari/537.36";

        Resolve(userAgent).Should().Be(SessionDevice.Mobile);
    }

    [Fact]
    public void Resolve_IosAppWithoutBrowserTokens_ShouldReturnMobile()
    {
        // Typical native HTTP client UA: no "Mobile" token, the OS alone decides.
        const string userAgent = "MixxFit/1.0 (iPhone; iOS 17.4; Scale/3.00)";

        Resolve(userAgent).Should().Be(SessionDevice.Mobile);
    }

    #endregion

    #region Desktop

    [Theory]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36")]
    [InlineData("Mozilla/5.0 (Macintosh; Intel Mac OS X 14_5) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.5 Safari/605.1.15")]
    [InlineData("Mozilla/5.0 (X11; Linux x86_64; rv:127.0) Gecko/20100101 Firefox/127.0")]
    [InlineData("Mozilla/5.0 (X11; CrOS x86_64 15886.0.0) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36")]
    public void Resolve_DesktopBrowser_ShouldReturnDesktop(string userAgent)
    {
        Resolve(userAgent).Should().Be(SessionDevice.Desktop);
    }

    [Theory]
    [InlineData("Unknown")]
    [InlineData("")]
    [InlineData("curl/8.6.0")]
    [InlineData("PostmanRuntime/7.39.0")]
    public void Resolve_UnrecognizedOrNonBrowserUserAgent_ShouldFallBackToDesktop(string userAgent)
    {
        // "Unknown" is what the API stores when the request had no User-Agent.
        Resolve(userAgent).Should().Be(SessionDevice.Desktop);
    }

    #endregion
}
