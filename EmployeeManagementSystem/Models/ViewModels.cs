using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EmployeeManagementSystem.Models;

public class LoginVm
{
    [Required, EmailAddress] public string Email { get; set; }
    [Required, DataType(DataType.Password)] public string Password { get; set; }
    [Display(Name = "Remember me")] public bool RememberMe { get; set; }
}

public class EmployeeFormVm
{
    public int Id { get; set; }
    public string EmployeeCode { get; set; }
    [Required, StringLength(60), Display(Name = "First name")] public string FirstName { get; set; }
    [Required, StringLength(60), Display(Name = "Last name")] public string LastName { get; set; }
    [Required, EmailAddress, StringLength(150)] public string Email { get; set; }
    [Phone, StringLength(30)] public string Phone { get; set; }
    [StringLength(250)] public string Address { get; set; }
    [Required, StringLength(100), Display(Name = "Job title")] public string JobTitle { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Select a department"), Display(Name = "Department")] public int DepartmentId { get; set; }
    [DataType(DataType.Date), Display(Name = "Hire date")] public DateTime HireDate { get; set; } = DateTime.Today;
    [Range(0, 100000000), Display(Name = "Basic salary")] public decimal BasicSalary { get; set; }
    [Display(Name = "Active")] public bool IsActive { get; set; } = true;
    [Display(Name = "Profile picture")] public IFormFile Photo { get; set; }
    [DataType(DataType.Password), Display(Name = "Login password")] public string Password { get; set; }
    public IEnumerable<SelectListItem> Departments { get; set; } = new List<SelectListItem>();
}

public class DashboardVm
{
    public int TotalEmployees, ActiveEmployees, TotalDepartments, PendingLeaves;
    public int PresentToday, LateToday, AbsentToday;
    public decimal PayrollThisMonth;
    public string PayrollMonthLabel;
    public List<string> DeptLabels = new(); public List<int> DeptCounts = new();
    public List<string> TrendLabels = new(); public List<int> TrendPresent = new(), TrendLate = new(), TrendAbsent = new();
    public List<string> PayLabels = new(); public List<decimal> PayValues = new();
    public List<ActivityLog> Recent = new();
}

public class AttendanceRowVm { public Employee Employee { get; set; } public AttendanceRecord Record { get; set; } }

public class LeaveRowVm { public LeaveRequest Request { get; set; } public int Remaining { get; set; } }

public class LeaveBalanceVm { public LeaveType Type { get; set; } public int Used { get; set; } public int Remaining => Math.Max(0, Type.DaysPerYear - Used); }

public class ApplyLeaveVm
{
    [Required, Display(Name = "Leave type")] public int LeaveTypeId { get; set; }
    [Required, DataType(DataType.Date), Display(Name = "Start date")] public DateTime StartDate { get; set; } = DateTime.Today;
    [Required, DataType(DataType.Date), Display(Name = "End date")] public DateTime EndDate { get; set; } = DateTime.Today;
    [Required, StringLength(500)] public string Reason { get; set; }
    public IEnumerable<SelectListItem> Types { get; set; } = new List<SelectListItem>();
    public List<LeaveBalanceVm> Balances { get; set; } = new();
}

public class ProfileVm
{
    public Employee Employee { get; set; }
    [Phone, StringLength(30)] public string Phone { get; set; }
    [StringLength(250)] public string Address { get; set; }
    public IFormFile Photo { get; set; }
}

public class ChangePasswordVm
{
    [Required, DataType(DataType.Password), Display(Name = "Current password")] public string CurrentPassword { get; set; }
    [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 8), Display(Name = "New password")] public string NewPassword { get; set; }
    [DataType(DataType.Password), Compare("NewPassword", ErrorMessage = "Passwords do not match."), Display(Name = "Confirm password")] public string ConfirmPassword { get; set; }
}
