using EmployeeManagementSystem.Data;
using EmployeeManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagementSystem.Controllers;

[Authorize(Roles = "Admin")]
public class DepartmentsController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index() =>
        View(await db.Departments.Include(d => d.Employees).OrderBy(d => d.Name).ToListAsync());

    public async Task<IActionResult> Details(int id)
    {
        var d = await db.Departments.Include(x => x.Employees).FirstOrDefaultAsync(x => x.Id == id);
        if (d == null) return NotFound();
        var others = await db.Employees.Where(e => e.DepartmentId != id).OrderBy(e => e.FirstName).ToListAsync();
        ViewBag.Others = others.Select(e => new SelectListItem($"{e.FullName} ({e.EmployeeCode})", e.Id.ToString()));
        return View(d);
    }

    public IActionResult Create() => View("Form", new Department());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Department model)
    {
        if (await db.Departments.AnyAsync(d => d.Name == model.Name)) ModelState.AddModelError(nameof(model.Name), "A department with this name already exists.");
        if (!ModelState.IsValid) return View("Form", model);
        db.Departments.Add(model);
        db.Log($"Department {model.Name} created");
        await db.SaveChangesAsync();
        TempData["Success"] = "Department created.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var d = await db.Departments.FindAsync(id);
        return d == null ? NotFound() : View("Form", d);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Department model)
    {
        var d = await db.Departments.FindAsync(id);
        if (d == null) return NotFound();
        if (await db.Departments.AnyAsync(x => x.Name == model.Name && x.Id != id)) ModelState.AddModelError(nameof(model.Name), "A department with this name already exists.");
        if (!ModelState.IsValid) { model.Id = id; return View("Form", model); }
        d.Name = model.Name; d.Description = model.Description;
        db.Log($"Department {d.Name} updated");
        await db.SaveChangesAsync();
        TempData["Success"] = "Department updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var d = await db.Departments.Include(x => x.Employees).FirstOrDefaultAsync(x => x.Id == id);
        if (d == null) return NotFound();
        if (d.Employees.Any())
        {
            TempData["Error"] = $"Cannot delete '{d.Name}': it still has {d.Employees.Count} employee(s). Reassign them first.";
            return RedirectToAction(nameof(Index));
        }
        db.Departments.Remove(d);
        db.Log($"Department {d.Name} deleted");
        await db.SaveChangesAsync();
        TempData["Success"] = "Department deleted.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(int id, int employeeId)
    {
        var d = await db.Departments.FindAsync(id);
        var e = await db.Employees.FindAsync(employeeId);
        if (d == null || e == null) return NotFound();
        e.DepartmentId = id;
        db.Log($"{e.FullName} assigned to {d.Name}");
        await db.SaveChangesAsync();
        TempData["Success"] = $"{e.FullName} assigned to {d.Name}.";
        return RedirectToAction(nameof(Details), new { id });
    }
}
