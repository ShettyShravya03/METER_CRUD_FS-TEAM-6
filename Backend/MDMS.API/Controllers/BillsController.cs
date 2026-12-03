using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MDMS.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using MDMS.Application.Services;
namespace MDMS.API.Controllers;

[ApiController]
[Route("api/bills")]
public class BillsController(
    MdmsDbContext db,
    CurrentUserService current)
    : ControllerBase
{
    // List bills within the current user scope.
    [HttpGet]
    public async Task<IActionResult> GetBills(
        int userId,
        string? status,
        int page = 1,
        int pageSize = 10)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        userId=current.UserId;

        var query = db.Bills
            .Where(x => x.UserId == userId);

        if (!string.IsNullOrEmpty(status))
            query = query.Where(x => x.Status == status);

        int total = await query.CountAsync();

        var items = await query
            .OrderByDescending(x => x.Month)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return Ok(new { items, total, page, pageSize });
    }

    // Return a bill and its daily breakdown when accessible.
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetBill(int id)
    {
        var bill = await db.Bills.FindAsync(id);

        if (bill == null)
            return NotFound();
        if (bill.UserId != current.UserId)
        {
            return Forbid();
        }
        var days = await db.BillDays
            .Where(x => x.BillId == id)
            .OrderBy(x => x.Date)
            .ToListAsync();

        return Ok(new { bill, days });
    }
}