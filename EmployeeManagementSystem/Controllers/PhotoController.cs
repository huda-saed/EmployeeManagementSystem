using EmployeeManagementSystem.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagementSystem.Controllers;

// Any signed-in user may view profile pictures (global authorization filter applies).
public class PhotoController(AppDbContext db) : Controller
{
    [ResponseCache(Duration = 60, VaryByQueryKeys = new[] { "id", "v" })]
    public async Task<IActionResult> Get(int id)
    {
        var e = await db.Employees.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new { x.PhotoData, x.PhotoContentType }).FirstOrDefaultAsync();
        if (e?.PhotoData == null) return Redirect("~/img/avatar.svg");
        return File(e.PhotoData, e.PhotoContentType ?? "image/jpeg");
    }
}
