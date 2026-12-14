using System;
using System.Collections.Generic;
using PartTimeManager.Helpers;

namespace PartTimeManager.Models;

public sealed record OperationResult(bool Success, string Message);

public sealed record EmployeeProfile(
    int EmployeeId,
    int AccountId,
    string EmployeeCode,
    string Username,
    string RoleDisplayName,
    string FullName,
    string? Gender,
    DateTime? DateOfBirth,
    string? Phone,
    string? Email,
    string? Address,
    string Position,
    double HourlyRate,
    DateTime? StartDate,
    string WorkStatus)
{
    public string Initials
    {
        get
        {
            if (string.IsNullOrWhiteSpace(FullName))
            {
                return EmployeeCode.Length >= 2 ? EmployeeCode[..2].ToUpperInvariant() : "NV";
            }

            string[] parts = FullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1)
            {
                return parts[0].Length >= 2
                    ? parts[0][..2].ToUpperInvariant()
                    : parts[0].ToUpperInvariant();
            }

            char first = char.ToUpperInvariant(parts[^2][0]);
            char second = char.ToUpperInvariant(parts[^1][0]);
            return string.Concat(first, second);
        }
    }

    public string PositionDisplay => string.IsNullOrWhiteSpace(Position) ? "Chưa phân công" : Position;
    public string StartDateDisplay => StartDate.HasValue ? StartDate.Value.ToString("dd/MM/yyyy") : "Chưa cập nhật";
    public string HourlyRateDisplay => FormatHelper.FormatCurrency(HourlyRate);
    public string HourlyRatePerHourDisplay => FormatHelper.FormatHourlyRate(HourlyRate);
}

public sealed record EmployeeTodayShiftItem(
    int DbAssignmentId,
    string AssignmentId,
    string ShiftName,
    string ScheduledStart,
    string ScheduledEnd,
    string ActualCheckIn,
    string ActualCheckOut,
    string Status);

public sealed record EmployeeScheduleItem(
    string WorkDate,
    string DayOfWeek,
    string ShiftName,
    string StartTime,
    string EndTime,
    string Position,
    string Status);

public sealed record EmployeeScheduleSummary(
    IReadOnlyList<EmployeeScheduleItem> Items,
    int TotalShifts,
    double TotalScheduledHours);

public sealed record EmployeeAttendanceItem(
    string WorkDate,
    string ShiftName,
    string ScheduledStart,
    string ScheduledEnd,
    string ActualCheckIn,
    string ActualCheckOut,
    string TotalHours,
    string Status);

public sealed record EmployeeAttendanceSummary(
    IReadOnlyList<EmployeeAttendanceItem> Items,
    int CompletedShifts,
    double TotalWorkedHours,
    int LateCount,
    int EarlyLeaveCount,
    int AbsentCount);

public sealed record EmployeePayrollItem(
    string WorkDate,
    string ShiftName,
    string ActualCheckIn,
    string ActualCheckOut,
    string WorkHours,
    string HourlyRate,
    string Amount);

public sealed record EmployeePayrollSummary(
    IReadOnlyList<EmployeePayrollItem> Items,
    double AppliedHourlyRate,
    int CompletedShifts,
    double TotalHours,
    double TotalAmount,
    string PaymentStatus,
    bool IsPaid);
