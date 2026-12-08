using System.Diagnostics;
using EmployeeManagementSystem.Data;
using EmployeeManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagementSystem.Controllers;

public class HomeController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        if (!User.IsInRole("Admin")) return RedirectToAction("Index", "Portal");

        var today = DateTime.Today;
        var vm = new DashboardVm
        {
            TotalEmployees = await db.Employees.CountAsync(),
            ActiveEmployees = await db.Employees.CountAsync(e => e.IsActive),
            TotalDepartments = await db.Departments.CountAsync(),
            PendingLeaves = await db.LeaveRequests.CountAsync(l => l.Status == LeaveStatus.Pending),
            PresentToday = await db.Attendance.CountAsync(a => a.Date == today && a.Status == AttendanceStatus.Present),
            LateToday = await db.Attendance.CountAsync(a => a.Date == today && a.Status == AttendanceStatus.Late),
            AbsentToday = await db.Attendance.CountAsync(a => a.Date == today && a.Status == AttendanceStatus.Absent),
            PayrollMonthLabel = today.ToString("MMMM yyyy")
        };
        vm.PayrollThisMonth = await db.SalaryRecords.Where(s => s.Month == today.Month && s.Year == today.Year).SumAsync(s => (decimal?)s.NetSalary) ?? 0;

        foreach (var d in await db.Departments.Select(d => new { d.Name, C = d.Employees.Count }).OrderBy(d => d.Name).ToListAsync())
        { vm.DeptLabels.Add(d.Name); vm.DeptCounts.Add(d.C); }

        var from = today.AddDays(-6);
        var att = await db.Attendance.Where(a => a.Date >= from && a.Date <= today).ToListAsync();
        for (var d = from; d <= today; d = d.AddDays(1))
        {
            vm.TrendLabels.Add(d.ToString("ddd dd"));
            vm.TrendPresent.Add(att.Count(a => a.Date == d && a.Status == AttendanceStatus.Present));
            vm.TrendLate.Add(att.Count(a => a.Date == d && a.Status == AttendanceStatus.Late));
            vm.TrendAbsent.Add(att.Count(a => a.Date == d && a.Status == AttendanceStatus.Absent));
        }

        var sal = await db.SalaryRecords.ToListAsync();
        for (var m = 5; m >= 0; m--)
        {
            var dt = today.AddMonths(-m);
            vm.PayLabels.Add(dt.ToString("MMM yy"));
            vm.PayValues.Add(sal.Where(s => s.Month == dt.Month && s.Year == dt.Year).Sum(s => s.NetSalary));
        }

        vm.Recent = await db.Activities.OrderByDescending(a => a.Timestamp).Take(10).ToListAsync();
        return View(vm);
    }

    [AllowAnonymous]
    public IActionResult Error() => View(new { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
