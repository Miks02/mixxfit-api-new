using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using MixxFit.Api.Domain.Entities.Users;

namespace MixxFit.Api.Domain.Entities.RefreshTokens;

public class RefreshToken : IAuditable
{
    public Guid Id { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public string? ReplacedByTokenHash { get; private set; }

    public Guid SessionId { get; private set; }
    public ClientType ClientType { get; private set; }
    public string UserAgent { get; private set; } = null!;
    public string CreatedByIp { get; private set; } = null!;
    public string? DeviceName { get; private set; }
    public MobilePlatform? Platform { get; private set; }

    public DateTime ExpiresAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public string UserId { get; private set; } = null!;
    public User User { get; private set; } = null!;

    private RefreshToken() {}

    public static RefreshToken CreateForWeb(
        string tokenHash,
        string userId,
        Guid sessionId,
        string userAgent,
        string userIp,
        DateTime expiresAt)
    {
        return Create(tokenHash, userId, sessionId, ClientType.Web, userAgent, userIp, expiresAt,
            deviceName: null, platform: null);
    }

    public static RefreshToken CreateForMobile(
        string tokenHash,
        string userId,
        Guid sessionId,
        string userAgent,
        string userIp,
        DateTime expiresAt,
        string deviceName,
        MobilePlatform platform)
    {
        if (string.IsNullOrWhiteSpace(deviceName))
            throw new ArgumentException("Device name is required for mobile sessions.", nameof(deviceName));

        return Create(tokenHash, userId, sessionId, ClientType.Mobile, userAgent, userIp, expiresAt,
            Truncate(deviceName.Trim(), RefreshTokenConstants.MaxDeviceNameLength), platform);
    }

    /// <summary>
    /// Revokes this token and returns its successor within the same session.
    /// Session, client type and device data are carried over so a rotation can never change them.
    /// </summary>
    public RefreshToken Rotate(string newTokenHash, string userIp, DateTime utcNow, DateTime newExpiresAt)
    {
        if (!IsActive(utcNow))
            throw new InvalidOperationException("Only an active refresh token can be rotated.");

        var successor = Create(newTokenHash, UserId, SessionId, ClientType, UserAgent, userIp, newExpiresAt,
            DeviceName, Platform);

        Revoke(utcNow, replacedByTokenHash: successor.TokenHash);
        return successor;
    }

    /// <summary>
    /// Idempotent: an already revoked token keeps its original revocation time and replacement hash,
    /// otherwise a logout after a rotation would erase the evidence used for reuse detection.
    /// </summary>
    public void Revoke(DateTime utcNow, string? replacedByTokenHash = null)
    {
        if (RevokedAt.HasValue)
            return;

        RevokedAt = utcNow;
        ReplacedByTokenHash = replacedByTokenHash;
    }

    public bool IsActive(DateTime utcNow) => !RevokedAt.HasValue && ExpiresAt > utcNow;

    public bool WasRotated => ReplacedByTokenHash is not null;

    public static Guid GenerateSessionId() => Guid.CreateVersion7();

    public static string CreateRawToken()
        => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(RefreshTokenConstants.RawTokenBytes));

    public static string HashToken(string rawToken)
        => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

    private static RefreshToken Create(
        string tokenHash,
        string userId,
        Guid sessionId,
        ClientType clientType,
        string userAgent,
        string userIp,
        DateTime expiresAt,
        string? deviceName,
        MobilePlatform? platform)
    {
        if (string.IsNullOrWhiteSpace(tokenHash) || tokenHash.Length != RefreshTokenConstants.TokenHashLength)
            throw new ArgumentException("Token hash must be a 44-character SHA-256 Base64 string.", nameof(tokenHash));

        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("User id is required.", nameof(userId));

        if (sessionId == Guid.Empty)
            throw new ArgumentException("Session id is required.", nameof(sessionId));

        return new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            TokenHash = tokenHash,
            UserId = userId,
            SessionId = sessionId,
            ClientType = clientType,
            UserAgent = OrUnknown(userAgent, RefreshTokenConstants.MaxUserAgentLength),
            CreatedByIp = OrUnknown(userIp, RefreshTokenConstants.MaxIpLength),
            ExpiresAt = expiresAt,
            DeviceName = deviceName,
            Platform = platform
        };
    }

    private static string OrUnknown(string? value, int maxLength)
        => string.IsNullOrWhiteSpace(value) ? "Unknown" : Truncate(value, maxLength);

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];
}
