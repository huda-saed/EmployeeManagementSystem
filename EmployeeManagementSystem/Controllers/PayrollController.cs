using EmployeeManagementSystem.Data;
using EmployeeManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagementSystem.Controllers;

[Authorize(Roles = "Admin")]
public class PayrollController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(int? month, int? year)
    {
        var m = month ?? DateTime.Today.Month; var y = year ?? DateTime.Today.Year;
        ViewBag.Month = m; ViewBag.Year = y;
        return View(await db.SalaryRecords.Include(s => s.Employee).ThenInclude(e => e.Department)
            .Where(s => s.Month == m && s.Year == y).OrderBy(s => s.Employee.EmployeeCode).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Generate(int month, int year)
    {
        var existing = await db.SalaryRecords.Where(s => s.Month == month && s.Year == year).Select(s => s.EmployeeId).ToListAsync();
        var emps = await db.Employees.Where(e => e.IsActive && !existing.Contains(e.Id)).ToListAsync();
        foreach (var e in emps)
            db.SalaryRecords.Add(new SalaryRecord { EmployeeId = e.Id, Month = month, Year = year, BasicSalary = e.BasicSalary, NetSalary = e.BasicSalary });
        db.Log($"Payroll generated for {new DateTime(year, month, 1):MMMM yyyy} ({emps.Count} records)");
        await db.SaveChangesAsync();
        TempData["Success"] = emps.Count == 0 ? "Payroll already exists for all active employees." : $"Payroll generated for {emps.Count} employee(s). Edit rows to add allowances/deductions.";
        return RedirectToAction(nameof(Index), new { month, year });
    }

    public async Task<IActionResult> Create()
    {
        await FillEmployees();
        return View("Form", new SalaryRecord { Month = DateTime.Today.Month, Year = DateTime.Today.Year });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(SalaryRecord model)
    {
        ModelState.Remove(nameof(model.Employee));
        if (await db.SalaryRecords.AnyAsync(s => s.EmployeeId == model.EmployeeId && s.Month == model.Month && s.Year == model.Year))
            ModelState.AddModelError("", "A payroll record already exists for this employee and month.");
        if (model.Deductions > model.BasicSalary + model.Allowances) ModelState.AddModelError(nameof(model.Deductions), "Deductions cannot exceed gross pay.");
        if (!ModelState.IsValid) { await FillEmployees(model.EmployeeId); return View("Form", model); }
        model.NetSalary = model.BasicSalary + model.Allowances - model.Deductions;
        db.SalaryRecords.Add(model);
        db.Log($"Salary record added for month {model.Month}/{model.Year}");
        await db.SaveChangesAsync();
        TempData["Success"] = "Payroll record created.";
        return RedirectToAction(nameof(Index), new { month = model.Month, year = model.Year });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var s = await db.SalaryRecords.FindAsync(id);
        if (s == null) return NotFound();
        await FillEmployees(s.EmployeeId);
        ViewBag.Locked = true;
        return View("Form", s);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, SalaryRecord model)
    {
        var s = await db.SalaryRecords.FindAsync(id);
        if (s == null) return NotFound();
        ModelState.Remove(nameof(model.Employee));
        if (model.Deductions > model.BasicSalary + model.Allowances) ModelState.AddModelError(nameof(model.Deductions), "Deductions cannot exceed gross pay.");
        if (!ModelState.IsValid) { model.Id = id; model.EmployeeId = s.EmployeeId; await FillEmployees(s.EmployeeId); ViewBag.Locked = true; return View("Form", model); }
        s.BasicSalary = model.BasicSalary; s.Allowances = model.Allowances; s.Deductions = model.Deductions;
        s.NetSalary = s.BasicSalary + s.Allowances - s.Deductions;
        db.Log($"Salary record #{id} updated");
        await db.SaveChangesAsync();
        TempData["Success"] = "Payroll record updated.";
        return RedirectToAction(nameof(Index), new { month = s.Month, year = s.Year });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var s = await db.SalaryRecords.FindAsync(id);
        if (s == null) return NotFound();
        db.SalaryRecords.Remove(s);
        await db.SaveChangesAsync();
        TempData["Success"] = "Payroll record deleted.";
        return RedirectToAction(nameof(Index), new { month = s.Month, year = s.Year });
    }

    async Task FillEmployees(int? selected = null) =>
        ViewBag.Employees = new SelectList((await db.Employees.Where(e => e.IsActive || e.Id == selected).OrderBy(e => e.FirstName).ToListAsync())
            .Select(e => new { e.Id, Name = $"{e.FullName} ({e.EmployeeCode})" }), "Id", "Name", selected);
}
