using System.Net.Mail;
using Microsoft.AspNetCore.Identity;
using MixxFit.Api.Common.Results;
using MixxFit.Api.Domain.Entities.Admins;
using MixxFit.Api.Domain.Entities.Clients;
using MixxFit.Api.Domain.Entities.Coaches;
using MixxFit.Api.Domain.Entities.FitnessProfiles;
using MixxFit.Api.Domain.Entities.RefreshTokens;

namespace MixxFit.Api.Domain.Entities.Users;

public class User : IdentityUser
{
    public string? FirstName { get; private set; }
    public string? LastName { get; private set; }

    public DateTime? LastLogin { get; private set; }
    
    public Admin? Admin { get; private set; }
    public Coach? Coach { get; private set; }
    public Client? Client { get; private set; }
    public FitnessProfile FitnessProfile { get; private set; } = null!;

    private readonly List<RefreshToken> _refreshTokens = [];
    public IReadOnlyCollection<RefreshToken> RefreshTokens => _refreshTokens.AsReadOnly();

    private User() {}


    public static Result<User> CreateAdmin(string firstName, string lastName, string email)
        => Create(firstName, lastName, email, emailConfirmed: true, user => user.Admin = Admin.Create(user));

    public static Result<User> CreateCoach(string firstName, string lastName, string email)
        => Create(firstName, lastName, email, emailConfirmed: false, user => user.Coach = Coach.Create(user));

    public static Result<User> CreateClient(string firstName, string lastName, string email)
        => Create(firstName, lastName, email, emailConfirmed: false, user => user.Client = Client.Create(user));
    
    public void UpdateLastLogin(DateTime utcNow) => LastLogin = utcNow;

    private static Result<User> Create(
        string firstName,
        string lastName,
        string email,
        bool emailConfirmed,
        Action<User> attachType)
    {
        if (Validate(firstName, lastName, email) is { } error)
            return error;

        var normalizedEmail = email.Trim();

        var user = new User
        {
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            Email = normalizedEmail,
            UserName = normalizedEmail,
            EmailConfirmed = emailConfirmed
        };

        attachType(user);
        user.FitnessProfile = FitnessProfile.CreateEmpty(user);
        return user;
    }

    private static Error? Validate(string? firstName, string? lastName, string? email)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            return UserError.FirstNameRequired();

        if (firstName.Trim().Length > UserConstants.MaxNameLength)
            return UserError.FirstNameTooLong();

        if (string.IsNullOrWhiteSpace(lastName))
            return UserError.LastNameRequired();

        if (lastName.Trim().Length > UserConstants.MaxNameLength)
            return UserError.LastNameTooLong();

        if (string.IsNullOrWhiteSpace(email))
            return UserError.EmailRequired();

        var trimmedEmail = email.Trim();

        if (trimmedEmail.Length > UserConstants.MaxEmailLength)
            return UserError.EmailTooLong();

        if (!MailAddress.TryCreate(trimmedEmail, out var address) || address.Address != trimmedEmail)
            return UserError.EmailInvalid();

        return null;
    }
}
