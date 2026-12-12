namespace MixxFit.Api.Domain.Entities.RefreshTokens;

public static class RefreshTokenConstants
{
    public const int RawTokenBytes = 64;
    public const int TokenHashLength = 44;
    public const int MaxIpLength = 45;
    public const int MaxUserAgentLength = 512;
    public const int MaxDeviceNameLength = 100;
}
