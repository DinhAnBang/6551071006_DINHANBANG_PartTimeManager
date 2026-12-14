using System;
using System.Collections.Generic;

namespace PartTimeManager.Models;

public sealed record AdminDashboardShiftItem(
    string ShiftName,
    string TimeRange,
    string EmployeeName,
    string Position,
    string Status);

public sealed record AdminDashboardSummary(
    int TotalEmployees,
    int ActiveEmployees,
    int PausedEmployees,
    int TodayShiftsCount,
    string ShiftsBreakdownNote,
    int CheckedInCount,
    int OnTimeCount,
    int LateCount,
    double MonthlyPayrollTotal,
    int UnpaidPayrollCount,
    bool HasCalculatedPayrolls,
    IReadOnlyList<AdminDashboardShiftItem> TodayShifts);

public sealed record AdminEmployeeItem(
    int DbEmployeeId,
    int AccountId,
    string EmployeeId,
    string FullName,
    string Gender,
    string DateOfBirth,
    DateTime? RawBirthDate,
    string Phone,
    string Email,
    string Address,
    string Position,
    string HourlyRate,
    double RawHourlyRate,
    string StartDate,
    DateTime? RawStartDate,
    string Username,
    string Status);

public sealed record SaveEmployeeRequest(
    int? DbEmployeeId,
    string EmployeeCode,
    string FullName,
    string? Gender,
    DateTime? DateOfBirth,
    string? Phone,
    string? Email,
    string? Address,
    string Position,
    string HourlyRateText,
    DateTime? StartDate,
    string WorkStatus,
    string Username,
    string Password);

public sealed record AdminShiftItem(
    int DbShiftId,
    string ShiftId,
    string ShiftName,
    string StartTime,
    string EndTime);

public sealed record ShiftSelectOption(
    int Id,
    string ShiftName,
    string StartTime,
    string EndTime)
{
    public override string ToString() => $"{ShiftName} ({StartTime} - {EndTime})";
}

public sealed record EmployeeSelectOption(
    int Id,
    string EmployeeCode,
    string FullName)
{
    public override string ToString() => $"{EmployeeCode} - {FullName}";
}

public sealed record AdminShiftAssignmentItem(
    int DbAssignmentId,
    int DbEmployeeId,
    int DbShiftId,
    string AssignmentId,
    string WorkDate,
    DateTime RawWorkDate,
    string EmployeeId,
    string EmployeeName,
    string ShiftName,
    string StartTime,
    string EndTime,
    string Status);

public sealed record AdminAttendanceItem(
    int DbAssignmentId,
    long? DbAttendanceId,
    string AttendanceId,
    string WorkDate,
    string EmployeeId,
    string EmployeeName,
    string ShiftName,
    string ScheduledStart,
    string ScheduledEnd,
    string ActualCheckIn,
    string ActualCheckOut,
    string TotalHours,
    string Status,
    string AdjustReason);

public sealed record AdminAttendanceSummary(
    IReadOnlyList<AdminAttendanceItem> Items,
    int LateCount,
    int AbsentCount,
    int AdjustedCount);

public sealed record AdminPayrollItem(
    int DbEmployeeId,
    string EmployeeId,
    string EmployeeName,
    int RawShifts,
    string TotalShifts,
    double RawHours,
    string TotalHours,
    double RawHourlyRate,
    string HourlyRate,
    double RawTotalPay,
    string TotalPay,
    string PaymentStatus);

public sealed record AdminPayrollDetailItem(
    string WorkDate,
    string ShiftName,
    string TimeRange,
    string Hours,
    string Amount);

public sealed record AdminPayrollSummary(
    IReadOnlyList<AdminPayrollItem> Items,
    int EmployeesCount,
    double TotalHours,
    double TotalAmount,
    double PaidAmount,
    double UnpaidAmount);

public sealed record AdminAccountProfile(
    int AccountId,
    string AccountCode,
    string RoleDisplayName,
    string Username,
    string FullName,
    DateTime? DateOfBirth,
    string? Gender,
    string? Phone,
    string? Email,
    string? Address)
{
    public string Initials => new UserAccount(AccountId, AccountCode, Username, UserRoles.Admin, FullName, true).Initials;
}
