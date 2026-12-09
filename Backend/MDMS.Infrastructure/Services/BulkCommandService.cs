using Microsoft.EntityFrameworkCore;
using MDMS.Application.Common;
using MDMS.Application.DTOs;
using MDMS.Application.Interfaces;
using MDMS.Application.Services;
using MDMS.Domain.Constants;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.Data;

namespace MDMS.Infrastructure.Services;

public class BulkCommandService(
    MdmsDbContext db,
    CurrentUserService current,
    AuditService audit,
    IMeterCommandPublisher publisher) : IBulkCommandService
{
    public const int MaxMetersPerRequest = 200;

    public async Task<ServiceResult<BulkCommandCreatedDto>> CreateAsync(
        BulkCommandCreateRequest request,
        CancellationToken ct = default)
    {
        if (!(current.IsEnterprise || current.IsZoneAdmin))
            return ServiceResult<BulkCommandCreatedDto>.Forbidden(
                "Only administrators can send meter commands.");

        if (!CommandTypes.TryNormalize(request.CommandType, out var type))
            return ServiceResult<BulkCommandCreatedDto>.Invalid(
                "Choose a command: PingMeter or RequestLatestReading.");

        var ids = (request.MeterIds ?? new List<int>())
            .Distinct().ToList();

        if (ids.Count == 0)
            return ServiceResult<BulkCommandCreatedDto>.Invalid(
                "Select at least one meter.");

        if (ids.Count > MaxMetersPerRequest)
            return ServiceResult<BulkCommandCreatedDto>.Invalid(
                $"A request can target at most {MaxMetersPerRequest} meters.");

        var meters = await db.Meters.AsNoTracking()
            .Where(m => ids.Contains(m.Id))
            .Select(m => new { m.Id, m.ZoneId })
            .ToListAsync(ct);

        var missing = ids.Except(meters.Select(m => m.Id)).ToList();

        if (missing.Count > 0)
            return ServiceResult<BulkCommandCreatedDto>.Invalid(
                "Unknown meter id(s): " + string.Join(", ", missing));

        // Zone Admins may only target meters in their own (token-derived) zone.
        if (meters.Any(m => !current.CanAccessZone(m.ZoneId)))
            return ServiceResult<BulkCommandCreatedDto>.Forbidden(
                "One or more selected meters are outside your zone.");

        var now = DateTime.UtcNow;

        var bulk = new BulkCommandRequest
        {
            Id = Guid.NewGuid(),
            CommandType = type,
            RequestedByUserId = current.UserId,
            RequestedByZoneId = current.ZoneId,
            TotalCount = meters.Count,
            CreatedAt = now
        };

        var commands = meters
            .OrderBy(m => m.Id)
            .Select(m => new MeterCommand
            {
                Id = Guid.NewGuid(),
                RequestId = bulk.Id,
                MeterId = m.Id,
                CommandType = type,
                Status = CommandStatuses.Pending,
                CreatedAt = now
            })
            .ToList();

        db.BulkCommandRequests.Add(bulk);
        db.MeterCommands.AddRange(commands);
        audit.Add("Bulk Meter Command",
            $"{type} for {commands.Count} meter(s), request {bulk.Id}");

        // 1) Persist request + one Pending command per meter.
        await db.SaveChangesAsync(ct);

        // 2) Mark Queued *before* publishing, so a fast Worker can never be
        //    overwritten by this request finishing late.
        foreach (var c in commands)
        {
            c.Status = CommandStatuses.Queued;
            c.QueuedAt = DateTime.UtcNow;
            c.Version++;
        }
        await db.SaveChangesAsync(ct);

        // 3) Publish one message per command.
        var published = await publisher.PublishAsync(
            commands.Select(c => new MeterCommandMessage(
                c.Id, c.RequestId, c.MeterId, c.CommandType)).ToList(),
            ct);

        var publishedSet = published.ToHashSet();

        // 4) Anything the broker did not accept goes back to Pending
        //    (saved, waiting to be published). It was never delivered.
        var unpublished = commands
            .Where(c => !publishedSet.Contains(c.Id)).ToList();

        if (unpublished.Count > 0)
        {
            foreach (var c in unpublished)
            {
                c.Status = CommandStatuses.Pending;
                c.QueuedAt = null;
                c.Version++;
            }
            await db.SaveChangesAsync(ct);
        }

        var dto = new BulkCommandCreatedDto(
            bulk.Id, type, commands.Count,
            commands.Count - unpublished.Count, unpublished.Count);

        return ServiceResult<BulkCommandCreatedDto>.Accepted(
            dto,
            unpublished.Count == 0
                ? null
                : $"{unpublished.Count} command(s) could not be queued " +
                  "and remain Pending.");
    }

    public async Task<PagedResult<BulkCommandSummaryDto>> ListRequestsAsync(
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = VisibleRequests();

        var total = await query.CountAsync(ct);

        var requests = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var items = await BuildSummariesAsync(requests, ct);

        return new PagedResult<BulkCommandSummaryDto>(
            items, total, page, pageSize);
    }

    public async Task<ServiceResult<BulkCommandSummaryDto>> GetSummaryAsync(
        Guid requestId,
        CancellationToken ct = default)
    {
        var request = await VisibleRequests()
            .FirstOrDefaultAsync(r => r.Id == requestId, ct);

        if (request == null)
            return ServiceResult<BulkCommandSummaryDto>.NotFound(
                "Request not found.");

        var summary = (await BuildSummariesAsync([request], ct))[0];
        return ServiceResult<BulkCommandSummaryDto>.Ok(summary);
    }

    public async Task<ServiceResult<List<MeterCommandDto>>> ListCommandsAsync(
        Guid requestId,
        string? status,
        CancellationToken ct = default)
    {
        var visible = await VisibleRequests()
            .AnyAsync(r => r.Id == requestId, ct);

        if (!visible)
            return ServiceResult<List<MeterCommandDto>>.NotFound(
                "Request not found.");

        var query = db.MeterCommands.AsNoTracking()
            .Where(c => c.RequestId == requestId);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(c => c.Status == status);

        var rows = await query.OrderBy(c => c.MeterId).ToListAsync(ct);

        var meterIds = rows.Select(c => c.MeterId).Distinct().ToList();

        var numbers = await db.Meters.AsNoTracking()
            .Where(m => meterIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.MeterNumber, ct);

        return ServiceResult<List<MeterCommandDto>>.Ok(
            rows.Select(c => new MeterCommandDto(
                c.Id, c.MeterId,
                numbers.GetValueOrDefault(c.MeterId, ""),
                c.CommandType, c.Status, c.AttemptCount,
                c.ResultMessage, c.ResultPayload,
                c.CreatedAt, c.CompletedAt)).ToList());
    }

    // Enterprise: all requests. Zone Admin: requests they created or that
    // belong to their zone. Everyone else: none.
    private IQueryable<BulkCommandRequest> VisibleRequests()
    {
        var query = db.BulkCommandRequests.AsNoTracking();

        var userId = current.UserId;
        var zoneId = current.ZoneId;

        if (current.IsEnterprise)
            return query;

        if (current.IsZoneAdmin)
            return query.Where(r =>
                r.RequestedByUserId == userId ||
                (zoneId != null && r.RequestedByZoneId == zoneId));

        return query.Where(r => false);
    }

    private async Task<List<BulkCommandSummaryDto>> BuildSummariesAsync(
        IReadOnlyCollection<BulkCommandRequest> requests,
        CancellationToken ct)
    {
        var requestIds = requests.Select(r => r.Id).ToList();
        var userIds = requests.Select(r => r.RequestedByUserId)
            .Distinct().ToList();

        var counts = await db.MeterCommands.AsNoTracking()
            .Where(c => requestIds.Contains(c.RequestId))
            .GroupBy(c => new { c.RequestId, c.Status })
            .Select(g => new
            {
                g.Key.RequestId,
                g.Key.Status,
                Count = g.Count()
            })
            .ToListAsync(ct);

        var names = await db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name, ct);

        return requests.Select(r =>
        {
            int Count(string s) => counts
                .Where(x => x.RequestId == r.Id && x.Status == s)
                .Sum(x => x.Count);

            var pending = Count(CommandStatuses.Pending);
            var queued = Count(CommandStatuses.Queued);
            var processing = Count(CommandStatuses.Processing);
            var succeeded = Count(CommandStatuses.Succeeded);
            var failed = Count(CommandStatuses.Failed);

            var active = pending + queued + processing;
            var overall = CommandStatuses.Overall(active, failed);

            return new BulkCommandSummaryDto(
                r.Id, r.CommandType, r.CreatedAt,
                names.GetValueOrDefault(r.RequestedByUserId, ""),
                r.TotalCount, pending, queued, processing,
                succeeded, failed, overall,
                overall != CommandStatuses.OverallInProgress);
        }).ToList();
    }
}
