using System;
using System.Collections.Generic;
using Avalonia.Controls;

namespace PartTimeManager.Views;

public partial class EmployeeWindow : Window
{
    public EmployeeWindow()
    {
        InitializeComponent();
        txtCurrentDate.Text = DateTime.Now.ToString("dd/MM/yyyy");
        LoadSamplePreviewData();
    }

    #region Dữ liệu giả lập xem trước giao diện (Tách biệt để dễ xóa khi kết nối database)

    private void LoadSamplePreviewData()
    {
        DateTime today = DateTime.Today;
        string todayText = today.ToString("dd/MM/yyyy");
        string currentTimeText = DateTime.Now.ToString("HH:mm");

        // Thanh tiêu đề
        txtEmployeeFullNameHeader.Text = "Nguyễn Văn An";
        txtEmployeeCodeHeader.Text = "NV001";

        // Tab 01: Chấm công
        txtTodayDate.Text = todayText;
        txtCurrentTime.Text = currentTimeText;
        txtTodayEmployeeId.Text = "NV001";
        txtTodayEmployeeName.Text = "Nguyễn Văn An";
        txtTodayPosition.Text = "Thu ngân";

        var todayShifts = new List<SampleTodayShiftItem>
        {
            new("PC001", "Ca sáng", "07:30", "11:30", "07:28", "11:32", "Đã hoàn thành"),
            new("PC002", "Ca chiều", "13:00", "17:00", "12:57", "--:--", "Đang làm việc"),
            new("PC003", "Ca tối", "18:00", "22:00", "--:--", "--:--", "Chưa vào ca")
        };

        dgTodayShifts.ItemsSource = todayShifts;
        pnlNoShiftsNotice.IsVisible = todayShifts.Count == 0;

        if (todayShifts.Count > 1)
        {
            dgTodayShifts.SelectedIndex = 1;
            var selectedShift = todayShifts[1];
            txtSelectedAssignmentId.Text = selectedShift.AssignmentId;
            txtSelectedShiftName.Text = selectedShift.ShiftName;
            txtSelectedShiftStart.Text = selectedShift.ScheduledStart;
            txtSelectedShiftEnd.Text = selectedShift.ScheduledEnd;
            txtSelectedCheckIn.Text = selectedShift.ActualCheckIn;
            txtSelectedCheckOut.Text = selectedShift.ActualCheckOut;
            txtSelectedTotalTime.Text = "Đang tính...";
            txtSelectedShiftStatus.Text = selectedShift.Status;
        }

        // Tab 02: Lịch làm việc
        dpScheduleFrom.SelectedDate = new DateTimeOffset(today);
        dpScheduleTo.SelectedDate = new DateTimeOffset(today.AddDays(6));

        var scheduleItems = new List<SampleScheduleItem>
        {
            new(today.ToString("dd/MM/yyyy"), GetVietnameseDayOfWeek(today.DayOfWeek), "Ca sáng", "07:30", "11:30", "Thu ngân", "Đã hoàn thành"),
            new(today.ToString("dd/MM/yyyy"), GetVietnameseDayOfWeek(today.DayOfWeek), "Ca chiều", "13:00", "17:00", "Thu ngân", "Đang làm việc"),
            new(today.AddDays(1).ToString("dd/MM/yyyy"), GetVietnameseDayOfWeek(today.AddDays(1).DayOfWeek), "Ca sáng", "07:30", "11:30", "Thu ngân", "Chưa vào ca"),
            new(today.AddDays(2).ToString("dd/MM/yyyy"), GetVietnameseDayOfWeek(today.AddDays(2).DayOfWeek), "Ca tối", "18:00", "22:00", "Thu ngân", "Chưa vào ca"),
            new(today.AddDays(4).ToString("dd/MM/yyyy"), GetVietnameseDayOfWeek(today.AddDays(4).DayOfWeek), "Ca chiều", "13:00", "17:00", "Thu ngân", "Chưa vào ca")
        };

        dgMySchedule.ItemsSource = scheduleItems;
        txtScheduleTotalShifts.Text = $"{scheduleItems.Count} ca";
        txtScheduleTotalHours.Text = "20 giờ";

        // Tab 03: Lịch sử chấm công
        var monthStart = new DateTime(today.Year, today.Month, 1);
        dpAttendanceFrom.SelectedDate = new DateTimeOffset(monthStart);
        dpAttendanceTo.SelectedDate = new DateTimeOffset(today);

        var attendanceItems = new List<SampleAttendanceHistoryItem>
        {
            new(monthStart.ToString("dd/MM/yyyy"), "Ca sáng", "07:30", "11:30", "07:28", "11:30", "4,0 giờ", "Đã hoàn thành"),
            new(monthStart.AddDays(1).ToString("dd/MM/yyyy"), "Ca chiều", "13:00", "17:00", "13:15", "17:15", "4,0 giờ", "Đi muộn"),
            new(monthStart.AddDays(2).ToString("dd/MM/yyyy"), "Ca sáng", "07:30", "11:30", "07:29", "11:00", "3,5 giờ", "Về sớm"),
            new(monthStart.AddDays(3).ToString("dd/MM/yyyy"), "Ca tối", "18:00", "22:00", "--:--", "--:--", "0 giờ", "Vắng mặt"),
            new(monthStart.AddDays(4).ToString("dd/MM/yyyy"), "Ca chiều", "13:00", "17:00", "12:55", "17:00", "4,0 giờ", "Đã hoàn thành")
        };

        dgMyAttendance.ItemsSource = attendanceItems;
        txtTotalCompletedShifts.Text = "4 ca";
        txtTotalWorkedHours.Text = "15,5 giờ";
        txtLateCount.Text = "1 lần";
        txtEarlyLeaveCount.Text = "1 lần";
        txtAbsentCount.Text = "1 ca";

        // Tab 04: Tiền công cá nhân
        cbPayrollMonth.SelectedIndex = Math.Clamp(today.Month - 1, 0, 11);
        cbPayrollYear.SelectedIndex = today.Year switch
        {
            2024 => 0,
            2025 => 1,
            _ => 2
        };

        txtPayrollEmployeeId.Text = "NV001";
        txtPayrollEmployeeName.Text = "Nguyễn Văn An";
        txtPayrollHourlyRate.Text = "28.000 VNĐ/giờ";
        txtPayrollCompletedShifts.Text = "4 ca";
        txtPayrollTotalHours.Text = "15,5 giờ";
        txtPayrollTotalAmount.Text = "434.000 VNĐ";
        txtPayrollPaymentStatus.Text = "Chưa thanh toán";

        var payrollItems = new List<SamplePayrollDetailItem>
        {
            new(monthStart.ToString("dd/MM/yyyy"), "Ca sáng", "07:28", "11:30", "4,0 giờ", "28.000 VNĐ", "112.000 VNĐ"),
            new(monthStart.AddDays(1).ToString("dd/MM/yyyy"), "Ca chiều", "13:15", "17:15", "4,0 giờ", "28.000 VNĐ", "112.000 VNĐ"),
            new(monthStart.AddDays(2).ToString("dd/MM/yyyy"), "Ca sáng", "07:29", "11:00", "3,5 giờ", "28.000 VNĐ", "98.000 VNĐ"),
            new(monthStart.AddDays(4).ToString("dd/MM/yyyy"), "Ca chiều", "12:55", "17:00", "4,0 giờ", "28.000 VNĐ", "112.000 VNĐ")
        };

        dgMyPayroll.ItemsSource = payrollItems;
        txtPayrollFooterTotal.Text = "434.000 VNĐ";

        // Tab 05: Thông tin cá nhân
        txtEmployeeId.Text = "NV001";
        txtUsername.Text = "nv.an";
        txtFullName.Text = "Nguyễn Văn An";
        txtRole.Text = "Nhân viên";
        dpBirthDate.SelectedDate = new DateTimeOffset(new DateTime(2004, 5, 18));
        cbGender.SelectedIndex = 0;
        txtPhone.Text = "0912345678";
        txtEmail.Text = "nguyenvanan@example.com";
        txtAddress.Text = "123 Đường Lê Lợi, Quận 1, TP. Hồ Chí Minh";
        txtPosition.Text = "Thu ngân";
        txtStartDate.Text = "15/01/2026";
        txtHourlyRate.Text = "28.000 VNĐ";
        txtWorkStatus.Text = "Đang làm việc";
    }

    private static string GetVietnameseDayOfWeek(DayOfWeek dayOfWeek) => dayOfWeek switch
    {
        DayOfWeek.Monday => "Thứ Hai",
        DayOfWeek.Tuesday => "Thứ Ba",
        DayOfWeek.Wednesday => "Thứ Tư",
        DayOfWeek.Thursday => "Thứ Năm",
        DayOfWeek.Friday => "Thứ Sáu",
        DayOfWeek.Saturday => "Thứ Bảy",
        DayOfWeek.Sunday => "Chủ Nhật",
        _ => string.Empty
    };

    internal sealed record SampleTodayShiftItem(
        string AssignmentId,
        string ShiftName,
        string ScheduledStart,
        string ScheduledEnd,
        string ActualCheckIn,
        string ActualCheckOut,
        string Status);

    internal sealed record SampleScheduleItem(
        string WorkDate,
        string DayOfWeek,
        string ShiftName,
        string StartTime,
        string EndTime,
        string Position,
        string Status);

    internal sealed record SampleAttendanceHistoryItem(
        string WorkDate,
        string ShiftName,
        string ScheduledStart,
        string ScheduledEnd,
        string ActualCheckIn,
        string ActualCheckOut,
        string TotalHours,
        string Status);

    internal sealed record SamplePayrollDetailItem(
        string WorkDate,
        string ShiftName,
        string ActualCheckIn,
        string ActualCheckOut,
        string WorkHours,
        string HourlyRate,
        string Amount);

    #endregion
}
