using Microsoft.AspNetCore.Identity;
using MDMS.Domain.Entities;

namespace MDMS.Infrastructure.Data;

public class ApplicationUser : IdentityUser
{
    public int ProfileId { get; set; }

    public User Profile { get; set; } = null!;
}