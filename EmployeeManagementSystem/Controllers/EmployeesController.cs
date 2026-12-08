using EmployeeManagementSystem.Data;
using EmployeeManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagementSystem.Controllers;

[Authorize(Roles = "Admin")]
public class EmployeesController(AppDbContext db, UserManager<ApplicationUser> users) : Controller
{
    static readonly string[] AllowedImages = { "image/jpeg", "image/png", "image/webp" };
    const long MaxPhoto = 2 * 1024 * 1024;

    public async Task<IActionResult> Index(string search, int? departmentId, string status)
    {
        var q = db.Employees.Include(e => e.Department).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(e => e.FirstName.Contains(s) || e.LastName.Contains(s) || e.Email.Contains(s) || e.EmployeeCode.Contains(s) || e.JobTitle.Contains(s));
        }
        if (departmentId.HasValue) q = q.Where(e => e.DepartmentId == departmentId);
        if (status == "active") q = q.Where(e => e.IsActive);
        else if (status == "inactive") q = q.Where(e => !e.IsActive);
        ViewBag.Departments = new SelectList(await db.Departments.OrderBy(d => d.Name).ToListAsync(), "Id", "Name", departmentId);
        ViewBag.Search = search; ViewBag.Status = status;
        return View(await q.OrderBy(e => e.EmployeeCode).ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var e = await db.Employees.Include(x => x.Department).FirstOrDefaultAsync(x => x.Id == id);
        if (e == null) return NotFound();
        ViewBag.Attendance = await db.Attendance.Where(a => a.EmployeeId == id).OrderByDescending(a => a.Date).Take(10).ToListAsync();
        ViewBag.Salaries = await db.SalaryRecords.Where(s => s.EmployeeId == id).OrderByDescending(s => s.Year).ThenByDescending(s => s.Month).Take(6).ToListAsync();
        return View(e);
    }

    public async Task<IActionResult> Create() => View("Form", await NewVm());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EmployeeFormVm vm)
    {
        if (string.IsNullOrWhiteSpace(vm.Password)) ModelState.AddModelError(nameof(vm.Password), "A login password is required for new employees.");
        if (await db.Employees.AnyAsync(e => e.Email == vm.Email)) ModelState.AddModelError(nameof(vm.Email), "An employee with this email already exists.");
        ValidatePhoto(vm.Photo);
        if (!ModelState.IsValid) { await FillDepts(vm); return View("Form", vm); }

        var user = new ApplicationUser { UserName = vm.Email, Email = vm.Email, FullName = $"{vm.FirstName} {vm.LastName}", EmailConfirmed = true };
        var res = await users.CreateAsync(user, vm.Password);
        if (!res.Succeeded)
        {
            foreach (var er in res.Errors) ModelState.AddModelError(nameof(vm.Password), er.Description);
            await FillDepts(vm); return View("Form", vm);
        }
        await users.AddToRoleAsync(user, "Employee");

        var next = (await db.Employees.MaxAsync(e => (int?)e.Id) ?? 0) + 1;
        var emp = new Employee { EmployeeCode = $"EMP{next:D4}", UserId = user.Id };
        await Apply(emp, vm);
        db.Employees.Add(emp);
        db.Log($"Employee {emp.FullName} ({emp.EmployeeCode}) added");
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { await users.DeleteAsync(user); ModelState.AddModelError("", "Could not save employee. Please try again."); await FillDepts(vm); return View("Form", vm); }
        TempData["Success"] = $"Employee {emp.FullName} created with ID {emp.EmployeeCode}.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var e = await db.Employees.FindAsync(id);
        if (e == null) return NotFound();
        var vm = new EmployeeFormVm
        {
            Id = e.Id, EmployeeCode = e.EmployeeCode, FirstName = e.FirstName, LastName = e.LastName, Email = e.Email, Phone = e.Phone,
            Address = e.Address, JobTitle = e.JobTitle, DepartmentId = e.DepartmentId, HireDate = e.HireDate, BasicSalary = e.BasicSalary, IsActive = e.IsActive
        };
        await FillDepts(vm);
        return View("Form", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EmployeeFormVm vm)
    {
        var emp = await db.Employees.FindAsync(id);
        if (emp == null) return NotFound();
        vm.Id = id; vm.EmployeeCode = emp.EmployeeCode;
        if (await db.Employees.AnyAsync(e => e.Email == vm.Email && e.Id != id)) ModelState.AddModelError(nameof(vm.Email), "Another employee already uses this email.");
        ValidatePhoto(vm.Photo);
        if (!ModelState.IsValid) { await FillDepts(vm); return View("Form", vm); }

        var emailChanged = !string.Equals(emp.Email, vm.Email, StringComparison.OrdinalIgnoreCase);
        await Apply(emp, vm);
        var user = emp.UserId == null ? null : await users.FindByIdAsync(emp.UserId);
        if (user != null)
        {
            user.FullName = emp.FullName;
            if (emailChanged) { user.Email = vm.Email; user.UserName = vm.Email; }
            await users.UpdateAsync(user);
            if (!string.IsNullOrWhiteSpace(vm.Password))
            {
                var token = await users.GeneratePasswordResetTokenAsync(user);
                var res = await users.ResetPasswordAsync(user, token, vm.Password);
                if (!res.Succeeded)
                {
                    foreach (var er in res.Errors) ModelState.AddModelError(nameof(vm.Password), er.Description);
                    await FillDepts(vm); return View("Form", vm);
                }
            }
        }
        db.Log($"Employee {emp.FullName} ({emp.EmployeeCode}) updated");
        await db.SaveChangesAsync();
        TempData["Success"] = "Employee updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var emp = await db.Employees.FindAsync(id);
        if (emp == null) return NotFound();
        var name = emp.FullName;
        if (emp.UserId != null) { var u = await users.FindByIdAsync(emp.UserId); if (u != null) await users.DeleteAsync(u); }
        db.Employees.Remove(emp);
        db.Log($"Employee {name} deleted");
        await db.SaveChangesAsync();
        TempData["Success"] = $"{name} was deleted.";
        return RedirectToAction(nameof(Index));
    }

    // ---- helpers ----
    async Task<EmployeeFormVm> NewVm() { var vm = new EmployeeFormVm(); await FillDepts(vm); return vm; }
    async Task FillDepts(EmployeeFormVm vm) =>
        vm.Departments = (await db.Departments.OrderBy(d => d.Name).ToListAsync()).Select(d => new SelectListItem(d.Name, d.Id.ToString(), d.Id == vm.DepartmentId));

    void ValidatePhoto(IFormFile f)
    {
        if (f == null || f.Length == 0) return;
        if (!AllowedImages.Contains(f.ContentType)) ModelState.AddModelError("Photo", "Only JPG, PNG or WEBP images are allowed.");
        else if (f.Length > MaxPhoto) ModelState.AddModelError("Photo", "Image must be 2 MB or smaller.");
    }

    static async Task Apply(Employee e, EmployeeFormVm vm)
    {
        e.FirstName = vm.FirstName.Trim(); e.LastName = vm.LastName.Trim(); e.Email = vm.Email.Trim(); e.Phone = vm.Phone; e.Address = vm.Address;
        e.JobTitle = vm.JobTitle; e.DepartmentId = vm.DepartmentId; e.HireDate = vm.HireDate; e.BasicSalary = vm.BasicSalary; e.IsActive = vm.IsActive;
        if (vm.Photo is { Length: > 0 })
        {
            using var ms = new MemoryStream();
            await vm.Photo.CopyToAsync(ms);
            e.PhotoData = ms.ToArray(); e.PhotoContentType = vm.Photo.ContentType;
        }
    }
}
