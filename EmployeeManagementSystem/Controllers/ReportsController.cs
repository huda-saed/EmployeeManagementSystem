using EmployeeManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeManagementSystem.Controllers;

[Authorize(Roles = "Admin")]
public class ReportsController(ReportService reports) : Controller
{
    public IActionResult Index() => View();

    public async Task<IActionResult> Show(string type, int? month, int? year)
    {
        var (m, y) = Period(month, year);
        var r = await reports.BuildAsync(type ?? "", m, y);
        if (r == null) return NotFound();
        ViewBag.Type = type; ViewBag.Month = m; ViewBag.Year = y;
        return View(r);
    }

    public async Task<IActionResult> Export(string type, string format, int? month, int? year)
    {
        var (m, y) = Period(month, year);
        var r = await reports.BuildAsync(type ?? "", m, y);
        if (r == null) return NotFound();
        var name = $"{type}-report-{y}-{m:D2}";
        return format == "pdf"
            ? File(reports.ToPdf(r), "application/pdf", name + ".pdf")
            : File(reports.ToExcel(r), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name + ".xlsx");
    }

    static (int, int) Period(int? m, int? y) => (m is >= 1 and <= 12 ? m.Value : DateTime.Today.Month, y is >= 2000 and <= 2100 ? y.Value : DateTime.Today.Year);
}
