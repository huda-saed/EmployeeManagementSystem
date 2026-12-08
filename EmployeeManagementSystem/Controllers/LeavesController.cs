using EmployeeManagementSystem.Data;
using EmployeeManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagementSystem.Controllers;

[Authorize(Roles = "Admin")]
public class LeavesController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(LeaveStatus? status)
    {
        var q = db.LeaveRequests.Include(l => l.Employee).Include(l => l.LeaveType).AsQueryable();
        if (status.HasValue) q = q.Where(l => l.Status == status);
        var list = await q.OrderBy(l => l.Status).ThenByDescending(l => l.RequestedOn).ToListAsync();
        var year = DateTime.Today.Year;
        var approved = await db.LeaveRequests.Where(l => l.Status == LeaveStatus.Approved && l.StartDate.Year == year).ToListAsync();
        ViewBag.Status = status;
        return View(list.Select(l => new LeaveRowVm
        {
            Request = l,
            Remaining = Math.Max(0, l.LeaveType.DaysPerYear - approved.Where(a => a.EmployeeId == l.EmployeeId && a.LeaveTypeId == l.LeaveTypeId).Sum(a => a.Days))
        }).ToList());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Decide(int id, bool approve, string comment)
    {
        var l = await db.LeaveRequests.Include(x => x.Employee).FirstOrDefaultAsync(x => x.Id == id);
        if (l == null) return NotFound();
        if (l.Status != LeaveStatus.Pending) { TempData["Error"] = "This request has already been processed."; return RedirectToAction(nameof(Index)); }
        l.Status = approve ? LeaveStatus.Approved : LeaveStatus.Rejected;
        l.AdminComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        db.Log($"Leave request of {l.Employee.FullName} {l.Status.ToString().ToLower()}");
        await db.SaveChangesAsync();
        TempData["Success"] = $"Leave request {l.Status.ToString().ToLower()}.";
        return RedirectToAction(nameof(Index), new { status = LeaveStatus.Pending });
    }

    public async Task<IActionResult> Types() => View(await db.LeaveTypes.OrderBy(t => t.Name).ToListAsync());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveType(int id, string name, int daysPerYear)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 60 || daysPerYear < 0 || daysPerYear > 365)
        { TempData["Error"] = "Enter a name (max 60 chars) and days between 0 and 365."; return RedirectToAction(nameof(Types)); }
        if (await db.LeaveTypes.AnyAsync(t => t.Name == name.Trim() && t.Id != id)) { TempData["Error"] = "A leave type with that name exists."; return RedirectToAction(nameof(Types)); }
        if (id == 0) db.LeaveTypes.Add(new LeaveType { Name = name.Trim(), DaysPerYear = daysPerYear });
        else { var t = await db.LeaveTypes.FindAsync(id); if (t == null) return NotFound(); t.Name = name.Trim(); t.DaysPerYear = daysPerYear; }
        await db.SaveChangesAsync();
        TempData["Success"] = "Leave type saved.";
        return RedirectToAction(nameof(Types));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteType(int id)
    {
        var t = await db.LeaveTypes.FindAsync(id);
        if (t == null) return NotFound();
        if (await db.LeaveRequests.AnyAsync(l => l.LeaveTypeId == id)) { TempData["Error"] = "Cannot delete a leave type that has requests."; return RedirectToAction(nameof(Types)); }
        db.LeaveTypes.Remove(t);
        await db.SaveChangesAsync();
        TempData["Success"] = "Leave type deleted.";
        return RedirectToAction(nameof(Types));
    }
}
