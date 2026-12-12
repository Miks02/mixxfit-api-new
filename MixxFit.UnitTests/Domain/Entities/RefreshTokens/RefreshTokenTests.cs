using AwesomeAssertions;
using MixxFit.Api.Domain.Entities.RefreshTokens;

namespace MixxFit.UnitTests.Domain.Entities.RefreshTokens;

public class RefreshTokenTests
{
    private const string UserId = "user-123";
    private const string UserIp = "192.168.1.10";
    private const string NewIp = "10.0.0.5";
    private const string UserAgent = "Mozilla/5.0 (X11; Linux x86_64)";
    private const string DeviceName = "Pixel 9";

    private static readonly string TokenHash = RefreshToken.HashToken("refresh-token");
    private static readonly string NewTokenHash = RefreshToken.HashToken("new-refresh-token");
    private static readonly Guid SessionId = RefreshToken.GenerateSessionId();

    private static readonly DateTime Now = new(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ExpiresAt = Now.AddDays(14);
    private static readonly DateTime NewExpiresAt = Now.AddDays(20);

    private static RefreshToken CreateWeb(
        string? tokenHash = null,
        string userId = UserId,
        Guid? sessionId = null,
        string userAgent = UserAgent,
        string userIp = UserIp,
        DateTime? expiresAt = null)
        => RefreshToken.CreateForWeb(tokenHash ?? TokenHash, userId, sessionId ?? SessionId, userAgent, userIp, expiresAt ?? ExpiresAt);

    private static RefreshToken CreateMobile(string deviceName = DeviceName, MobilePlatform platform = MobilePlatform.Android)
        => RefreshToken.CreateForMobile(TokenHash, UserId, SessionId, UserAgent, UserIp, ExpiresAt, deviceName, platform);

    #region CreateForWeb

    [Fact]
    public void CreateForWeb_ShouldMapProvidedValues()
    {
        var token = CreateWeb();

        token.TokenHash.Should().Be(TokenHash);
        token.UserId.Should().Be(UserId);
        token.SessionId.Should().Be(SessionId);
        token.UserAgent.Should().Be(UserAgent);
        token.CreatedByIp.Should().Be(UserIp);
        token.ExpiresAt.Should().Be(ExpiresAt);
    }

    [Fact]
    public void CreateForWeb_ShouldBeWebClientWithoutDeviceData()
    {
        var token = CreateWeb();

        token.ClientType.Should().Be(ClientType.Web);
        token.DeviceName.Should().BeNull();
        token.Platform.Should().BeNull();
    }

    [Fact]
    public void CreateForWeb_ShouldStartActiveAndNotRotated()
    {
        var token = CreateWeb();

        token.RevokedAt.Should().BeNull();
        token.ReplacedByTokenHash.Should().BeNull();
        token.WasRotated.Should().BeFalse();
        token.IsActive(Now).Should().BeTrue();
    }

    [Fact]
    public void CreateForWeb_ShouldGenerateVersion7Id()
    {
        var token = CreateWeb();

        token.Id.Should().NotBe(Guid.Empty);
        token.Id.Version.Should().Be(7);
    }

    [Fact]
    public void CreateForWeb_ShouldGenerateUniqueIds()
    {
        CreateWeb().Id.Should().NotBe(CreateWeb().Id);
    }

    [Fact]
    public void CreateForWeb_ShouldLeaveAuditFieldsToInterceptor()
    {
        var token = CreateWeb();

        token.CreatedAt.Should().Be(default);
        token.UpdatedAt.Should().BeNull();
    }

    #endregion

    #region CreateForMobile

    [Theory]
    [InlineData(MobilePlatform.Android)]
    [InlineData(MobilePlatform.Ios)]
    public void CreateForMobile_ShouldBeMobileClientWithDeviceData(MobilePlatform platform)
    {
        var token = CreateMobile(platform: platform);

        token.ClientType.Should().Be(ClientType.Mobile);
        token.DeviceName.Should().Be(DeviceName);
        token.Platform.Should().Be(platform);
    }

    [Fact]
    public void CreateForMobile_ShouldTrimDeviceName()
    {
        CreateMobile(deviceName: $"  {DeviceName}\t").DeviceName.Should().Be(DeviceName);
    }

    [Fact]
    public void CreateForMobile_WithDeviceNameAtMaxLength_ShouldKeepIt()
    {
        var deviceName = new string('d', RefreshTokenConstants.MaxDeviceNameLength);

        CreateMobile(deviceName: deviceName).DeviceName.Should().Be(deviceName);
    }

    [Fact]
    public void CreateForMobile_WithTooLongDeviceName_ShouldTruncateToMaxLength()
    {
        var deviceName = new string('d', RefreshTokenConstants.MaxDeviceNameLength + 50);

        CreateMobile(deviceName: deviceName).DeviceName.Should().HaveLength(RefreshTokenConstants.MaxDeviceNameLength);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateForMobile_WithBlankDeviceName_ShouldThrow(string? deviceName)
    {
        var act = () => CreateMobile(deviceName: deviceName!);

        act.Should().Throw<ArgumentException>().WithParameterName("deviceName");
    }

    #endregion

    #region Shared invariants

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankTokenHash_ShouldThrow(string? tokenHash)
    {
        var act = () => RefreshToken.CreateForWeb(tokenHash!, UserId, SessionId, UserAgent, UserIp, ExpiresAt);

        act.Should().Throw<ArgumentException>().WithParameterName("tokenHash");
    }

    [Theory]
    [InlineData(43)]
    [InlineData(45)]
    [InlineData(88)]
    public void Create_WithTokenHashOfWrongLength_ShouldThrow(int length)
    {
        var act = () => CreateWeb(tokenHash: new string('a', length));

        act.Should().Throw<ArgumentException>().WithParameterName("tokenHash");
    }

    [Fact]
    public void Create_WithRawTokenInsteadOfHash_ShouldThrow()
    {
        var act = () => CreateWeb(tokenHash: RefreshToken.CreateRawToken());

        act.Should().Throw<ArgumentException>().WithParameterName("tokenHash");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankUserId_ShouldThrow(string? userId)
    {
        var act = () => CreateWeb(userId: userId!);

        act.Should().Throw<ArgumentException>().WithParameterName("userId");
    }

    [Fact]
    public void Create_WithEmptySessionId_ShouldThrow()
    {
        var act = () => CreateWeb(sessionId: Guid.Empty);

        act.Should().Throw<ArgumentException>().WithParameterName("sessionId");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankUserAgent_ShouldStoreUnknown(string? userAgent)
    {
        CreateWeb(userAgent: userAgent!).UserAgent.Should().Be("Unknown");
    }

    [Fact]
    public void Create_WithUserAgentAtMaxLength_ShouldKeepIt()
    {
        var userAgent = new string('u', RefreshTokenConstants.MaxUserAgentLength);

        CreateWeb(userAgent: userAgent).UserAgent.Should().Be(userAgent);
    }

    [Fact]
    public void Create_WithTooLongUserAgent_ShouldTruncateToMaxLength()
    {
        var userAgent = new string('u', RefreshTokenConstants.MaxUserAgentLength * 4);

        CreateWeb(userAgent: userAgent).UserAgent.Should().HaveLength(RefreshTokenConstants.MaxUserAgentLength);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankIp_ShouldStoreUnknown(string? userIp)
    {
        CreateWeb(userIp: userIp!).CreatedByIp.Should().Be("Unknown");
    }

    [Fact]
    public void Rotate_WithBlankIp_ShouldStoreUnknownOnSuccessor()
    {
        var successor = CreateWeb().Rotate(NewTokenHash, "", Now, NewExpiresAt);

        successor.CreatedByIp.Should().Be("Unknown");
    }

    [Fact]
    public void Create_WithIpv6Address_ShouldKeepIt()
    {
        const string ipv6 = "2001:0db8:85a3:0000:0000:8a2e:0370:7334";

        CreateWeb(userIp: ipv6).CreatedByIp.Should().Be(ipv6);
    }

    [Fact]
    public void Create_WithTooLongIp_ShouldTruncateToMaxLength()
    {
        var userIp = new string('1', RefreshTokenConstants.MaxIpLength + 10);

        CreateWeb(userIp: userIp).CreatedByIp.Should().HaveLength(RefreshTokenConstants.MaxIpLength);
    }

    #endregion

    #region IsActive

    [Fact]
    public void IsActive_BeforeExpiration_ShouldBeTrue()
    {
        CreateWeb().IsActive(ExpiresAt.AddTicks(-1)).Should().BeTrue();
    }

    [Fact]
    public void IsActive_AtExactExpiration_ShouldBeFalse()
    {
        CreateWeb().IsActive(ExpiresAt).Should().BeFalse();
    }

    [Fact]
    public void IsActive_AfterExpiration_ShouldBeFalse()
    {
        CreateWeb().IsActive(ExpiresAt.AddDays(1)).Should().BeFalse();
    }

    [Fact]
    public void IsActive_WhenRevokedBeforeExpiration_ShouldBeFalse()
    {
        var token = CreateWeb();

        token.Revoke(Now);

        token.IsActive(Now.AddMinutes(1)).Should().BeFalse();
    }

    #endregion

    #region Revoke

    [Fact]
    public void Revoke_ShouldSetRevokedAt()
    {
        var token = CreateWeb();

        token.Revoke(Now);

        token.RevokedAt.Should().Be(Now);
    }

    [Fact]
    public void Revoke_WithoutReplacement_ShouldNotCountAsRotation()
    {
        var token = CreateWeb();

        token.Revoke(Now);

        token.ReplacedByTokenHash.Should().BeNull();
        token.WasRotated.Should().BeFalse();
    }

    [Fact]
    public void Revoke_WithReplacement_ShouldCountAsRotation()
    {
        var token = CreateWeb();

        token.Revoke(Now, NewTokenHash);

        token.ReplacedByTokenHash.Should().Be(NewTokenHash);
        token.WasRotated.Should().BeTrue();
    }

    [Fact]
    public void Revoke_WhenAlreadyRevoked_ShouldKeepOriginalRevocationTime()
    {
        var token = CreateWeb();
        token.Revoke(Now);

        token.Revoke(Now.AddHours(1));

        token.RevokedAt.Should().Be(Now);
    }

    [Fact]
    public void Revoke_AfterRotation_ShouldKeepReplacementHashForReuseDetection()
    {
        var token = CreateWeb();
        token.Rotate(NewTokenHash, NewIp, Now, NewExpiresAt);

        token.Revoke(Now.AddMinutes(5));

        token.ReplacedByTokenHash.Should().Be(NewTokenHash);
        token.WasRotated.Should().BeTrue();
        token.RevokedAt.Should().Be(Now);
    }

    [Fact]
    public void Revoke_WhenAlreadyRevokedWithoutReplacement_ShouldNotTurnIntoRotation()
    {
        var token = CreateWeb();
        token.Revoke(Now);

        token.Revoke(Now.AddMinutes(1), NewTokenHash);

        token.ReplacedByTokenHash.Should().BeNull();
        token.WasRotated.Should().BeFalse();
    }

    #endregion

    #region Rotate

    [Fact]
    public void Rotate_ShouldRevokeCurrentAndLinkItToSuccessor()
    {
        var current = CreateWeb();

        var successor = current.Rotate(NewTokenHash, NewIp, Now, NewExpiresAt);

        current.RevokedAt.Should().Be(Now);
        current.ReplacedByTokenHash.Should().Be(successor.TokenHash);
        current.WasRotated.Should().BeTrue();
        current.IsActive(Now).Should().BeFalse();
    }

    [Fact]
    public void Rotate_ShouldReturnActiveSuccessorWithNewValues()
    {
        var current = CreateWeb();

        var successor = current.Rotate(NewTokenHash, NewIp, Now, NewExpiresAt);

        successor.TokenHash.Should().Be(NewTokenHash);
        successor.CreatedByIp.Should().Be(NewIp);
        successor.ExpiresAt.Should().Be(NewExpiresAt);
        successor.Id.Should().NotBe(current.Id);
        successor.RevokedAt.Should().BeNull();
        successor.WasRotated.Should().BeFalse();
        successor.IsActive(Now).Should().BeTrue();
    }

    [Fact]
    public void Rotate_ShouldKeepSessionAndClientDataOfWebToken()
    {
        var current = CreateWeb();

        var successor = current.Rotate(NewTokenHash, NewIp, Now, NewExpiresAt);

        successor.UserId.Should().Be(current.UserId);
        successor.SessionId.Should().Be(current.SessionId);
        successor.ClientType.Should().Be(ClientType.Web);
        successor.UserAgent.Should().Be(current.UserAgent);
        successor.DeviceName.Should().BeNull();
        successor.Platform.Should().BeNull();
    }

    [Fact]
    public void Rotate_ShouldKeepSessionAndDeviceDataOfMobileToken()
    {
        var current = CreateMobile(platform: MobilePlatform.Ios);

        var successor = current.Rotate(NewTokenHash, NewIp, Now, NewExpiresAt);

        successor.SessionId.Should().Be(current.SessionId);
        successor.ClientType.Should().Be(ClientType.Mobile);
        successor.DeviceName.Should().Be(DeviceName);
        successor.Platform.Should().Be(MobilePlatform.Ios);
    }

    [Fact]
    public void Rotate_SuccessorCanBeRotatedAgainWithinSameSession()
    {
        var first = CreateWeb();
        var second = first.Rotate(NewTokenHash, NewIp, Now, NewExpiresAt);
        var thirdHash = RefreshToken.HashToken("third-refresh-token");

        var third = second.Rotate(thirdHash, NewIp, Now.AddMinutes(15), NewExpiresAt.AddMinutes(15));

        second.ReplacedByTokenHash.Should().Be(thirdHash);
        third.SessionId.Should().Be(first.SessionId);
        third.IsActive(Now.AddMinutes(15)).Should().BeTrue();
    }

    [Fact]
    public void Rotate_WhenAlreadyRotated_ShouldThrow()
    {
        var current = CreateWeb();
        current.Rotate(NewTokenHash, NewIp, Now, NewExpiresAt);

        var act = () => current.Rotate(RefreshToken.HashToken("other"), NewIp, Now, NewExpiresAt);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Rotate_WhenRevoked_ShouldThrow()
    {
        var current = CreateWeb();
        current.Revoke(Now);

        var act = () => current.Rotate(NewTokenHash, NewIp, Now, NewExpiresAt);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Rotate_AtExactExpiration_ShouldThrow()
    {
        var current = CreateWeb();

        var act = () => current.Rotate(NewTokenHash, NewIp, ExpiresAt, NewExpiresAt);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Rotate_WhenExpired_ShouldThrowAndNotRevoke()
    {
        var current = CreateWeb();

        var act = () => current.Rotate(NewTokenHash, NewIp, ExpiresAt.AddDays(1), NewExpiresAt);

        act.Should().Throw<InvalidOperationException>();
        current.RevokedAt.Should().BeNull();
    }

    [Fact]
    public void Rotate_WithInvalidNewHash_ShouldThrowAndLeaveCurrentActive()
    {
        var current = CreateWeb();

        var act = () => current.Rotate("not-a-hash", NewIp, Now, NewExpiresAt);

        act.Should().Throw<ArgumentException>().WithParameterName("tokenHash");
        current.RevokedAt.Should().BeNull();
        current.IsActive(Now).Should().BeTrue();
    }

    #endregion

    #region Static helpers

    [Fact]
    public void CreateRawToken_ShouldBeUrlSafeBase64WithoutPadding()
    {
        var raw = RefreshToken.CreateRawToken();

        raw.Should().MatchRegex("^[A-Za-z0-9_-]+$");
    }

    [Fact]
    public void CreateRawToken_ShouldEncodeConfiguredNumberOfBytes()
    {
        var raw = RefreshToken.CreateRawToken();

        System.Buffers.Text.Base64Url.DecodeFromChars(raw).Should().HaveCount(RefreshTokenConstants.RawTokenBytes);
    }

    [Fact]
    public void CreateRawToken_ShouldBeUniqueOnEveryCall()
    {
        var tokens = Enumerable.Range(0, 100).Select(_ => RefreshToken.CreateRawToken()).ToList();

        tokens.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void HashToken_ShouldMatchKnownSha256Base64Vector()
    {
        RefreshToken.HashToken("abc").Should().Be("ungWv48Bz+pBQUDeXa4iI7ADYaOWF3qctBD/YfIAFa0=");
    }

    [Fact]
    public void HashToken_ShouldBeDeterministic()
    {
        var raw = RefreshToken.CreateRawToken();

        RefreshToken.HashToken(raw).Should().Be(RefreshToken.HashToken(raw));
    }

    [Fact]
    public void HashToken_ShouldDifferForDifferentInputs()
    {
        RefreshToken.HashToken("token-a").Should().NotBe(RefreshToken.HashToken("token-b"));
    }

    [Fact]
    public void HashToken_OfRawToken_ShouldBeAcceptedByFactory()
    {
        var hash = RefreshToken.HashToken(RefreshToken.CreateRawToken());

        hash.Should().HaveLength(RefreshTokenConstants.TokenHashLength);
        CreateWeb(tokenHash: hash).TokenHash.Should().Be(hash);
    }

    [Fact]
    public void GenerateSessionId_ShouldReturnUniqueVersion7Guids()
    {
        var first = RefreshToken.GenerateSessionId();
        var second = RefreshToken.GenerateSessionId();

        first.Version.Should().Be(7);
        first.Should().NotBe(second);
    }

    #endregion
}
