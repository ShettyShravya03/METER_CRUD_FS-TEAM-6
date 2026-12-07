using MDMS.Application.Services;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.Data;

namespace MDMS.Infrastructure.Services;

/// <summary>
/// Adds an audit record for the current caller. Add() only stages the row on
/// the shared DbContext, so it is saved (or rolled back) in the same
/// SaveChanges/transaction as the business change it describes.
/// Never pass passwords, tokens or other secrets in <paramref name="resource"/>.
/// </summary>
public class AuditService(
    MdmsDbContext db,
    CurrentUserService current)
{
    public void Add(
        string action,
        string resource,
        string status = "Success")
    {
        db.AuditLogs.Add(new AuditLog
        {
            User = string.IsNullOrWhiteSpace(current.Name)
                ? "System"
                : current.Name,

            Action = action,
            Resource = resource,
            Status = status,
            Timestamp = DateTime.UtcNow
        });
    }
}
