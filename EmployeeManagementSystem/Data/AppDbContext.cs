using EmployeeManagementSystem.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagementSystem.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<AttendanceRecord> Attendance => Set<AttendanceRecord>();
    public DbSet<SalaryRecord> SalaryRecords => Set<SalaryRecord>();
    public DbSet<LeaveType> LeaveTypes => Set<LeaveType>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<ActivityLog> Activities => Set<ActivityLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<Department>().HasIndex(d => d.Name).IsUnique();
        b.Entity<Employee>(e =>
        {
            e.HasIndex(x => x.EmployeeCode).IsUnique();
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.BasicSalary).HasPrecision(18, 2);
            e.Ignore(x => x.FullName);
            e.HasOne(x => x.Department).WithMany(d => d.Employees).HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<AttendanceRecord>(a =>
        {
            a.HasIndex(x => new { x.EmployeeId, x.Date }).IsUnique();
            a.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<SalaryRecord>(s =>
        {
            s.HasIndex(x => new { x.EmployeeId, x.Month, x.Year }).IsUnique();
            s.Property(x => x.BasicSalary).HasPrecision(18, 2);
            s.Property(x => x.Allowances).HasPrecision(18, 2);
            s.Property(x => x.Deductions).HasPrecision(18, 2);
            s.Property(x => x.NetSalary).HasPrecision(18, 2);
            s.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<LeaveRequest>(l =>
        {
            l.Ignore(x => x.Days);
            l.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Cascade);
            l.HasOne(x => x.LeaveType).WithMany().HasForeignKey(x => x.LeaveTypeId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    public void Log(string message) => Activities.Add(new ActivityLog { Message = message });
}
