using ClosedXML.Excel;
using EmployeeManagementSystem.Data;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace EmployeeManagementSystem.Services;

public class ReportData
{
    public string Title { get; set; }
    public List<string> Headers { get; set; } = new();
    public List<List<string>> Rows { get; set; } = new();
}

public class ReportService(AppDbContext db)
{
    public static readonly string[] Types = { "employees", "attendance", "payroll", "departments" };

    public async Task<ReportData> BuildAsync(string type, int month, int year)
    {
        var period = new DateTime(year, month, 1).ToString("MMMM yyyy");
        var r = new ReportData();
        switch (type)
        {
            case "employees":
                r.Title = "Employee Report";
                r.Headers = new() { "ID", "Name", "Email", "Department", "Job Title", "Hired", "Salary", "Status" };
                foreach (var e in await db.Employees.Include(x => x.Department).OrderBy(x => x.EmployeeCode).ToListAsync())
                    r.Rows.Add(new() { e.EmployeeCode, e.FullName, e.Email, e.Department.Name, e.JobTitle, e.HireDate.ToString("yyyy-MM-dd"), e.BasicSalary.ToString("N2"), e.IsActive ? "Active" : "Inactive" });
                break;
            case "attendance":
                r.Title = $"Monthly Attendance Report - {period}";
                r.Headers = new() { "ID", "Employee", "Department", "Present", "Late", "Absent", "Days Recorded", "Attendance %" };
                var recs = await db.Attendance.Where(a => a.Date.Month == month && a.Date.Year == year).ToListAsync();
                foreach (var e in await db.Employees.Include(x => x.Department).OrderBy(x => x.EmployeeCode).ToListAsync())
                {
                    var mine = recs.Where(a => a.EmployeeId == e.Id).ToList();
                    var p = mine.Count(a => a.Status == Models.AttendanceStatus.Present);
                    var l = mine.Count(a => a.Status == Models.AttendanceStatus.Late);
                    var ab = mine.Count(a => a.Status == Models.AttendanceStatus.Absent);
                    var pct = mine.Count == 0 ? 0 : (p + l) * 100.0 / mine.Count;
                    r.Rows.Add(new() { e.EmployeeCode, e.FullName, e.Department.Name, p.ToString(), l.ToString(), ab.ToString(), mine.Count.ToString(), pct.ToString("0.0") + "%" });
                }
                break;
            case "payroll":
                r.Title = $"Payroll Report - {period}";
                r.Headers = new() { "ID", "Employee", "Department", "Basic", "Allowances", "Deductions", "Net Salary" };
                var sal = await db.SalaryRecords.Include(s => s.Employee).ThenInclude(e => e.Department)
                    .Where(s => s.Month == month && s.Year == year).OrderBy(s => s.Employee.EmployeeCode).ToListAsync();
                foreach (var s in sal)
                    r.Rows.Add(new() { s.Employee.EmployeeCode, s.Employee.FullName, s.Employee.Department.Name, s.BasicSalary.ToString("N2"), s.Allowances.ToString("N2"), s.Deductions.ToString("N2"), s.NetSalary.ToString("N2") });
                if (sal.Count > 0)
                    r.Rows.Add(new() { "", "TOTAL", "", sal.Sum(s => s.BasicSalary).ToString("N2"), sal.Sum(s => s.Allowances).ToString("N2"), sal.Sum(s => s.Deductions).ToString("N2"), sal.Sum(s => s.NetSalary).ToString("N2") });
                break;
            case "departments":
                r.Title = "Department Report";
                r.Headers = new() { "Department", "Description", "Employees", "Active", "Total Salary", "Average Salary" };
                foreach (var d in await db.Departments.Include(x => x.Employees).OrderBy(x => x.Name).ToListAsync())
                    r.Rows.Add(new() { d.Name, d.Description ?? "", d.Employees.Count.ToString(), d.Employees.Count(e => e.IsActive).ToString(),
                        d.Employees.Sum(e => e.BasicSalary).ToString("N2"), (d.Employees.Count == 0 ? 0 : d.Employees.Average(e => e.BasicSalary)).ToString("N2") });
                break;
            default: return null;
        }
        return r;
    }

    public byte[] ToExcel(ReportData r)
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Report");
        ws.Cell(1, 1).Value = r.Title;
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 14;
        for (var c = 0; c < r.Headers.Count; c++)
        {
            var h = ws.Cell(3, c + 1);
            h.Value = r.Headers[c];
            h.Style.Font.Bold = true;
            h.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E3A8A");
            h.Style.Font.FontColor = XLColor.White;
        }
        for (var i = 0; i < r.Rows.Count; i++)
            for (var c = 0; c < r.Rows[i].Count; c++)
                ws.Cell(4 + i, c + 1).Value = r.Rows[i][c];
        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] ToPdf(ReportData r) => Document.Create(doc => doc.Page(p =>
    {
        p.Size(PageSizes.A4.Landscape());
        p.Margin(30);
        p.DefaultTextStyle(x => x.FontSize(9));
        p.Header().Column(col =>
        {
            col.Item().Text(r.Title).FontSize(16).Bold().FontColor("#1E3A8A");
            col.Item().Text($"Generated {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC").FontSize(8).FontColor(Colors.Grey.Darken1);
        });
        p.Content().PaddingTop(12).Table(t =>
        {
            t.ColumnsDefinition(cd => { foreach (var _ in r.Headers) cd.RelativeColumn(); });
            t.Header(h => { foreach (var x in r.Headers) h.Cell().Background("#1E3A8A").Padding(4).Text(x).FontColor(Colors.White).Bold(); });
            foreach (var row in r.Rows)
                foreach (var cell in row)
                    t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(cell ?? "");
        });
        p.Footer().AlignCenter().Text(t => { t.Span("Page "); t.CurrentPageNumber(); t.Span(" / "); t.TotalPages(); });
    })).GeneratePdf();
}
