using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace MDMS.Infrastructure.Data;

public static class IdentitySeeder
{
    public static async Task SeedAsync(
        MdmsDbContext db,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IConfiguration config)
    {
        string[] roles =
        {
            "Enterprise",
            "ZoneAdmin",
            "Consumer"
        };

        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var result = await roleManager.CreateAsync(
                    new IdentityRole(role));

                EnsureSuccess(result);
            }
        }

        var password = config["Seed:Password"]
            ?? throw new InvalidOperationException(
                "Development seed password is missing.");

        var profiles = await db.Users.ToListAsync();

        foreach (var profile in profiles)
        {
            var existing = await userManager.Users
                .FirstOrDefaultAsync(
                    x => x.ProfileId == profile.Id);

            if (existing != null)
                continue;

            var account = new ApplicationUser
            {
                UserName = profile.Email,
                Email = profile.Email,
                EmailConfirmed = true,
                ProfileId = profile.Id,
                LockoutEnabled = true
            };

            var result = await userManager.CreateAsync(
                account, password);

            EnsureSuccess(result);

            var roleResult = await userManager.AddToRoleAsync(
                account, profile.Role);

            EnsureSuccess(roleResult);
        }
    }

    private static void EnsureSuccess(
        IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                string.Join("; ",
                    result.Errors.Select(
                        x => x.Description)));
        }
    }
}