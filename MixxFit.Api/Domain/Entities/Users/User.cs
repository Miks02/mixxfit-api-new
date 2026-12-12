using Microsoft.AspNetCore.Identity;

namespace MixxFit.Api.Domain.Entities.Users;

public class User : IdentityUser
{
    public string? FirstName { get; private set; }
    public string? LastName { get; private set; }
    
    
}