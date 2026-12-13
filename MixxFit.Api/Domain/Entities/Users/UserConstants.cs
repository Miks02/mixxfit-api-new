namespace MixxFit.Api.Domain.Entities.Users;

public static class UserConstants
{
    public const int MaxNameLength = 50;
    public const int MaxEmailLength = 256;
    public const int MinPasswordLength = 8;

    // Caps the work of hashing very long input; Identity itself has no upper limit.
    public const int MaxPasswordLength = 128;
}
