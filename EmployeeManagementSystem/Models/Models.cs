using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace EmployeeManagementSystem.Models;

public enum AttendanceStatus { Present, Absent, Late }
public enum LeaveStatus { Pending, Approved, Rejected }

public class ApplicationUser : IdentityUser
{
    [StringLength(150)] public string FullName { get; set; } = "";
}

public class Department
{
    public int Id { get; set; }
    [Required, StringLength(100)] public string Name { get; set; }
    [StringLength(500)] public string Description { get; set; }
    public ICollection<Employee> Employees { get; set; } = new List<Employee>();
}

public class Employee
{
    public int Id { get; set; }
    [StringLength(20)] public string EmployeeCode { get; set; }
    [Required, StringLength(60)] public string FirstName { get; set; }
    [Required, StringLength(60)] public string LastName { get; set; }
    [Required, EmailAddress, StringLength(150)] public string Email { get; set; }
    [Phone, StringLength(30)] public string Phone { get; set; }
    [StringLength(250)] public string Address { get; set; }
    [Required, StringLength(100)] public string JobTitle { get; set; }
    public int DepartmentId { get; set; }
    public Department Department { get; set; }
    [DataType(DataType.Date)] public DateTime HireDate { get; set; } = DateTime.Today;
    public decimal BasicSalary { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] PhotoData { get; set; }
    [StringLength(50)] public string PhotoContentType { get; set; }
    public string UserId { get; set; }
    public string FullName => $"{FirstName} {LastName}";
}

public class AttendanceRecord
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; }
    public DateTime Date { get; set; }
    public TimeSpan? CheckIn { get; set; }
    public TimeSpan? CheckOut { get; set; }
    public AttendanceStatus Status { get; set; }
}

public class SalaryRecord
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; }
    [Range(1, 12)] public int Month { get; set; }
    [Range(2000, 2100)] public int Year { get; set; }
    [Range(0, 100000000)] public decimal BasicSalary { get; set; }
    [Range(0, 100000000)] public decimal Allowances { get; set; }
    [Range(0, 100000000)] public decimal Deductions { get; set; }
    public decimal NetSalary { get; set; }
    public DateTime GeneratedOn { get; set; } = DateTime.UtcNow;
}

public class LeaveType
{
    public int Id { get; set; }
    [Required, StringLength(60)] public string Name { get; set; }
    [Range(0, 365)] public int DaysPerYear { get; set; }
}

public class LeaveRequest
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; }
    public int LeaveTypeId { get; set; }
    public LeaveType LeaveType { get; set; }
    [DataType(DataType.Date)] public DateTime StartDate { get; set; }
    [DataType(DataType.Date)] public DateTime EndDate { get; set; }
    [Required, StringLength(500)] public string Reason { get; set; }
    public LeaveStatus Status { get; set; } = LeaveStatus.Pending;
    [StringLength(500)] public string AdminComment { get; set; }
    public DateTime RequestedOn { get; set; } = DateTime.UtcNow;
    public int Days => (EndDate.Date - StartDate.Date).Days + 1;
}

public class ActivityLog
{
    public int Id { get; set; }
    [StringLength(300)] public string Message { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}
