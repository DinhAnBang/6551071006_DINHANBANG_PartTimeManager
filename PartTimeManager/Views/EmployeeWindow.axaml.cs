using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace PartTimeManager.Views;

public partial class EmployeeWindow : Window
{
    private readonly DispatcherTimer _clockTimer;

    public EmployeeWindow()
    {
        InitializeComponent();

        DateTime now = DateTime.Now;
        txtCurrentDate.Text = now.ToString("dd/MM/yyyy");
        txtCurrentTime.Text = now.ToString("HH:mm:ss");

        _clockTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _clockTimer.Tick += (_, _) =>
        {
            txtCurrentTime.Text = DateTime.Now.ToString("HH:mm:ss");
        };
        _clockTimer.Start();

        NavigateToPage(0);
        LoadSamplePreviewData();
    }

    protected override void OnClosed(EventArgs e)
    {
        _clockTimer.Stop();
        base.OnClosed(e);
    }

    #region Tương tác giao diện (Navigation, Quick Filters & Password Toggle)

    private void OnNavItemClick(object? sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string tag } && int.TryParse(tag, out int pageIndex))
        {
            NavigateToPage(pageIndex);
        }
    }

    private void NavigateToPage(int pageIndex)
    {
        tabMain.SelectedIndex = pageIndex;

        navCheckInOut.IsChecked = pageIndex == 0;
        navSchedule.IsChecked = pageIndex == 1;
        navAttendanceHistory.IsChecked = pageIndex == 2;
        navPayroll.IsChecked = pageIndex == 3;
        navProfile.IsChecked = pageIndex == 4;

        (txtPageTitle.Text, txtPageSubtitle.Text) = pageIndex switch
        {
            0 => ("Chấm công hôm nay", "Chọn ca làm được phân công để chấm công vào / ra nhanh chóng"),
            1 => ("Lịch làm việc cá nhân", "Theo dõi các ca làm đã được phân công theo ngày hoặc theo tuần"),
            2 => ("Lịch sử chấm công", "Xem lại chi tiết giờ vào/ra và thống kê chuyên cần cá nhân"),
            3 => ("Tiền công cá nhân", "Kiểm tra tổng số giờ làm, đơn giá và trạng thái thanh toán theo tháng"),
            4 => ("Thông tin cá nhân", "Xem hồ sơ công việc, cập nhật thông tin liên hệ và đổi mật khẩu"),
            _ => ("PartTimeManager", string.Empty)
        };
    }

    private void OnScheduleThisWeekClick(object? sender, RoutedEventArgs e)
    {
        DateTime today = DateTime.Today;
        int diffFromMonday = ((int)today.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        DateTime monday = today.AddDays(-diffFromMonday);
        DateTime sunday = monday.AddDays(6);

        dpScheduleFrom.SelectedDate = new DateTimeOffset(monday);
        dpScheduleTo.SelectedDate = new DateTimeOffset(sunday);
        SetStatusMessage($"Đã chọn khoảng lịch tuần này ({monday:dd/MM} - {sunday:dd/MM})");
    }

    private void OnScheduleNext7DaysClick(object? sender, RoutedEventArgs e)
    {
        DateTime today = DateTime.Today;
        DateTime end = today.AddDays(6);

        dpScheduleFrom.SelectedDate = new DateTimeOffset(today);
        dpScheduleTo.SelectedDate = new DateTimeOffset(end);
        SetStatusMessage($"Đã chọn lịch 7 ngày tới ({today:dd/MM} - {end:dd/MM})");
    }

    private void OnAttendanceThisMonthClick(object? sender, RoutedEventArgs e)
    {
        DateTime today = DateTime.Today;
        DateTime monthStart = new DateTime(today.Year, today.Month, 1);

        dpAttendanceFrom.SelectedDate = new DateTimeOffset(monthStart);
        dpAttendanceTo.SelectedDate = new DateTimeOffset(today);
        SetStatusMessage($"Đã chọn khoảng lịch sử tháng {today:MM/yyyy}");
    }

    private void OnShowPasswordChanged(object? sender, RoutedEventArgs e)
    {
        char mask = chkShowPassword.IsChecked == true ? '\0' : '*';
        txtCurrentPassword.PasswordChar = mask;
        txtNewPassword.PasswordChar = mask;
        txtConfirmNewPassword.PasswordChar = mask;
    }

    private void SetStatusMessage(string message)
    {
        txtStatusMessage.Text = message;
    }

    #endregion

    #region Dữ liệu giả lập xem trước giao diện (Tách biệt để dễ xóa khi kết nối database)

    private ObservableCollection<SampleTodayShiftItem> _sampleTodayShifts = [];

    private void LoadSamplePreviewData()
    {
        DateTime today = DateTime.Today;
        string todayText = today.ToString("dd/MM/yyyy");

        // Thanh thông tin nhân viên ở Sidebar
        txtEmployeeFullNameHeader.Text = "Nguyễn Văn An";
        txtEmployeeCodeHeader.Text = "NV001";
        txtEmployeeInitials.Text = "VA";

        // Tab 01: Chấm công hôm nay
        txtTodayDate.Text = todayText;
        txtTodayEmployeeId.Text = "NV001";
        txtTodayEmployeeName.Text = "Nguyễn Văn An";
        txtTodayPosition.Text = "Thu ngân";

        _sampleTodayShifts =
        [
            new("PC001", "Ca sáng", "07:30", "11:30", "07:28", "11:32", "Đã hoàn thành"),
            new("PC002", "Ca chiều", "13:00", "17:00", "12:57", "--:--", "Đang làm việc"),
            new("PC003", "Ca tối", "18:00", "22:00", "--:--", "--:--", "Chưa vào ca")
        ];

        dgTodayShifts.ItemsSource = _sampleTodayShifts;
        pnlNoShiftsNotice.IsVisible = _sampleTodayShifts.Count == 0;

        dgTodayShifts.SelectionChanged += OnSampleTodayShiftSelectionChanged;
        btnCheckIn.Click += OnSampleCheckInClick;
        btnCheckOut.Click += OnSampleCheckOutClick;

        if (_sampleTodayShifts.Count > 1)
        {
            dgTodayShifts.SelectedIndex = 1;
        }
        else if (_sampleTodayShifts.Count > 0)
        {
            dgTodayShifts.SelectedIndex = 0;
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

        SetStatusMessage("Sẵn sàng (đang hiển thị dữ liệu xem trước)");
    }

    private void OnSampleTodayShiftSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (dgTodayShifts.SelectedItem is not SampleTodayShiftItem selectedShift)
        {
            ClearSelectedShiftPanel();
            return;
        }

        UpdateSelectedShiftPanel(selectedShift);
    }

    private void OnSampleCheckInClick(object? sender, RoutedEventArgs e)
    {
        if (dgTodayShifts.SelectedItem is not SampleTodayShiftItem selectedShift || selectedShift.ActualCheckIn != "--:--")
        {
            return;
        }

        int index = dgTodayShifts.SelectedIndex;
        string nowTime = DateTime.Now.ToString("HH:mm");
        SampleTodayShiftItem updated = selectedShift with
        {
            ActualCheckIn = nowTime,
            Status = "Đang làm việc"
        };

        _sampleTodayShifts[index] = updated;
        dgTodayShifts.SelectedIndex = index;
        UpdateSelectedShiftPanel(updated);
        SetStatusMessage($"Đã chấm công vào {updated.ShiftName} lúc {nowTime} (xem trước)");
    }

    private void OnSampleCheckOutClick(object? sender, RoutedEventArgs e)
    {
        if (dgTodayShifts.SelectedItem is not SampleTodayShiftItem selectedShift ||
            selectedShift.ActualCheckIn == "--:--" ||
            selectedShift.ActualCheckOut != "--:--")
        {
            return;
        }

        int index = dgTodayShifts.SelectedIndex;
        string nowTime = DateTime.Now.ToString("HH:mm");
        SampleTodayShiftItem updated = selectedShift with
        {
            ActualCheckOut = nowTime,
            Status = "Đã hoàn thành"
        };

        _sampleTodayShifts[index] = updated;
        dgTodayShifts.SelectedIndex = index;
        UpdateSelectedShiftPanel(updated);
        SetStatusMessage($"Đã chấm công ra {updated.ShiftName} lúc {nowTime} (xem trước)");
    }

    private void UpdateSelectedShiftPanel(SampleTodayShiftItem shift)
    {
        txtSelectedAssignmentId.Text = shift.AssignmentId;
        txtSelectedShiftName.Text = shift.ShiftName;
        txtSelectedShiftStart.Text = shift.ScheduledStart;
        txtSelectedShiftEnd.Text = shift.ScheduledEnd;
        txtSelectedCheckIn.Text = shift.ActualCheckIn;
        txtSelectedCheckOut.Text = shift.ActualCheckOut;
        txtSelectedShiftStatus.Text = shift.Status;
        txtSelectedTotalTime.Text = CalculateWorkedDurationText(shift.ActualCheckIn, shift.ActualCheckOut);

        bool hasCheckIn = shift.ActualCheckIn != "--:--";
        bool hasCheckOut = shift.ActualCheckOut != "--:--";
        btnCheckIn.IsEnabled = !hasCheckIn;
        btnCheckOut.IsEnabled = hasCheckIn && !hasCheckOut;
    }

    private void ClearSelectedShiftPanel()
    {
        txtSelectedAssignmentId.Text = "--";
        txtSelectedShiftName.Text = string.Empty;
        txtSelectedShiftStart.Text = "--:--";
        txtSelectedShiftEnd.Text = "--:--";
        txtSelectedCheckIn.Text = "--:--";
        txtSelectedCheckOut.Text = "--:--";
        txtSelectedShiftStatus.Text = "Chưa chọn ca";
        txtSelectedTotalTime.Text = "0 giờ 00 phút";
        btnCheckIn.IsEnabled = false;
        btnCheckOut.IsEnabled = false;
    }

    private static string CalculateWorkedDurationText(string checkInText, string checkOutText)
    {
        if (checkInText == "--:--")
        {
            return "0 giờ 00 phút";
        }

        if (checkOutText == "--:--")
        {
            return "Đang trong ca...";
        }

        if (TimeSpan.TryParse(checkInText, out TimeSpan checkIn) &&
            TimeSpan.TryParse(checkOutText, out TimeSpan checkOut) &&
            checkOut >= checkIn)
        {
            TimeSpan duration = checkOut - checkIn;
            return $"{(int)duration.TotalHours} giờ {duration.Minutes:00} phút";
        }

        return "--";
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
