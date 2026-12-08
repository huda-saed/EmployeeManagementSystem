using EmployeeManagementSystem.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagementSystem.Data;

public static class DbSeeder
{
    public static async Task InitializeAsync(IServiceProvider sp)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        var cfg = sp.GetRequiredService<IConfiguration>();
        var log = sp.GetRequiredService<ILoggerFactory>().CreateLogger("Seeder");
        var roles = sp.GetRequiredService<RoleManager<IdentityRole>>();
        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();

        if (db.Database.GetMigrations().Any()) await db.Database.MigrateAsync();
        else await db.Database.EnsureCreatedAsync();

        foreach (var r in new[] { "Admin", "Employee" })
            if (!await roles.RoleExistsAsync(r)) await roles.CreateAsync(new IdentityRole(r));

        if (!await db.LeaveTypes.AnyAsync())
        {
            db.LeaveTypes.AddRange(
                new LeaveType { Name = "Annual Leave", DaysPerYear = 20 },
                new LeaveType { Name = "Sick Leave", DaysPerYear = 10 },
                new LeaveType { Name = "Casual Leave", DaysPerYear = 7 },
                new LeaveType { Name = "Maternity/Paternity Leave", DaysPerYear = 30 });
            await db.SaveChangesAsync();
        }

        // Admin account: credentials come from configuration (user-secrets / App Service settings), never from code.
        var adminEmail = cfg["Seed:AdminEmail"];
        var adminPwd = cfg["Seed:AdminPassword"];
        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPwd) && await users.FindByEmailAsync(adminEmail) == null)
        {
            var admin = new ApplicationUser { UserName = adminEmail, Email = adminEmail, FullName = "System Administrator", EmailConfirmed = true };
            var res = await users.CreateAsync(admin, adminPwd);
            if (res.Succeeded) await users.AddToRoleAsync(admin, "Admin");
            else log.LogError("Admin seed failed: {Errors}", string.Join("; ", res.Errors.Select(e => e.Description)));
        }
        else if (string.IsNullOrWhiteSpace(adminPwd)) log.LogWarning("Seed:AdminPassword not set - no admin account created.");

        if (await db.Employees.AnyAsync()) return;

        var depts = new[]
        {
            new Department { Name = "Human Resources", Description = "Recruitment, onboarding and employee relations" },
            new Department { Name = "Engineering", Description = "Software development and infrastructure" },
            new Department { Name = "Finance", Description = "Accounting, budgeting and payroll" },
            new Department { Name = "Marketing", Description = "Brand, campaigns and communications" },
            new Department { Name = "Sales", Description = "Customer acquisition and account management" },
            new Department { Name = "Customer Support", Description = "Helpdesk and customer success" }
        };
        db.Departments.AddRange(depts);
        await db.SaveChangesAsync();

        var data = new (string F, string L, string Title, int D, decimal Sal)[]
        {
            ("Sarah","Johnson","HR Manager",0,5200),("Michael","Chen","Senior Software Engineer",1,7800),
            ("Emily","Davis","Software Engineer",1,6200),("David","Wilson","DevOps Engineer",1,7000),
            ("Olivia","Martinez","Financial Analyst",2,5600),("James","Anderson","Accountant",2,4800),
            ("Sophia","Taylor","Marketing Lead",3,5400),("Daniel","Thomas","Content Strategist",3,4300),
            ("Ava","Moore","Sales Executive",4,4600),("Liam","Jackson","Account Manager",4,5100),
            ("Isabella","White","Support Specialist",5,3800),("Noah","Harris","Support Team Lead",5,4700)
        };
        var empPwd = cfg["Seed:EmployeePassword"];
        var emps = new List<Employee>();
        var i = 1;
        foreach (var d in data)
        {
            var email = $"{d.F}.{d.L}@company.com".ToLower();
            string uid = null;
            if (!string.IsNullOrWhiteSpace(empPwd))
            {
                var u = new ApplicationUser { UserName = email, Email = email, FullName = $"{d.F} {d.L}", EmailConfirmed = true };
                if ((await users.CreateAsync(u, empPwd)).Succeeded) { await users.AddToRoleAsync(u, "Employee"); uid = u.Id; }
            }
            emps.Add(new Employee
            {
                EmployeeCode = $"EMP{i++:D4}", FirstName = d.F, LastName = d.L, Email = email, JobTitle = d.Title,
                Phone = $"+1 555 01{i:D2}", Address = $"{100 + i} Main Street, Springfield",
                DepartmentId = depts[d.D].Id, BasicSalary = d.Sal, HireDate = DateTime.Today.AddDays(-90 * i - 30),
                IsActive = d.F != "Noah", UserId = uid
            });
        }
        db.Employees.AddRange(emps);
        await db.SaveChangesAsync();

        var rnd = new Random(42);
        for (var day = 0; day < 30; day++)
        {
            var date = DateTime.Today.AddDays(-day);
            if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            foreach (var e in emps.Where(x => x.IsActive))
            {
                var roll = rnd.Next(100);
                var status = roll < 80 ? AttendanceStatus.Present : roll < 92 ? AttendanceStatus.Late : AttendanceStatus.Absent;
                if (day == 0 && roll >= 92) continue;
                var inT = status == AttendanceStatus.Late ? new TimeSpan(9, rnd.Next(20, 55), 0) : new TimeSpan(8, rnd.Next(30, 59), 0);
                db.Attendance.Add(new AttendanceRecord
                {
                    EmployeeId = e.Id, Date = date, Status = status,
                    CheckIn = status == AttendanceStatus.Absent ? null : inT,
                    CheckOut = status == AttendanceStatus.Absent || day == 0 ? null : new TimeSpan(17, rnd.Next(0, 45), 0)
                });
            }
        }

        var now = DateTime.Today;
        for (var m = 0; m < 3; m++)
        {
            var dt = now.AddMonths(-m);
            foreach (var e in emps.Where(x => x.IsActive))
            {
                var allow = Math.Round(e.BasicSalary * 0.10m, 2);
                var ded = Math.Round(e.BasicSalary * 0.05m + 50, 2);
                db.SalaryRecords.Add(new SalaryRecord
                {
                    EmployeeId = e.Id, Month = dt.Month, Year = dt.Year, BasicSalary = e.BasicSalary,
                    Allowances = allow, Deductions = ded, NetSalary = e.BasicSalary + allow - ded
                });
            }
        }

        var types = await db.LeaveTypes.ToListAsync();
        db.LeaveRequests.AddRange(
            new LeaveRequest { EmployeeId = emps[2].Id, LeaveTypeId = types[0].Id, StartDate = now.AddDays(10), EndDate = now.AddDays(14), Reason = "Family vacation", Status = LeaveStatus.Pending },
            new LeaveRequest { EmployeeId = emps[4].Id, LeaveTypeId = types[1].Id, StartDate = now.AddDays(-12), EndDate = now.AddDays(-10), Reason = "Flu and fever", Status = LeaveStatus.Approved, AdminComment = "Get well soon." },
            new LeaveRequest { EmployeeId = emps[8].Id, LeaveTypeId = types[2].Id, StartDate = now.AddDays(3), EndDate = now.AddDays(3), Reason = "Personal errand", Status = LeaveStatus.Pending },
            new LeaveRequest { EmployeeId = emps[6].Id, LeaveTypeId = types[0].Id, StartDate = now.AddDays(-30), EndDate = now.AddDays(-28), Reason = "Short trip", Status = LeaveStatus.Rejected, AdminComment = "Campaign launch week." });

        db.Log("System initialised with sample data");
        await db.SaveChangesAsync();
    }
}
