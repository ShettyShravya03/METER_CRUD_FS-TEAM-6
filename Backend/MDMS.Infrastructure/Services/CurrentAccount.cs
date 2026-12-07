using Microsoft.EntityFrameworkCore;
using MDMS.Application.Interfaces;
using MDMS.Infrastructure.Data;

namespace MDMS.Infrastructure.Services;

public class CurrentAccount(
    MdmsDbContext db) : ICurrentAccount
{
    public async Task<AccountScope?> GetAsync(int userId)
    {
        return await db.Users
            .AsNoTracking()
            .Where(x =>
                x.Id == userId &&
                x.Status == "Active")
            .Select(x => new AccountScope(
                x.Id,
                x.Role,
                x.ZoneId))
            .FirstOrDefaultAsync();
    }
}