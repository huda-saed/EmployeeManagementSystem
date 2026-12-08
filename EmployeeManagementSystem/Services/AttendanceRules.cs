using EmployeeManagementSystem.Models;

namespace EmployeeManagementSystem.Services;

public static class AttendanceRules
{
    /// <summary>Check-ins after this time are marked Late.</summary>
    public static readonly TimeSpan LateAfter = new(9, 15, 0);

    public static AttendanceStatus Resolve(AttendanceStatus requested, TimeSpan? checkIn) =>
        requested == AttendanceStatus.Present && checkIn.HasValue && checkIn.Value > LateAfter ? AttendanceStatus.Late : requested;

    public static TimeSpan? ParseTime(string s) => TimeSpan.TryParse(s, out var t) ? t : null;
}
