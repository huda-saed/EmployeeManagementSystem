using System.Security.Claims;
using EmployeeManagementSystem.Data;
using EmployeeManagementSystem.Models;
using EmployeeManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagementSystem.Controllers;

[Authorize(Roles = "Employee")]
public class PortalController(AppDbContext db, UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn) : Controller
{
    async Task<Employee> Me()
    {
        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return await db.Employees.Include(e => e.Department).FirstOrDefaultAsync(e => e.UserId == uid);
    }

    async Task<List<LeaveBalanceVm>> Balances(int employeeId)
    {
        var year = DateTime.Today.Year;
        var used = await db.LeaveRequests.Where(l => l.EmployeeId == employeeId && l.Status == LeaveStatus.Approved && l.StartDate.Year == year).ToListAsync();
        return (await db.LeaveTypes.OrderBy(t => t.Name).ToListAsync())
            .Select(t => new LeaveBalanceVm { Type = t, Used = used.Where(u => u.LeaveTypeId == t.Id).Sum(u => u.Days) }).ToList();
    }

    public async Task<IActionResult> Index()
    {
        var me = await Me();
        if (me == null) return View("NoProfile");
        var today = DateTime.Today;
        var month = await db.Attendance.Where(a => a.EmployeeId == me.Id && a.Date.Month == today.Month && a.Date.Year == today.Year).ToListAsync();
        ViewBag.Me = me;
        ViewBag.Today = month.FirstOrDefault(a => a.Date == today);
        ViewBag.Present = month.Count(a => a.Status == AttendanceStatus.Present);
        ViewBag.Late = month.Count(a => a.Status == AttendanceStatus.Late);
        ViewBag.Absent = month.Count(a => a.Status == AttendanceStatus.Absent);
        ViewBag.LatestSalary = await db.SalaryRecords.Where(s => s.EmployeeId == me.Id).OrderByDescending(s => s.Year).ThenByDescending(s => s.Month).FirstOrDefaultAsync();
        ViewBag.Pending = await db.LeaveRequests.CountAsync(l => l.EmployeeId == me.Id && l.Status == LeaveStatus.Pending);
        return View(await Balances(me.Id));
    }

    // ---- Profile ----
    public async Task<IActionResult> Profile()
    {
        var me = await Me();
        return me == null ? NotFound() : View(new ProfileVm { Employee = me, Phone = me.Phone, Address = me.Address });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileVm vm)
    {
        var me = await Me();
        if (me == null) return NotFound();
        vm.Employee = me;
        if (vm.Photo is { Length: > 0 })
        {
            if (!new[] { "image/jpeg", "image/png", "image/webp" }.Contains(vm.Photo.ContentType)) ModelState.AddModelError("Photo", "Only JPG, PNG or WEBP images are allowed.");
            else if (vm.Photo.Length > 2 * 1024 * 1024) ModelState.AddModelError("Photo", "Image must be 2 MB or smaller.");
        }
        ModelState.Remove(nameof(vm.Employee));
        if (!ModelState.IsValid) return View(vm);
        me.Phone = vm.Phone; me.Address = vm.Address;
        if (vm.Photo is { Length: > 0 })
        {
            using var ms = new MemoryStream();
            await vm.Photo.CopyToAsync(ms);
            me.PhotoData = ms.ToArray(); me.PhotoContentType = vm.Photo.ContentType;
        }
        db.Log($"{me.FullName} updated their profile");
        await db.SaveChangesAsync();
        TempData["Success"] = "Profile updated.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordVm vm)
    {
        if (!ModelState.IsValid) { TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)); return RedirectToAction(nameof(Profile)); }
        var user = await users.GetUserAsync(User);
        var res = await users.ChangePasswordAsync(user, vm.CurrentPassword, vm.NewPassword);
        if (!res.Succeeded) { TempData["Error"] = string.Join(" ", res.Errors.Select(e => e.Description)); return RedirectToAction(nameof(Profile)); }
        await signIn.RefreshSignInAsync(user);
        TempData["Success"] = "Password changed.";
        return RedirectToAction(nameof(Profile));
    }

    // ---- Attendance ----
    public async Task<IActionResult> Attendance(int? month, int? year)
    {
        var me = await Me(); if (me == null) return NotFound();
        var m = month ?? DateTime.Today.Month; var y = year ?? DateTime.Today.Year;
        ViewBag.Month = m; ViewBag.Year = y;
        ViewBag.Today = await db.Attendance.FirstOrDefaultAsync(a => a.EmployeeId == me.Id && a.Date == DateTime.Today);
        return View(await db.Attendance.Where(a => a.EmployeeId == me.Id && a.Date.Month == m && a.Date.Year == y).OrderByDescending(a => a.Date).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckIn(string localTime)
    {
        var me = await Me(); if (me == null) return NotFound();
        var today = DateTime.Today;
        if (await db.Attendance.AnyAsync(a => a.EmployeeId == me.Id && a.Date == today)) { TempData["Error"] = "You have already checked in today."; return RedirectToAction(nameof(Attendance)); }
        var t = AttendanceRules.ParseTime(localTime) ?? DateTime.Now.TimeOfDay;
        db.Attendance.Add(new AttendanceRecord { EmployeeId = me.Id, Date = today, CheckIn = t, Status = AttendanceRules.Resolve(AttendanceStatus.Present, t) });
        await db.SaveChangesAsync();
        TempData["Success"] = "Checked in at " + t.ToString(@"hh\:mm");
        return RedirectToAction(nameof(Attendance));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckOut(string localTime)
    {
        var me = await Me(); if (me == null) return NotFound();
        var rec = await db.Attendance.FirstOrDefaultAsync(a => a.EmployeeId == me.Id && a.Date == DateTime.Today);
        if (rec == null || rec.Status == AttendanceStatus.Absent) { TempData["Error"] = "Check in first."; return RedirectToAction(nameof(Attendance)); }
        if (rec.CheckOut.HasValue) { TempData["Error"] = "You have already checked out today."; return RedirectToAction(nameof(Attendance)); }
        var t = AttendanceRules.ParseTime(localTime) ?? DateTime.Now.TimeOfDay;
        if (rec.CheckIn.HasValue && t < rec.CheckIn) t = rec.CheckIn.Value;
        rec.CheckOut = t;
        await db.SaveChangesAsync();
        TempData["Success"] = "Checked out at " + t.ToString(@"hh\:mm");
        return RedirectToAction(nameof(Attendance));
    }

    // ---- Salary ----
    public async Task<IActionResult> Salary()
    {
        var me = await Me(); if (me == null) return NotFound();
        return View(await db.SalaryRecords.Where(s => s.EmployeeId == me.Id).OrderByDescending(s => s.Year).ThenByDescending(s => s.Month).ToListAsync());
    }

    // ---- Leaves ----
    public async Task<IActionResult> Leaves()
    {
        var me = await Me(); if (me == null) return NotFound();
        ViewBag.Balances = await Balances(me.Id);
        return View(await db.LeaveRequests.Include(l => l.LeaveType).Where(l => l.EmployeeId == me.Id).OrderByDescending(l => l.RequestedOn).ToListAsync());
    }

    public async Task<IActionResult> ApplyLeave()
    {
        var me = await Me(); if (me == null) return NotFound();
        return View(await LeaveVm(new ApplyLeaveVm(), me.Id));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplyLeave(ApplyLeaveVm vm)
    {
        var me = await Me(); if (me == null) return NotFound();
        var type = await db.LeaveTypes.FindAsync(vm.LeaveTypeId);
        if (type == null) ModelState.AddModelError(nameof(vm.LeaveTypeId), "Select a leave type.");
        if (vm.EndDate.Date < vm.StartDate.Date) ModelState.AddModelError(nameof(vm.EndDate), "End date cannot be before start date.");
        if (vm.StartDate.Date < DateTime.Today) ModelState.AddModelError(nameof(vm.StartDate), "Start date cannot be in the past.");
        if (ModelState.IsValid)
        {
            var days = (vm.EndDate.Date - vm.StartDate.Date).Days + 1;
            var bal = (await Balances(me.Id)).First(b => b.Type.Id == type.Id);
            if (days > bal.Remaining) ModelState.AddModelError("", $"You only have {bal.Remaining} day(s) of {type.Name} remaining.");
            var overlap = await db.LeaveRequests.AnyAsync(l => l.EmployeeId == me.Id && l.Status != LeaveStatus.Rejected && l.StartDate <= vm.EndDate && l.EndDate >= vm.StartDate);
            if (overlap) ModelState.AddModelError("", "You already have a leave request overlapping these dates.");
        }
        if (!ModelState.IsValid) return View(await LeaveVm(vm, me.Id));
        db.LeaveRequests.Add(new LeaveRequest { EmployeeId = me.Id, LeaveTypeId = vm.LeaveTypeId, StartDate = vm.StartDate.Date, EndDate = vm.EndDate.Date, Reason = vm.Reason });
        db.Log($"{me.FullName} requested {type.Name}");
        await db.SaveChangesAsync();
        TempData["Success"] = "Leave request submitted.";
        return RedirectToAction(nameof(Leaves));
    }

    async Task<ApplyLeaveVm> LeaveVm(ApplyLeaveVm vm, int employeeId)
    {
        vm.Balances = await Balances(employeeId);
        vm.Types = vm.Balances.Select(b => new SelectListItem($"{b.Type.Name} ({b.Remaining} left)", b.Type.Id.ToString(), b.Type.Id == vm.LeaveTypeId));
        return vm;
    }
}
