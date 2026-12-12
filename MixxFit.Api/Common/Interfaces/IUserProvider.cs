namespace MixxFit.Api.Common.Interfaces;

public interface IUserProvider
{
    string GetUserId();
    Guid GetSessionId();
    IReadOnlyList<string> GetUserRoles();
    string GetUserAgent();
    string GetUserIpAddress();
}
