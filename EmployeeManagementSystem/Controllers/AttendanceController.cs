using EmployeeManagementSystem.Data;
using EmployeeManagementSystem.Models;
using EmployeeManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagementSystem.Controllers;

[Authorize(Roles = "Admin")]
public class AttendanceController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(DateTime? date)
    {
        var d = (date ?? DateTime.Today).Date;
        var emps = await db.Employees.Where(e => e.IsActive).OrderBy(e => e.EmployeeCode).ToListAsync();
        var recs = await db.Attendance.Where(a => a.Date == d).ToListAsync();
        ViewBag.Date = d;
        return View(emps.Select(e => new AttendanceRowVm { Employee = e, Record = recs.FirstOrDefault(r => r.EmployeeId == e.Id) }).ToList());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(int employeeId, DateTime date, AttendanceStatus status, string checkIn, string checkOut)
    {
        var emp = await db.Employees.FindAsync(employeeId);
        if (emp == null) return NotFound();
        var cin = AttendanceRules.ParseTime(checkIn);
        var cout = AttendanceRules.ParseTime(checkOut);
        if (cin.HasValue && cout.HasValue && cout < cin)
        {
            TempData["Error"] = "Check-out time cannot be earlier than check-in time.";
            return RedirectToAction(nameof(Index), new { date = date.ToString("yyyy-MM-dd") });
        }
        if (status == AttendanceStatus.Absent) { cin = null; cout = null; }
        var rec = await db.Attendance.FirstOrDefaultAsync(a => a.EmployeeId == employeeId && a.Date == date.Date);
        if (rec == null) { rec = new AttendanceRecord { EmployeeId = employeeId, Date = date.Date }; db.Attendance.Add(rec); }
        rec.CheckIn = cin; rec.CheckOut = cout; rec.Status = AttendanceRules.Resolve(status, cin);
        db.Log($"Attendance for {emp.FullName} on {date:yyyy-MM-dd}: {rec.Status}");
        await db.SaveChangesAsync();
        TempData["Success"] = $"Attendance saved for {emp.FullName} ({rec.Status}).";
        return RedirectToAction(nameof(Index), new { date = date.ToString("yyyy-MM-dd") });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllPresent(DateTime date)
    {
        var done = await db.Attendance.Where(a => a.Date == date.Date).Select(a => a.EmployeeId).ToListAsync();
        var todo = await db.Employees.Where(e => e.IsActive && !done.Contains(e.Id)).ToListAsync();
        foreach (var e in todo)
            db.Attendance.Add(new AttendanceRecord { EmployeeId = e.Id, Date = date.Date, Status = AttendanceStatus.Present, CheckIn = new TimeSpan(9, 0, 0) });
        db.Log($"{todo.Count} employees marked present for {date:yyyy-MM-dd}");
        await db.SaveChangesAsync();
        TempData["Success"] = $"{todo.Count} employee(s) marked Present.";
        return RedirectToAction(nameof(Index), new { date = date.ToString("yyyy-MM-dd") });
    }

    public async Task<IActionResult> History(int? employeeId, int? month, int? year)
    {
        var m = month ?? DateTime.Today.Month; var y = year ?? DateTime.Today.Year;
        var emps = await db.Employees.OrderBy(e => e.FirstName).ToListAsync();
        ViewBag.Employees = new SelectList(emps.Select(e => new { e.Id, Name = $"{e.FullName} ({e.EmployeeCode})" }), "Id", "Name", employeeId);
        ViewBag.Month = m; ViewBag.Year = y; ViewBag.EmployeeId = employeeId;
        var q = db.Attendance.Include(a => a.Employee).Where(a => a.Date.Month == m && a.Date.Year == y);
        if (employeeId.HasValue) q = q.Where(a => a.EmployeeId == employeeId);
        return View(await q.OrderByDescending(a => a.Date).ThenBy(a => a.Employee.EmployeeCode).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, int? employeeId, int month, int year)
    {
        var r = await db.Attendance.FindAsync(id);
        if (r != null) { db.Attendance.Remove(r); await db.SaveChangesAsync(); TempData["Success"] = "Attendance record deleted."; }
        return RedirectToAction(nameof(History), new { employeeId, month, year });
    }
}
