namespace MixxFit.Api.Domain.Entities.Users;

public static class UserRoles
{
    public const string Admin = "Admin";
    public const string Coach = "Coach";
    public const string Client = "Client";

    public static readonly IReadOnlyList<string> All = [Admin, Coach, Client];
}
