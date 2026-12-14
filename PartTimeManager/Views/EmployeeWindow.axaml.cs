using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using PartTimeManager.Helpers;
using PartTimeManager.Models;
using PartTimeManager.Services;

namespace PartTimeManager.Views;

public partial class EmployeeWindow : Window
{
    private readonly DispatcherTimer _clockTimer;
    private readonly EmployeeService _employeeService = new();
    private readonly UserAccount? _currentAccount;
    private readonly ObservableCollection<EmployeeTodayShiftItem> _todayShifts = [];

    private EmployeeProfile? _profile;
    private bool _isInitializing = true;

    public EmployeeWindow() : this(null)
    {
    }

    public EmployeeWindow(UserAccount? currentAccount)
    {
        _currentAccount = currentAccount;
        InitializeComponent();

        DateTime now = DateTime.Now;
        txtCurrentDate.Text = now.ToString("dd/MM/yyyy");
        txtCurrentTime.Text = now.ToString("HH:mm:ss");

        _clockTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _clockTimer.Tick += OnClockTick;
        _clockTimer.Start();

        dgTodayShifts.ItemsSource = _todayShifts;
        NavigateToPage(0);
        InitializeWorkspace();
    }

    protected override void OnClosed(EventArgs e)
    {
        _clockTimer.Stop();
        base.OnClosed(e);
    }

    private void OnClockTick(object? sender, EventArgs e)
    {
        txtCurrentTime.Text = DateTime.Now.ToString("HH:mm:ss");

        if (dgTodayShifts.SelectedItem is EmployeeTodayShiftItem selected &&
            selected.ActualCheckIn != "--:--" &&
            selected.ActualCheckOut == "--:--")
        {
            txtSelectedTotalTime.Text = FormatHelper.FormatDurationText(selected.ActualCheckIn, selected.ActualCheckOut);
        }
    }

    #region Điều hướng & Tương tác chung

    private void OnNavItemClick(object? sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string tag } && int.TryParse(tag, out int pageIndex))
        {
            NavigateToPage(pageIndex);
            RefreshTabData(pageIndex);
        }
    }

    private void OnSidebarProfileClick(object? sender, RoutedEventArgs e)
    {
        NavigateToPage(4);
        RefreshTabData(4);
    }

    private void NavigateToPage(int pageIndex)
    {
        tabMain.SelectedIndex = pageIndex;

        navCheckInOut.IsChecked = pageIndex == 0;
        navSchedule.IsChecked = pageIndex == 1;
        navAttendanceHistory.IsChecked = pageIndex == 2;
        navPayroll.IsChecked = pageIndex == 3;

        borderSidebarAccount.BorderBrush = pageIndex == 4
            ? UiHelper.SidebarActiveBorderBrush
            : UiHelper.SidebarDefaultBorderBrush;

        (txtPageTitle.Text, txtPageSubtitle.Text) = pageIndex switch
        {
            0 => ("Chấm công hôm nay", "Chọn ca làm được phân công để chấm công vào / ra nhanh chóng"),
            1 => ("Lịch làm việc cá nhân", "Theo dõi các ca làm đã được phân công theo ngày hoặc theo tuần"),
            2 => ("Lịch sử chấm công", "Xem lại chi tiết giờ vào/ra và thống kê chuyên cần cá nhân"),
            3 => ("Tiền công cá nhân", "Kiểm tra tổng số giờ làm, đơn giá và trạng thái thanh toán theo tháng"),
            4 => ("Trang cá nhân", "Xem hồ sơ đầy đủ, cập nhật thông tin liên hệ và bảo mật tài khoản"),
            _ => ("PartTimeManager", string.Empty)
        };
    }

    private void OnShowPasswordChanged(object? sender, RoutedEventArgs e)
    {
        char mask = chkShowPassword.IsChecked == true ? '\0' : '*';
        txtCurrentPassword.PasswordChar = mask;
        txtNewPassword.PasswordChar = mask;
        txtConfirmNewPassword.PasswordChar = mask;
    }

    private void OnLogoutClick(object? sender, RoutedEventArgs e)
    {
        App.SwitchMainWindow(this, new MainWindow());
    }

    private void SetStatusMessage(string message, bool isError = false) =>
        UiHelper.SetStatusMessage(txtStatusMessage, statusDot, message, isError);

    #endregion

    #region Khởi tạo & Nạp dữ liệu từ SQLite

    private void InitializeWorkspace()
    {
        _isInitializing = true;
        try
        {
            DateTime today = DateTime.Today;

            dpScheduleFrom.SelectedDate = new DateTimeOffset(today);
            dpScheduleTo.SelectedDate = new DateTimeOffset(today.AddDays(6));

            dpAttendanceFrom.SelectedDate = new DateTimeOffset(new DateTime(today.Year, today.Month, 1));
            dpAttendanceTo.SelectedDate = new DateTimeOffset(today);

            cbPayrollMonth.SelectedIndex = Math.Clamp(today.Month - 1, 0, 11);
            cbPayrollYear.SelectedIndex = today.Year switch
            {
                2024 => 0,
                2025 => 1,
                _ => 2
            };

            if (_currentAccount is null)
            {
                ClearEmptyState();
                return;
            }

            LoadProfileFromDatabase();
            LoadScheduleShiftFilterOptions();
            LoadTodayShifts();
            LoadSchedule();
            LoadAttendanceHistory();
            LoadPayroll();

            SetStatusMessage($"Đã đăng nhập: {_profile?.FullName ?? _currentAccount.FullName} ({_currentAccount.Username})");
        }
        finally
        {
            _isInitializing = false;
        }
    }

    private void RefreshTabData(int pageIndex)
    {
        if (_currentAccount is null || _profile is null)
        {
            return;
        }

        switch (pageIndex)
        {
            case 0:
                LoadTodayShifts();
                break;
            case 1:
                LoadScheduleShiftFilterOptions();
                LoadSchedule();
                break;
            case 2:
                LoadAttendanceHistory();
                break;
            case 3:
                LoadPayroll();
                break;
            case 4:
                LoadProfileFromDatabase();
                break;
        }
    }

    private void LoadProfileFromDatabase()
    {
        if (_currentAccount is null)
        {
            return;
        }

        _profile = _employeeService.GetProfileByAccountId(_currentAccount.Id);
        ApplyProfileToUi();
    }

    private void ApplyProfileToUi()
    {
        if (_profile is null)
        {
            return;
        }

        // Sidebar
        txtEmployeeFullNameHeader.Text = _profile.FullName;
        txtEmployeeCodeHeader.Text = _profile.EmployeeCode;
        txtEmployeeInitials.Text = _profile.Initials;

        // Facebook-style Profile Header & Intro
        txtProfileAvatarInitials.Text = _profile.Initials;
        txtProfileHeaderName.Text = _profile.FullName;
        txtProfileHeaderMeta.Text = $"@{_profile.Username} · Mã NV: {_profile.EmployeeCode} · {_profile.PositionDisplay}";
        txtProfileCoverStatusBadge.Text = _profile.WorkStatus;

        DateTime today = DateTime.Today;
        EmployeeAttendanceSummary monthAttendance = _employeeService.GetAttendanceHistory(
            _profile.EmployeeId,
            new DateTime(today.Year, today.Month, 1),
            today,
            null);
        txtProfileStatShifts.Text = $"{monthAttendance.CompletedShifts} ca";
        txtProfileStatHours.Text = FormatHelper.FormatHours(monthAttendance.TotalWorkedHours);
        txtProfileStatHourlyRate.Text = _profile.HourlyRatePerHourDisplay;

        txtIntroPosition.Text = $"{_profile.PositionDisplay} · PartTimeManager";
        txtIntroEmployeeCode.Text = _profile.EmployeeCode;
        txtIntroUsername.Text = $"@{_profile.Username}";
        txtIntroStartDate.Text = _profile.StartDateDisplay;
        txtIntroWorkDetails.Text = $"{_profile.HourlyRateDisplay} · {_profile.WorkStatus}";
        txtIntroGender.Text = UiHelper.DisplayOrUnset(_profile.Gender);
        txtIntroBirthDate.Text = _profile.DateOfBirth.HasValue
            ? _profile.DateOfBirth.Value.ToString("dd/MM/yyyy")
            : "Chưa cập nhật";
        txtIntroPhone.Text = UiHelper.DisplayOrUnset(_profile.Phone);
        txtIntroEmail.Text = UiHelper.DisplayOrUnset(_profile.Email);
        txtIntroAddress.Text = UiHelper.DisplayOrUnset(_profile.Address);

        // Tab 01: Chấm công hôm nay
        txtTodayDate.Text = today.ToString("dd/MM/yyyy");
        txtTodayEmployeeId.Text = _profile.EmployeeCode;
        txtTodayEmployeeName.Text = _profile.FullName;
        txtTodayPosition.Text = _profile.PositionDisplay;

        // Tab 04: Tiền công cá nhân header
        txtPayrollEmployeeId.Text = _profile.EmployeeCode;
        txtPayrollEmployeeName.Text = _profile.FullName;
        txtPayrollHourlyRate.Text = _profile.HourlyRatePerHourDisplay;

        // Tab 05: Hồ sơ công việc (chỉ đọc)
        txtEmployeeId.Text = _profile.EmployeeCode;
        txtUsername.Text = _profile.Username;
        txtRole.Text = _profile.RoleDisplayName;
        txtPosition.Text = _profile.PositionDisplay;
        txtStartDate.Text = _profile.StartDateDisplay;
        txtHourlyRate.Text = _profile.HourlyRateDisplay;
        txtWorkStatus.Text = _profile.WorkStatus;

        // Tab 05: Thông tin cá nhân có thể cập nhật
        txtFullName.Text = _profile.FullName;
        dpBirthDate.SelectedDate = _profile.DateOfBirth.HasValue
            ? new DateTimeOffset(_profile.DateOfBirth.Value)
            : null;
        cbGender.SelectedIndex = UiHelper.GetGenderIndex(_profile.Gender);
        txtPhone.Text = _profile.Phone ?? string.Empty;
        txtEmail.Text = _profile.Email ?? string.Empty;
        txtAddress.Text = _profile.Address ?? string.Empty;
    }

    private void OnJumpToEditProfileClick(object? sender, RoutedEventArgs e)
    {
        txtFullName.BringIntoView();
        txtFullName.Focus();
    }

    private void OnJumpToChangePasswordClick(object? sender, RoutedEventArgs e)
    {
        txtCurrentPassword.BringIntoView();
        txtCurrentPassword.Focus();
    }

    private void ClearEmptyState()
    {
        txtEmployeeFullNameHeader.Text = string.Empty;
        txtEmployeeCodeHeader.Text = string.Empty;
        txtEmployeeInitials.Text = "NV";
        txtTodayDate.Text = DateTime.Today.ToString("dd/MM/yyyy");
        txtTodayEmployeeId.Text = string.Empty;
        txtTodayEmployeeName.Text = string.Empty;
        txtTodayPosition.Text = "--";
        _todayShifts.Clear();
        pnlNoShiftsNotice.IsVisible = true;
        ClearSelectedShiftPanel();

        dgMySchedule.ItemsSource = Array.Empty<EmployeeScheduleItem>();
        txtScheduleTotalShifts.Text = "0 ca";
        txtScheduleTotalHours.Text = "0 giờ";

        dgMyAttendance.ItemsSource = Array.Empty<EmployeeAttendanceItem>();
        txtTotalCompletedShifts.Text = "0 ca";
        txtTotalWorkedHours.Text = "0 giờ";
        txtLateCount.Text = "0 lần";
        txtEarlyLeaveCount.Text = "0 lần";
        txtAbsentCount.Text = "0 ca";

        txtPayrollEmployeeId.Text = string.Empty;
        txtPayrollEmployeeName.Text = string.Empty;
        txtPayrollHourlyRate.Text = "0 VNĐ/giờ";
        txtPayrollCompletedShifts.Text = "0 ca";
        txtPayrollTotalHours.Text = "0 giờ";
        txtPayrollTotalAmount.Text = "0 VNĐ";
        txtPayrollPaymentStatus.Text = "Chưa có dữ liệu";
        txtPayrollPaymentStatus.Foreground = UiHelper.NeutralStatusBrush;
        dgMyPayroll.ItemsSource = Array.Empty<EmployeePayrollItem>();
        txtPayrollFooterTotal.Text = "0 VNĐ";

        SetStatusMessage("Sẵn sàng");
    }

    #endregion

    #region Tab 01: Chấm công hôm nay

    private void LoadTodayShifts(int? selectAssignmentId = null)
    {
        if (_profile is null)
        {
            return;
        }

        txtTodayDate.Text = DateTime.Today.ToString("dd/MM/yyyy");
        List<EmployeeTodayShiftItem> shifts = _employeeService.GetTodayShifts(_profile.EmployeeId, DateTime.Today);

        _todayShifts.Clear();
        foreach (EmployeeTodayShiftItem item in shifts)
        {
            _todayShifts.Add(item);
        }

        pnlNoShiftsNotice.IsVisible = _todayShifts.Count == 0;

        if (_todayShifts.Count == 0)
        {
            dgTodayShifts.SelectedItem = null;
            ClearSelectedShiftPanel();
            return;
        }

        EmployeeTodayShiftItem? toSelect = null;
        if (selectAssignmentId.HasValue)
        {
            toSelect = _todayShifts.FirstOrDefault(s => s.DbAssignmentId == selectAssignmentId.Value);
        }

        toSelect ??= _todayShifts.FirstOrDefault(s => s.Status == "Đang làm việc")
            ?? _todayShifts.FirstOrDefault(s => s.ActualCheckIn == "--:--")
            ?? _todayShifts[0];

        dgTodayShifts.SelectedItem = toSelect;
        UpdateSelectedShiftPanel(toSelect);
    }

    private void OnTodayShiftSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (dgTodayShifts.SelectedItem is not EmployeeTodayShiftItem selectedShift)
        {
            ClearSelectedShiftPanel();
            return;
        }

        UpdateSelectedShiftPanel(selectedShift);
    }

    private void OnCheckInClick(object? sender, RoutedEventArgs e)
    {
        if (_profile is null || dgTodayShifts.SelectedItem is not EmployeeTodayShiftItem selectedShift)
        {
            SetStatusMessage("Vui lòng chọn một ca làm hôm nay để chấm công vào.", isError: true);
            return;
        }

        OperationResult result = _employeeService.CheckIn(_profile.EmployeeId, selectedShift.DbAssignmentId, DateTime.Now);
        if (!result.Success)
        {
            SetStatusMessage(result.Message, isError: true);
            return;
        }

        LoadTodayShifts(selectedShift.DbAssignmentId);
        LoadSchedule();
        LoadAttendanceHistory();
        SetStatusMessage(result.Message);
    }

    private void OnCheckOutClick(object? sender, RoutedEventArgs e)
    {
        if (_profile is null || dgTodayShifts.SelectedItem is not EmployeeTodayShiftItem selectedShift)
        {
            SetStatusMessage("Vui lòng chọn một ca làm để chấm công ra.", isError: true);
            return;
        }

        OperationResult result = _employeeService.CheckOut(_profile.EmployeeId, selectedShift.DbAssignmentId, DateTime.Now);
        if (!result.Success)
        {
            SetStatusMessage(result.Message, isError: true);
            return;
        }

        LoadTodayShifts(selectedShift.DbAssignmentId);
        LoadSchedule();
        LoadAttendanceHistory();
        LoadPayroll();
        SetStatusMessage(result.Message);
    }

    private void UpdateSelectedShiftPanel(EmployeeTodayShiftItem shift)
    {
        txtSelectedAssignmentId.Text = shift.AssignmentId;
        txtSelectedShiftName.Text = shift.ShiftName;
        txtSelectedShiftStart.Text = shift.ScheduledStart;
        txtSelectedShiftEnd.Text = shift.ScheduledEnd;
        txtSelectedCheckIn.Text = shift.ActualCheckIn;
        txtSelectedCheckOut.Text = shift.ActualCheckOut;
        txtSelectedShiftStatus.Text = shift.Status;
        txtSelectedTotalTime.Text = FormatHelper.FormatDurationText(shift.ActualCheckIn, shift.ActualCheckOut);

        bool hasCheckIn = shift.ActualCheckIn != "--:--";
        bool hasCheckOut = shift.ActualCheckOut != "--:--";
        bool isAbsent = shift.Status == "Vắng mặt";

        btnCheckIn.IsEnabled = !hasCheckIn && !isAbsent;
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

    #endregion

    #region Tab 02: Lịch làm việc cá nhân

    private void LoadScheduleShiftFilterOptions()
    {
        string? previousSelection = GetSelectedComboBoxText(cbScheduleShiftFilter);
        List<string> shiftNames = _employeeService.GetAvailableShiftNames();

        var options = new List<ComboBoxItem>
        {
            new() { Content = "Tất cả ca làm" }
        };
        foreach (string name in shiftNames)
        {
            options.Add(new ComboBoxItem { Content = name });
        }

        bool wasInitializing = _isInitializing;
        _isInitializing = true;
        try
        {
            cbScheduleShiftFilter.ItemsSource = options;
            int matchIndex = previousSelection is not null
                ? options.FindIndex(o => string.Equals(o.Content?.ToString(), previousSelection, StringComparison.Ordinal))
                : 0;
            cbScheduleShiftFilter.SelectedIndex = matchIndex >= 0 ? matchIndex : 0;
        }
        finally
        {
            _isInitializing = wasInitializing;
        }
    }

    private void LoadSchedule()
    {
        if (_profile is null)
        {
            return;
        }

        DateTime fromDate = dpScheduleFrom.SelectedDate?.Date ?? DateTime.Today;
        DateTime toDate = dpScheduleTo.SelectedDate?.Date ?? fromDate.AddDays(6);

        if (fromDate > toDate)
        {
            SetStatusMessage("Ngày bắt đầu không được lớn hơn ngày kết thúc.", isError: true);
            return;
        }

        string? shiftFilter = GetSelectedComboBoxText(cbScheduleShiftFilter);
        EmployeeScheduleSummary summary = _employeeService.GetSchedule(_profile.EmployeeId, fromDate, toDate, shiftFilter);

        dgMySchedule.ItemsSource = summary.Items;
        txtScheduleTotalShifts.Text = $"{summary.TotalShifts} ca";
        txtScheduleTotalHours.Text = FormatHelper.FormatHours(summary.TotalScheduledHours);
    }

    private void OnSearchScheduleClick(object? sender, RoutedEventArgs e)
    {
        LoadSchedule();
        int count = (dgMySchedule.ItemsSource as IReadOnlyCollection<EmployeeScheduleItem>)?.Count ?? 0;
        SetStatusMessage($"Đã tải lịch làm việc ({count} ca)");
    }

    private void OnRefreshScheduleClick(object? sender, RoutedEventArgs e)
    {
        DateTime today = DateTime.Today;
        _isInitializing = true;
        try
        {
            dpScheduleFrom.SelectedDate = new DateTimeOffset(today);
            dpScheduleTo.SelectedDate = new DateTimeOffset(today.AddDays(6));
            LoadScheduleShiftFilterOptions();
            cbScheduleShiftFilter.SelectedIndex = 0;
        }
        finally
        {
            _isInitializing = false;
        }

        LoadSchedule();
        SetStatusMessage("Đã làm mới lịch làm việc");
    }

    private void OnScheduleFilterSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        LoadSchedule();
    }

    private void OnScheduleThisWeekClick(object? sender, RoutedEventArgs e)
    {
        DateTime today = DateTime.Today;
        int diffFromMonday = ((int)today.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        DateTime monday = today.AddDays(-diffFromMonday);
        DateTime sunday = monday.AddDays(6);

        dpScheduleFrom.SelectedDate = new DateTimeOffset(monday);
        dpScheduleTo.SelectedDate = new DateTimeOffset(sunday);
        LoadSchedule();
        SetStatusMessage($"Đã tải lịch làm việc tuần này ({monday:dd/MM} - {sunday:dd/MM})");
    }

    private void OnScheduleNext7DaysClick(object? sender, RoutedEventArgs e)
    {
        DateTime today = DateTime.Today;
        DateTime end = today.AddDays(6);

        dpScheduleFrom.SelectedDate = new DateTimeOffset(today);
        dpScheduleTo.SelectedDate = new DateTimeOffset(end);
        LoadSchedule();
        SetStatusMessage($"Đã tải lịch làm việc 7 ngày tới ({today:dd/MM} - {end:dd/MM})");
    }

    #endregion

    #region Tab 03: Lịch sử chấm công

    private void LoadAttendanceHistory()
    {
        if (_profile is null)
        {
            return;
        }

        DateTime today = DateTime.Today;
        DateTime fromDate = dpAttendanceFrom.SelectedDate?.Date ?? new DateTime(today.Year, today.Month, 1);
        DateTime toDate = dpAttendanceTo.SelectedDate?.Date ?? today;

        if (fromDate > toDate)
        {
            SetStatusMessage("Ngày bắt đầu không được lớn hơn ngày kết thúc.", isError: true);
            return;
        }

        string? statusFilter = GetSelectedComboBoxText(cbAttendanceStatusFilter);
        EmployeeAttendanceSummary summary = _employeeService.GetAttendanceHistory(_profile.EmployeeId, fromDate, toDate, statusFilter);

        dgMyAttendance.ItemsSource = summary.Items;
        txtTotalCompletedShifts.Text = $"{summary.CompletedShifts} ca";
        txtTotalWorkedHours.Text = FormatHelper.FormatHours(summary.TotalWorkedHours);
        txtLateCount.Text = $"{summary.LateCount} lần";
        txtEarlyLeaveCount.Text = $"{summary.EarlyLeaveCount} lần";
        txtAbsentCount.Text = $"{summary.AbsentCount} ca";
    }

    private void OnSearchAttendanceClick(object? sender, RoutedEventArgs e)
    {
        LoadAttendanceHistory();
        int count = (dgMyAttendance.ItemsSource as IReadOnlyCollection<EmployeeAttendanceItem>)?.Count ?? 0;
        SetStatusMessage($"Đã tải lịch sử chấm công ({count} bản ghi)");
    }

    private void OnRefreshAttendanceClick(object? sender, RoutedEventArgs e)
    {
        DateTime today = DateTime.Today;
        _isInitializing = true;
        try
        {
            dpAttendanceFrom.SelectedDate = new DateTimeOffset(new DateTime(today.Year, today.Month, 1));
            dpAttendanceTo.SelectedDate = new DateTimeOffset(today);
            cbAttendanceStatusFilter.SelectedIndex = 0;
        }
        finally
        {
            _isInitializing = false;
        }

        LoadAttendanceHistory();
        SetStatusMessage("Đã làm mới lịch sử chấm công");
    }

    private void OnAttendanceFilterSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        LoadAttendanceHistory();
    }

    private void OnAttendanceThisMonthClick(object? sender, RoutedEventArgs e)
    {
        DateTime today = DateTime.Today;
        DateTime monthStart = new DateTime(today.Year, today.Month, 1);

        dpAttendanceFrom.SelectedDate = new DateTimeOffset(monthStart);
        dpAttendanceTo.SelectedDate = new DateTimeOffset(today);
        LoadAttendanceHistory();
        SetStatusMessage($"Đã tải lịch sử chấm công tháng {today:MM/yyyy}");
    }

    #endregion

    #region Tab 04: Tiền công cá nhân

    private void LoadPayroll()
    {
        if (_profile is null)
        {
            return;
        }

        int month = cbPayrollMonth.SelectedIndex >= 0 ? cbPayrollMonth.SelectedIndex + 1 : DateTime.Today.Month;
        string? yearText = GetSelectedComboBoxText(cbPayrollYear);
        int year = int.TryParse(yearText, out int parsedYear) ? parsedYear : DateTime.Today.Year;

        EmployeePayrollSummary summary = _employeeService.GetMonthlyPayroll(_profile.EmployeeId, month, year);

        txtPayrollHourlyRate.Text = FormatHelper.FormatHourlyRate(summary.AppliedHourlyRate);
        txtPayrollCompletedShifts.Text = $"{summary.CompletedShifts} ca";
        txtPayrollTotalHours.Text = FormatHelper.FormatHours(summary.TotalHours);
        txtPayrollTotalAmount.Text = FormatHelper.FormatCurrency(summary.TotalAmount);
        txtPayrollPaymentStatus.Text = summary.PaymentStatus;
        txtPayrollPaymentStatus.Foreground = summary.IsPaid
            ? UiHelper.PaidStatusBrush
            : summary.CompletedShifts > 0
                ? UiHelper.UnpaidStatusBrush
                : UiHelper.NeutralStatusBrush;

        dgMyPayroll.ItemsSource = summary.Items;
        txtPayrollFooterTotal.Text = FormatHelper.FormatCurrency(summary.TotalAmount);
    }

    private void OnPayrollFilterSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        LoadPayroll();
    }

    private void OnViewPayrollClick(object? sender, RoutedEventArgs e)
    {
        LoadPayroll();
        int month = cbPayrollMonth.SelectedIndex >= 0 ? cbPayrollMonth.SelectedIndex + 1 : DateTime.Today.Month;
        string? yearText = GetSelectedComboBoxText(cbPayrollYear);
        SetStatusMessage($"Đã tải bảng tiền công tháng {month:D2}/{yearText ?? DateTime.Today.Year.ToString()}");
    }

    #endregion

    #region Tab 05: Thông tin cá nhân & Đổi mật khẩu

    private void OnRefreshProfileClick(object? sender, RoutedEventArgs e)
    {
        LoadProfileFromDatabase();
        SetStatusMessage("Đã làm mới thông tin cá nhân từ cơ sở dữ liệu");
    }

    private void OnSaveProfileClick(object? sender, RoutedEventArgs e)
    {
        if (_currentAccount is null)
        {
            return;
        }

        string fullName = txtFullName.Text ?? string.Empty;
        string? gender = GetSelectedComboBoxText(cbGender);
        DateTime? birthDate = dpBirthDate.SelectedDate?.Date;
        string? phone = txtPhone.Text;
        string? email = txtEmail.Text;
        string? address = txtAddress.Text;

        OperationResult result = _employeeService.UpdatePersonalProfile(
            _currentAccount.Id,
            fullName,
            gender,
            birthDate,
            phone,
            email,
            address);

        if (!result.Success)
        {
            SetStatusMessage(result.Message, isError: true);
            return;
        }

        LoadProfileFromDatabase();
        SetStatusMessage(result.Message);
    }

    private void OnChangePasswordClick(object? sender, RoutedEventArgs e)
    {
        if (_currentAccount is null)
        {
            return;
        }

        string currentPassword = txtCurrentPassword.Text ?? string.Empty;
        string newPassword = txtNewPassword.Text ?? string.Empty;
        string confirmPassword = txtConfirmNewPassword.Text ?? string.Empty;

        OperationResult result = _employeeService.ChangePassword(
            _currentAccount.Id,
            currentPassword,
            newPassword,
            confirmPassword);

        if (!result.Success)
        {
            SetStatusMessage(result.Message, isError: true);
            return;
        }

        txtCurrentPassword.Text = string.Empty;
        txtNewPassword.Text = string.Empty;
        txtConfirmNewPassword.Text = string.Empty;
        SetStatusMessage(result.Message);
    }

    #endregion

    private static string? GetSelectedComboBoxText(ComboBox comboBox) =>
        UiHelper.GetSelectedComboBoxText(comboBox);
}
