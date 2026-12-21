using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using PartTimeManager.Helpers;
using PartTimeManager.Models;
using PartTimeManager.Services;

namespace PartTimeManager.Views;

public partial class AdminWindow : Window
{
    private readonly AdminService _adminService = new();
    private UserAccount? _currentAccount;

    private bool _isSuppressingEvents = true;
    private int _currentPageIndex;
    private int? _selectedEmployeeDbId;
    private int? _selectedShiftDbId;
    private int? _selectedAssignmentDbId;
    private int? _selectedAttendanceAssignmentDbId;

    public AdminWindow() : this(null)
    {
    }

    public AdminWindow(UserAccount? currentAccount)
    {
        _currentAccount = currentAccount;
        InitializeComponent();
        txtCurrentDate.Text = DateTime.Now.ToString("dd/MM/yyyy");
        NavigateToPage(0);
        InitializeWorkspace();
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

    private void OnQuickNavClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && int.TryParse(tag, out int pageIndex))
        {
            NavigateToPage(pageIndex);
            RefreshTabData(pageIndex);
        }
    }

    private void OnSidebarProfileClick(object? sender, RoutedEventArgs e)
    {
        NavigateToPage(5);
        RefreshTabData(5);
    }

    private void NavigateToPage(int pageIndex)
    {
        _currentPageIndex = pageIndex;
        tabMain.SelectedIndex = pageIndex;

        navDashboard.IsChecked = pageIndex == 0;
        navEmployees.IsChecked = pageIndex == 1;
        navShifts.IsChecked = pageIndex == 2;
        navAttendance.IsChecked = pageIndex == 3;
        navPayroll.IsChecked = pageIndex == 4;

        borderSidebarAccount.BorderBrush = pageIndex == 5
            ? UiHelper.SidebarActiveBorderBrush
            : UiHelper.SidebarDefaultBorderBrush;

        (txtPageTitle.Text, txtPageSubtitle.Text) = pageIndex switch
        {
            0 => ("Tổng quan hệ thống", "Theo dõi nhanh nhân sự, ca làm việc, chấm công và tiền công"),
            1 => ("Quản lý nhân viên", "Tìm kiếm, thêm mới và cập nhật hồ sơ nhân viên part-time"),
            2 => ("Quản lý ca làm & phân công", "Thiết lập khung giờ ca làm và sắp xếp lịch cho nhân viên"),
            3 => ("Quản lý chấm công", "Theo dõi giờ vào/ra thực tế và điều chỉnh dữ liệu chấm công"),
            4 => ("Quản lý tiền công", "Tổng hợp giờ làm, tính lương theo tháng và xác nhận thanh toán"),
            5 => ("Trang cá nhân", "Xem hồ sơ đầy đủ, cập nhật thông tin quản lý và bảo mật tài khoản"),
            _ => ("PartTimeManager", string.Empty)
        };
    }

    private void OnRefreshCurrentPageClick(object? sender, RoutedEventArgs e)
    {
        int? selectedEmployeeId = _currentPageIndex == 1 ? _selectedEmployeeDbId : null;
        RefreshTabData(_currentPageIndex);

        if (selectedEmployeeId.HasValue)
        {
            AdminEmployeeItem? selected = (dgEmployees.ItemsSource as List<AdminEmployeeItem>)?
                .FirstOrDefault(employee => employee.DbEmployeeId == selectedEmployeeId.Value);
            if (selected is null)
            {
                _selectedEmployeeDbId = null;
                panelEmployeeForm.IsVisible = false;
            }
            else
            {
                dgEmployees.SelectedItem = null;
                dgEmployees.SelectedItem = selected;
            }
        }

        SetStatusMessage($"Đã làm mới: {txtPageTitle.Text}.");
    }

    private void OnShowEmployeePasswordChanged(object? sender, RoutedEventArgs e)
    {
        txtEmployeePassword.PasswordChar = chkShowEmployeePassword.IsChecked == true ? '\0' : '*';
    }

    private void OnCloseWindowClick(object? sender, RoutedEventArgs e) => Close();

    private void OnShowAccountPasswordChanged(object? sender, RoutedEventArgs e)
    {
        char mask = chkShowAccountPassword.IsChecked == true ? '\0' : '*';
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

    #region Khởi tạo & Làm mới dữ liệu từ SQLite

    private void InitializeWorkspace()
    {
        _isSuppressingEvents = true;
        try
        {
            DateTime today = DateTime.Today;

            dpAssignDate.SelectedDate = new DateTimeOffset(today);
            dpShiftFilterFrom.SelectedDate = new DateTimeOffset(today);
            dpShiftFilterTo.SelectedDate = new DateTimeOffset(today.AddDays(6));

            dpAttendanceFrom.SelectedDate = new DateTimeOffset(new DateTime(today.Year, today.Month, 1));
            dpAttendanceTo.SelectedDate = new DateTimeOffset(today);

            cbPayrollMonth.SelectedIndex = Math.Clamp(today.Month - 1, 0, 11);
            cbPayrollYear.SelectedIndex = today.Year switch
            {
                2024 => 0,
                2025 => 1,
                _ => 2
            };

            panelEmployeeForm.IsVisible = false;
            panelAttendanceAdjust.IsVisible = false;
            panelPayrollDetail.IsVisible = false;

            if (_currentAccount is null)
            {
                ClearEmptyState();
                return;
            }

            LoadAdminAccountProfile();
            RefreshReferenceDropdowns();
            LoadDashboard();
            LoadEmployees();
            LoadShifts();
            LoadShiftAssignments();
            LoadAttendances();
            LoadPayrolls();

            SetStatusMessage($"Đã đăng nhập: {txtAdminName.Text} ({_currentAccount.Username})");
        }
        finally
        {
            _isSuppressingEvents = false;
        }
    }

    private void RefreshTabData(int pageIndex)
    {
        if (_currentAccount is null)
        {
            return;
        }

        switch (pageIndex)
        {
            case 0:
                LoadDashboard();
                break;
            case 1:
                LoadEmployees();
                break;
            case 2:
                RefreshReferenceDropdowns();
                LoadShifts();
                LoadShiftAssignments();
                break;
            case 3:
                RefreshReferenceDropdowns();
                LoadAttendances();
                break;
            case 4:
                RefreshReferenceDropdowns();
                LoadPayrolls();
                break;
            case 5:
                LoadAdminAccountProfile();
                break;
        }
    }

    private void RefreshReferenceDropdowns()
    {
        List<EmployeeSelectOption> allEmployees = _adminService.GetEmployeeSelectOptions(activeOnly: false);
        List<EmployeeSelectOption> activeEmployees = _adminService.GetEmployeeSelectOptions(activeOnly: true);
        List<ShiftSelectOption> shifts = _adminService.GetShiftSelectOptions();

        bool wasSuppressed = _isSuppressingEvents;
        _isSuppressingEvents = true;
        try
        {
            // Assign dropdowns
            int? prevAssignShift = (cbAssignShift.SelectedItem as ShiftSelectOption)?.Id;
            cbAssignShift.ItemsSource = shifts;
            int assignShiftIdx = prevAssignShift.HasValue ? shifts.FindIndex(s => s.Id == prevAssignShift.Value) : -1;
            cbAssignShift.SelectedIndex = assignShiftIdx >= 0 ? assignShiftIdx : (shifts.Count > 0 ? 0 : -1);

            int? prevAssignEmp = (cbAssignEmployee.SelectedItem as EmployeeSelectOption)?.Id;
            cbAssignEmployee.ItemsSource = activeEmployees;
            int assignEmpIdx = prevAssignEmp.HasValue ? activeEmployees.FindIndex(e => e.Id == prevAssignEmp.Value) : -1;
            cbAssignEmployee.SelectedIndex = assignEmpIdx >= 0 ? assignEmpIdx : (activeEmployees.Count > 0 ? 0 : -1);

            // Filter dropdowns
            PopulateEmployeeFilterCombo(cbShiftFilterEmployee, allEmployees);
            PopulateShiftFilterCombo(cbShiftFilterShift, shifts);
            PopulateEmployeeFilterCombo(cbAttendanceEmployee, allEmployees);
            PopulateEmployeeFilterCombo(cbPayrollEmployee, allEmployees);
        }
        finally
        {
            _isSuppressingEvents = wasSuppressed;
        }
    }

    private static void PopulateEmployeeFilterCombo(ComboBox comboBox, List<EmployeeSelectOption> employees)
    {
        int? prevEmpId = (comboBox.SelectedItem as EmployeeSelectOption)?.Id;
        var items = new List<object> { "Tất cả nhân viên" };
        items.AddRange(employees);
        comboBox.ItemsSource = items;

        int index = prevEmpId.HasValue
            ? items.FindIndex(i => i is EmployeeSelectOption opt && opt.Id == prevEmpId.Value)
            : 0;
        comboBox.SelectedIndex = index >= 0 ? index : 0;
    }

    private static void PopulateShiftFilterCombo(ComboBox comboBox, List<ShiftSelectOption> shifts)
    {
        int? prevShiftId = (comboBox.SelectedItem as ShiftSelectOption)?.Id;
        var items = new List<object> { "Tất cả ca" };
        items.AddRange(shifts);
        comboBox.ItemsSource = items;

        int index = prevShiftId.HasValue
            ? items.FindIndex(i => i is ShiftSelectOption opt && opt.Id == prevShiftId.Value)
            : 0;
        comboBox.SelectedIndex = index >= 0 ? index : 0;
    }

    private void ClearEmptyState()
    {
        txtAdminName.Text = "Quản trị viên";
        txtAdminInitials.Text = "QT";
        txtDashActiveEmployees.Text = "0 nhân viên";
        txtDashEmployeesNote.Text = "Chưa có dữ liệu nhân viên";
        txtDashTodayShifts.Text = "0 ca";
        txtDashShiftsNote.Text = "Chưa có ca phân công hôm nay";
        txtDashCheckedIn.Text = "0 / 0";
        txtDashAttendanceNote.Text = "Chưa có dữ liệu chấm công";
        txtDashMonthlyPayroll.Text = "0 VNĐ";
        txtDashPayrollNote.Text = "Chưa có bảng lương tháng";
        dgDashboardTodayShifts.ItemsSource = Array.Empty<AdminDashboardShiftItem>();

        dgEmployees.ItemsSource = Array.Empty<AdminEmployeeItem>();
        txtEmployeeCountSummary.Text = "Chưa có nhân viên nào trong hệ thống.";

        dgShifts.ItemsSource = Array.Empty<AdminShiftItem>();
        dgShiftAssignments.ItemsSource = Array.Empty<AdminShiftAssignmentItem>();

        dgAttendances.ItemsSource = Array.Empty<AdminAttendanceItem>();
        txtAttendanceSummary.Text = "Chưa có dữ liệu chấm công.";

        dgPayroll.ItemsSource = Array.Empty<AdminPayrollItem>();
        dgPayrollDetails.ItemsSource = Array.Empty<AdminPayrollDetailItem>();
        SetStatusMessage("Sẵn sàng");
    }

    #endregion

    #region Tab 00: Tổng quan

    private void LoadDashboard()
    {
        AdminDashboardSummary summary = _adminService.GetDashboardSummary(DateTime.Today);

        txtDashActiveEmployees.Text = $"{summary.ActiveEmployees} nhân viên";
        txtDashEmployeesNote.Text = summary.TotalEmployees == 0
            ? "Chưa có nhân viên nào"
            : $"{summary.ActiveEmployees} đang làm việc · {summary.PausedEmployees} tạm nghỉ";

        txtDashTodayShifts.Text = $"{summary.TodayShiftsCount} ca";
        txtDashShiftsNote.Text = summary.ShiftsBreakdownNote;

        txtDashCheckedIn.Text = $"{summary.CheckedInCount} / {summary.TodayShiftsCount}";
        txtDashAttendanceNote.Text = summary.CheckedInCount == 0
            ? "Chưa có dữ liệu chấm công"
            : $"{summary.OnTimeCount} đúng giờ · {summary.LateCount} đi muộn";

        txtDashMonthlyPayroll.Text = FormatHelper.FormatCurrency(summary.MonthlyPayrollTotal);
        txtDashPayrollNote.Text = summary.HasCalculatedPayrolls
            ? (summary.UnpaidPayrollCount > 0
                ? $"Còn {summary.UnpaidPayrollCount} bảng lương chưa thanh toán"
                : "Đã thanh toán toàn bộ bảng lương")
            : (summary.MonthlyPayrollTotal > 0
                ? "Tạm tính từ các ca đã hoàn thành"
                : "Chưa có bảng lương tháng");

        dgDashboardTodayShifts.ItemsSource = summary.TodayShifts;
    }

    #endregion

    #region Tab 01: Quản lý nhân viên

    private void LoadEmployees()
    {
        string? keyword = txtEmployeeSearch.Text;
        string? statusFilter = UiHelper.GetSelectedComboBoxText(cbEmployeeStatusFilter);

        List<AdminEmployeeItem> employees = _adminService.GetEmployees(keyword, statusFilter);
        dgEmployees.ItemsSource = employees;
        txtEmployeeCountSummary.Text = employees.Count == 0
            ? "Không có nhân viên nào phù hợp."
            : $"Hiển thị {employees.Count} nhân viên · Nhấp vào dòng để mở hồ sơ và cập nhật trực tiếp.";
    }

    private void OnSearchEmployeeClick(object? sender, RoutedEventArgs e)
    {
        LoadEmployees();
        int count = (dgEmployees.ItemsSource as IReadOnlyCollection<AdminEmployeeItem>)?.Count ?? 0;
        SetStatusMessage($"Tìm thấy {count} nhân viên");
    }

    private void OnEmployeeSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            OnSearchEmployeeClick(sender, e);
        }
    }

    private void OnEmployeeFilterSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isSuppressingEvents)
        {
            return;
        }

        LoadEmployees();
    }

    private void OnToggleEmployeePanelClick(object? sender, RoutedEventArgs e)
    {
        panelEmployeeForm.IsVisible = !panelEmployeeForm.IsVisible;
    }

    private void OnCloseEmployeePanelClick(object? sender, RoutedEventArgs e)
    {
        panelEmployeeForm.IsVisible = false;
    }

    private void OnAddEmployeeModeClick(object? sender, RoutedEventArgs e)
    {
        PrepareNewEmployeeForm();
    }

    private void PrepareNewEmployeeForm()
    {
        _selectedEmployeeDbId = null;
        dgEmployees.SelectedItem = null;
        panelEmployeeForm.IsVisible = true;
        btnSaveEmployee.Content = "Thêm nhân viên";
        txtEmployeeFormMode.Text = "Thêm mới";
        txtEmployeeId.Text = _adminService.SuggestNextEmployeeCode();
        txtEmployeeName.Text = string.Empty;
        cbEmployeeGender.SelectedIndex = -1;
        dpEmployeeBirthDate.SelectedDate = null;
        txtEmployeePhone.Text = string.Empty;
        txtEmployeeEmail.Text = string.Empty;
        txtEmployeeAddress.Text = string.Empty;
        txtEmployeePosition.Text = string.Empty;
        txtEmployeeHourlyRate.Text = string.Empty;
        dpEmployeeStartDate.SelectedDate = new DateTimeOffset(DateTime.Today);
        cbEmployeeStatus.SelectedIndex = 0;
        txtEmployeeUsername.Text = string.Empty;
        txtEmployeePassword.Text = string.Empty;
        lblEmployeePassword.Text = "Mật khẩu khởi tạo *";
        txtEmployeePassword.PlaceholderText = "Tối thiểu 6 ký tự";
        chkShowEmployeePassword.IsChecked = false;
        txtEmployeeName.Focus();
        SetStatusMessage("Đang nhập thông tin nhân viên mới");
    }

    private void OnEmployeeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (dgEmployees.SelectedItem is not AdminEmployeeItem emp)
        {
            return;
        }

        _selectedEmployeeDbId = emp.DbEmployeeId;
        panelEmployeeForm.IsVisible = true;
        btnSaveEmployee.Content = "Lưu thay đổi";
        txtEmployeeFormMode.Text = "Chỉnh sửa trực tiếp";
        txtEmployeeId.Text = emp.EmployeeId;
        txtEmployeeName.Text = emp.FullName;
        cbEmployeeGender.SelectedIndex = UiHelper.GetGenderIndex(emp.Gender);
        dpEmployeeBirthDate.SelectedDate = emp.RawBirthDate.HasValue ? new DateTimeOffset(emp.RawBirthDate.Value) : null;
        txtEmployeePhone.Text = emp.Phone;
        txtEmployeeEmail.Text = emp.Email;
        txtEmployeeAddress.Text = emp.Address;
        txtEmployeePosition.Text = emp.Position == "--" ? string.Empty : emp.Position;
        txtEmployeeHourlyRate.Text = emp.RawHourlyRate > 0 ? Math.Round(emp.RawHourlyRate).ToString() : string.Empty;
        dpEmployeeStartDate.SelectedDate = emp.RawStartDate.HasValue ? new DateTimeOffset(emp.RawStartDate.Value) : null;
        txtEmployeeUsername.Text = emp.Username;
        txtEmployeePassword.Text = string.Empty;
        lblEmployeePassword.Text = "Mật khẩu mới (không bắt buộc)";
        txtEmployeePassword.PlaceholderText = "Để trống nếu giữ mật khẩu hiện tại";
        chkShowEmployeePassword.IsChecked = false;
        cbEmployeeStatus.SelectedIndex = emp.Status switch
        {
            "Đang làm việc" => 0,
            "Tạm nghỉ" => 1,
            _ => 2
        };

        SetStatusMessage($"Đang chỉnh sửa hồ sơ {emp.EmployeeId}.");
    }

    private async void OnSaveEmployeeClick(object? sender, RoutedEventArgs e)
    {
        await SaveEmployeeFromFormAsync(_selectedEmployeeDbId);
    }

    private async Task SaveEmployeeFromFormAsync(int? dbEmployeeId)
    {
        var request = new SaveEmployeeRequest(
            DbEmployeeId: dbEmployeeId,
            EmployeeCode: txtEmployeeId.Text ?? string.Empty,
            FullName: txtEmployeeName.Text ?? string.Empty,
            Gender: UiHelper.GetSelectedComboBoxText(cbEmployeeGender),
            DateOfBirth: dpEmployeeBirthDate.SelectedDate?.Date,
            Phone: txtEmployeePhone.Text,
            Email: txtEmployeeEmail.Text,
            Address: txtEmployeeAddress.Text,
            Position: txtEmployeePosition.Text ?? string.Empty,
            HourlyRateText: txtEmployeeHourlyRate.Text ?? string.Empty,
            StartDate: dpEmployeeStartDate.SelectedDate?.Date,
            WorkStatus: UiHelper.GetSelectedComboBoxText(cbEmployeeStatus) ?? "Đang làm việc",
            Username: txtEmployeeUsername.Text ?? string.Empty,
            Password: txtEmployeePassword.Text ?? string.Empty);

        OperationResult result = _adminService.SaveEmployee(request);
        if (!result.Success)
        {
            SetStatusMessage(result.Message, isError: true);
            await ShowEmployeeNoticeAsync("Chưa thể lưu thông tin", result.Message);
            return;
        }

        string savedCode = request.EmployeeCode.Trim().ToUpperInvariant();
        LoadEmployees();
        RefreshReferenceDropdowns();
        LoadDashboard();

        List<AdminEmployeeItem>? rows = dgEmployees.ItemsSource as List<AdminEmployeeItem>;
        AdminEmployeeItem? match = rows?.FirstOrDefault(r => r.EmployeeId.Equals(savedCode, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
        {
            dgEmployees.SelectedItem = match;
        }

        SetStatusMessage(result.Message);
        await ShowEmployeeNoticeAsync("Lưu thành công", result.Message);
    }

    private async Task ShowEmployeeNoticeAsync(string title, string message)
    {
        var dialog = new Window
        {
            Title = title,
            Width = 420,
            Height = 190,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        var messageText = new TextBlock
        {
            Text = message,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            FontSize = 14
        };
        var closeButton = new Button
        {
            Content = "Đóng",
            MinWidth = 90,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right
        };
        closeButton.Click += (_, _) => dialog.Close();

        var content = new StackPanel
        {
            Spacing = 20,
            Margin = new Avalonia.Thickness(22)
        };
        content.Children.Add(messageText);
        content.Children.Add(closeButton);
        dialog.Content = content;

        await dialog.ShowDialog(this);
    }

    private void OnDeleteEmployeeClick(object? sender, RoutedEventArgs e)
    {
        if (_selectedEmployeeDbId is null)
        {
            SetStatusMessage("Vui lòng chọn một nhân viên để xóa.", isError: true);
            return;
        }

        OperationResult result = _adminService.DeleteEmployee(_selectedEmployeeDbId.Value);
        if (!result.Success)
        {
            SetStatusMessage(result.Message, isError: true);
            return;
        }

        _selectedEmployeeDbId = null;
        panelEmployeeForm.IsVisible = false;
        LoadEmployees();
        RefreshReferenceDropdowns();
        LoadShiftAssignments();
        LoadAttendances();
        LoadPayrolls();
        LoadDashboard();
        SetStatusMessage(result.Message);
    }

    #endregion

    #region Tab 02: Ca làm & Phân công

    private void LoadShifts()
    {
        List<AdminShiftItem> shifts = _adminService.GetShifts();
        dgShifts.ItemsSource = shifts;
    }

    private void OnClearShiftClick(object? sender, RoutedEventArgs e)
    {
        _selectedShiftDbId = null;
        dgShifts.SelectedItem = null;
        txtShiftId.Text = string.Empty;
        txtShiftName.Text = string.Empty;
        tpShiftStartTime.SelectedTime = null;
        tpShiftEndTime.SelectedTime = null;
        SetStatusMessage("Đã bỏ chọn ca làm");
    }

    private void OnShiftSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (dgShifts.SelectedItem is not AdminShiftItem shift)
        {
            return;
        }

        _selectedShiftDbId = shift.DbShiftId;
        txtShiftId.Text = shift.ShiftId;
        txtShiftName.Text = shift.ShiftName;
        tpShiftStartTime.SelectedTime = TimeSpan.TryParse(shift.StartTime, out TimeSpan start) ? start : null;
        tpShiftEndTime.SelectedTime = TimeSpan.TryParse(shift.EndTime, out TimeSpan end) ? end : null;
    }

    private void OnAddShiftClick(object? sender, RoutedEventArgs e)
    {
        OperationResult result = _adminService.AddShift(
            txtShiftId.Text ?? string.Empty,
            txtShiftName.Text ?? string.Empty,
            tpShiftStartTime.SelectedTime,
            tpShiftEndTime.SelectedTime);

        if (!result.Success)
        {
            SetStatusMessage(result.Message, isError: true);
            return;
        }

        OnClearShiftClick(sender, e);
        LoadShifts();
        RefreshReferenceDropdowns();
        SetStatusMessage(result.Message);
    }

    private void OnEditShiftClick(object? sender, RoutedEventArgs e)
    {
        if (_selectedShiftDbId is null)
        {
            SetStatusMessage("Vui lòng chọn một ca làm trong bảng để sửa.", isError: true);
            return;
        }

        OperationResult result = _adminService.UpdateShift(
            _selectedShiftDbId.Value,
            txtShiftId.Text ?? string.Empty,
            txtShiftName.Text ?? string.Empty,
            tpShiftStartTime.SelectedTime,
            tpShiftEndTime.SelectedTime);

        if (!result.Success)
        {
            SetStatusMessage(result.Message, isError: true);
            return;
        }

        LoadShifts();
        RefreshReferenceDropdowns();
        LoadShiftAssignments();
        LoadDashboard();
        SetStatusMessage(result.Message);
    }

    private void OnDeleteShiftClick(object? sender, RoutedEventArgs e)
    {
        if (_selectedShiftDbId is null)
        {
            SetStatusMessage("Vui lòng chọn một ca làm trong bảng để xóa.", isError: true);
            return;
        }

        OperationResult result = _adminService.DeleteShift(_selectedShiftDbId.Value);
        if (!result.Success)
        {
            SetStatusMessage(result.Message, isError: true);
            return;
        }

        OnClearShiftClick(sender, e);
        LoadShifts();
        RefreshReferenceDropdowns();
        SetStatusMessage(result.Message);
    }

    private void LoadShiftAssignments()
    {
        DateTime fromDate = dpShiftFilterFrom.SelectedDate?.Date ?? DateTime.Today;
        DateTime toDate = dpShiftFilterTo.SelectedDate?.Date ?? fromDate.AddDays(6);

        if (fromDate > toDate)
        {
            SetStatusMessage("Ngày bắt đầu không được lớn hơn ngày kết thúc.", isError: true);
            return;
        }

        int? empFilter = (cbShiftFilterEmployee.SelectedItem as EmployeeSelectOption)?.Id;
        int? shiftFilter = (cbShiftFilterShift.SelectedItem as ShiftSelectOption)?.Id;

        List<AdminShiftAssignmentItem> list = _adminService.GetShiftAssignments(fromDate, toDate, empFilter, shiftFilter);
        dgShiftAssignments.ItemsSource = list;
    }

    private void OnShiftAssignmentSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (dgShiftAssignments.SelectedItem is not AdminShiftAssignmentItem item)
        {
            _selectedAssignmentDbId = null;
            return;
        }

        _selectedAssignmentDbId = item.DbAssignmentId;
        dpAssignDate.SelectedDate = new DateTimeOffset(item.RawWorkDate);

        if (cbAssignShift.ItemsSource is IEnumerable<ShiftSelectOption> shiftOptions)
        {
            cbAssignShift.SelectedItem = shiftOptions.FirstOrDefault(s => s.Id == item.DbShiftId);
        }

        if (cbAssignEmployee.ItemsSource is IEnumerable<EmployeeSelectOption> empOptions)
        {
            cbAssignEmployee.SelectedItem = empOptions.FirstOrDefault(emp => emp.Id == item.DbEmployeeId);
        }
    }

    private void OnAssignShiftClick(object? sender, RoutedEventArgs e)
    {
        if (dpAssignDate.SelectedDate is not DateTimeOffset dateOffset)
        {
            SetStatusMessage("Vui lòng chọn ngày làm việc.", isError: true);
            return;
        }
        if (cbAssignShift.SelectedItem is not ShiftSelectOption shiftOpt)
        {
            SetStatusMessage("Vui lòng chọn ca làm.", isError: true);
            return;
        }
        if (cbAssignEmployee.SelectedItem is not EmployeeSelectOption empOpt)
        {
            SetStatusMessage("Vui lòng chọn nhân viên.", isError: true);
            return;
        }

        OperationResult result = _adminService.CreateShiftAssignment(dateOffset.Date, shiftOpt.Id, empOpt.Id);
        if (!result.Success)
        {
            SetStatusMessage(result.Message, isError: true);
            return;
        }

        EnsureShiftFilterIncludesDate(dateOffset.Date);
        LoadShiftAssignments();
        LoadAttendances();
        LoadDashboard();
        SetStatusMessage(result.Message);
    }

    private void OnEditAssignmentClick(object? sender, RoutedEventArgs e)
    {
        if (_selectedAssignmentDbId is null)
        {
            SetStatusMessage("Vui lòng chọn một phân công trong bảng để sửa.", isError: true);
            return;
        }
        if (dpAssignDate.SelectedDate is not DateTimeOffset dateOffset)
        {
            SetStatusMessage("Vui lòng chọn ngày làm việc.", isError: true);
            return;
        }
        if (cbAssignShift.SelectedItem is not ShiftSelectOption shiftOpt)
        {
            SetStatusMessage("Vui lòng chọn ca làm.", isError: true);
            return;
        }
        if (cbAssignEmployee.SelectedItem is not EmployeeSelectOption empOpt)
        {
            SetStatusMessage("Vui lòng chọn nhân viên.", isError: true);
            return;
        }

        OperationResult result = _adminService.UpdateShiftAssignment(_selectedAssignmentDbId.Value, dateOffset.Date, shiftOpt.Id, empOpt.Id);
        if (!result.Success)
        {
            SetStatusMessage(result.Message, isError: true);
            return;
        }

        EnsureShiftFilterIncludesDate(dateOffset.Date);
        LoadShiftAssignments();
        LoadAttendances();
        LoadDashboard();
        SetStatusMessage(result.Message);
    }

    private void OnCancelAssignmentClick(object? sender, RoutedEventArgs e)
    {
        if (_selectedAssignmentDbId is null)
        {
            SetStatusMessage("Vui lòng chọn một phân công trong bảng để hủy.", isError: true);
            return;
        }

        OperationResult result = _adminService.DeleteShiftAssignment(_selectedAssignmentDbId.Value);
        if (!result.Success)
        {
            SetStatusMessage(result.Message, isError: true);
            return;
        }

        _selectedAssignmentDbId = null;
        LoadShiftAssignments();
        LoadAttendances();
        LoadDashboard();
        SetStatusMessage(result.Message);
    }

    private void OnSearchShiftAssignmentClick(object? sender, RoutedEventArgs e)
    {
        LoadShiftAssignments();
        int count = (dgShiftAssignments.ItemsSource as IReadOnlyCollection<AdminShiftAssignmentItem>)?.Count ?? 0;
        SetStatusMessage($"Tìm thấy {count} lượt phân công");
    }

    private void OnShiftAssignmentFilterChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isSuppressingEvents)
        {
            return;
        }

        LoadShiftAssignments();
    }

    private void EnsureShiftFilterIncludesDate(DateTime date)
    {
        if (dpShiftFilterFrom.SelectedDate is DateTimeOffset from && date < from.Date)
        {
            dpShiftFilterFrom.SelectedDate = new DateTimeOffset(date);
        }
        if (dpShiftFilterTo.SelectedDate is DateTimeOffset to && date > to.Date)
        {
            dpShiftFilterTo.SelectedDate = new DateTimeOffset(date);
        }
    }

    #endregion

    #region Tab 03: Quản lý chấm công

    private void LoadAttendances()
    {
        DateTime today = DateTime.Today;
        DateTime fromDate = dpAttendanceFrom.SelectedDate?.Date ?? new DateTime(today.Year, today.Month, 1);
        DateTime toDate = dpAttendanceTo.SelectedDate?.Date ?? today;

        if (fromDate > toDate)
        {
            SetStatusMessage("Ngày bắt đầu không được lớn hơn ngày kết thúc.", isError: true);
            return;
        }

        int? empFilter = (cbAttendanceEmployee.SelectedItem as EmployeeSelectOption)?.Id;
        string? statusFilter = UiHelper.GetSelectedComboBoxText(cbAttendanceStatus);

        AdminAttendanceSummary summary = _adminService.GetAttendances(fromDate, toDate, empFilter, statusFilter);
        dgAttendances.ItemsSource = summary.Items;
        txtAttendanceSummary.Text = summary.Items.Count == 0
            ? "Chưa có dữ liệu chấm công trong khoảng thời gian đã chọn."
            : $"Tổng {summary.Items.Count} bản ghi · {summary.LateCount} đi muộn · {summary.AbsentCount} vắng mặt · {summary.AdjustedCount} đã điều chỉnh";
    }

    private void OnSearchAttendanceClick(object? sender, RoutedEventArgs e)
    {
        LoadAttendances();
        int count = (dgAttendances.ItemsSource as IReadOnlyCollection<AdminAttendanceItem>)?.Count ?? 0;
        SetStatusMessage($"Đã tải {count} bản ghi chấm công");
    }

    private void OnFilterAttendanceTodayClick(object? sender, RoutedEventArgs e)
    {
        var today = new DateTimeOffset(DateTime.Today);
        dpAttendanceFrom.SelectedDate = today;
        dpAttendanceTo.SelectedDate = today;
        LoadAttendances();
        SetStatusMessage("Đã lọc chấm công ngày hôm nay");
    }

    private void OnAttendanceFilterChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isSuppressingEvents)
        {
            return;
        }

        LoadAttendances();
    }

    private void OnToggleAttendancePanelClick(object? sender, RoutedEventArgs e)
    {
        panelAttendanceAdjust.IsVisible = !panelAttendanceAdjust.IsVisible;
    }

    private void OnCloseAttendancePanelClick(object? sender, RoutedEventArgs e)
    {
        panelAttendanceAdjust.IsVisible = false;
    }

    private void OnAttendanceSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (dgAttendances.SelectedItem is not AdminAttendanceItem att)
        {
            return;
        }

        _selectedAttendanceAssignmentDbId = att.DbAssignmentId;
        panelAttendanceAdjust.IsVisible = true;
        txtSelectedAttendanceInfo.Text = $"{att.EmployeeId} - {att.EmployeeName} ({att.ShiftName}, {att.WorkDate})";
        tpAdjustCheckIn.SelectedTime = TimeSpan.TryParse(att.ActualCheckIn, out TimeSpan checkIn) ? checkIn : null;
        tpAdjustCheckOut.SelectedTime = TimeSpan.TryParse(att.ActualCheckOut, out TimeSpan checkOut) ? checkOut : null;
        txtAdjustReason.Text = att.AdjustReason;
    }

    private void OnCancelAttendanceAdjustClick(object? sender, RoutedEventArgs e)
    {
        panelAttendanceAdjust.IsVisible = false;
        txtAdjustReason.Text = string.Empty;
        SetStatusMessage("Đã hủy điều chỉnh chấm công");
    }

    private void OnSaveAttendanceAdjustClick(object? sender, RoutedEventArgs e)
    {
        if (_selectedAttendanceAssignmentDbId is null)
        {
            SetStatusMessage("Vui lòng chọn một bản ghi chấm công để điều chỉnh.", isError: true);
            return;
        }

        OperationResult result = _adminService.AdjustAttendance(
            _selectedAttendanceAssignmentDbId.Value,
            tpAdjustCheckIn.SelectedTime,
            tpAdjustCheckOut.SelectedTime,
            txtAdjustReason.Text ?? string.Empty);

        if (!result.Success)
        {
            SetStatusMessage(result.Message, isError: true);
            return;
        }

        int savedAssignId = _selectedAttendanceAssignmentDbId.Value;
        LoadAttendances();
        LoadShiftAssignments();
        LoadDashboard();

        if (dgAttendances.ItemsSource is IEnumerable<AdminAttendanceItem> items)
        {
            AdminAttendanceItem? match = items.FirstOrDefault(x => x.DbAssignmentId == savedAssignId);
            if (match is not null)
            {
                dgAttendances.SelectedItem = match;
            }
        }

        SetStatusMessage(result.Message);
    }

    #endregion

    #region Tab 04: Quản lý tiền công

    private (int Month, int Year) GetSelectedPayrollPeriod()
    {
        int month = cbPayrollMonth.SelectedIndex >= 0 ? cbPayrollMonth.SelectedIndex + 1 : DateTime.Today.Month;
        string? yearText = UiHelper.GetSelectedComboBoxText(cbPayrollYear);
        int year = int.TryParse(yearText, out int parsedYear) ? parsedYear : DateTime.Today.Year;
        return (month, year);
    }

    private void LoadPayrolls()
    {
        (int month, int year) = GetSelectedPayrollPeriod();
        int? empFilter = (cbPayrollEmployee.SelectedItem as EmployeeSelectOption)?.Id;
        string? statusFilter = UiHelper.GetSelectedComboBoxText(cbPayrollStatus);

        AdminPayrollSummary summary = _adminService.GetMonthlyPayrolls(month, year, empFilter, statusFilter);
        dgPayroll.ItemsSource = summary.Items;

        txtTotalEmployeesCount.Text = $"{summary.EmployeesCount} nhân viên";
        txtTotalWorkHours.Text = FormatHelper.FormatHours(summary.TotalHours);
        txtTotalPayrollAmount.Text = FormatHelper.FormatCurrency(summary.TotalAmount);
        txtTotalPaidAmount.Text = FormatHelper.FormatCurrency(summary.PaidAmount);
        txtTotalUnpaidAmount.Text = FormatHelper.FormatCurrency(summary.UnpaidAmount);

        if (dgPayroll.SelectedItem is AdminPayrollItem selected)
        {
            ShowPayrollDetailsFor(selected, month, year);
        }
        else
        {
            txtPayrollDetailEmployee.Text = "(Chưa chọn nhân viên)";
            dgPayrollDetails.ItemsSource = Array.Empty<AdminPayrollDetailItem>();
        }
    }

    private void OnPayrollFilterChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isSuppressingEvents)
        {
            return;
        }

        LoadPayrolls();
    }

    private void OnSearchPayrollClick(object? sender, RoutedEventArgs e)
    {
        LoadPayrolls();
        (int month, int year) = GetSelectedPayrollPeriod();
        SetStatusMessage($"Đã tải bảng tiền công tháng {month:D2}/{year}");
    }

    private void OnCalculatePayrollClick(object? sender, RoutedEventArgs e)
    {
        (int month, int year) = GetSelectedPayrollPeriod();
        OperationResult result = _adminService.CalculateMonthlyPayrolls(month, year);

        LoadPayrolls();
        LoadDashboard();
        SetStatusMessage(result.Message, !result.Success);
    }

    private void OnViewPayrollDetailClick(object? sender, RoutedEventArgs e)
    {
        panelPayrollDetail.IsVisible = true;
        if (dgPayroll.SelectedItem is AdminPayrollItem payroll)
        {
            (int month, int year) = GetSelectedPayrollPeriod();
            ShowPayrollDetailsFor(payroll, month, year);
        }
    }

    private void OnClosePayrollDetailClick(object? sender, RoutedEventArgs e)
    {
        panelPayrollDetail.IsVisible = false;
    }

    private void OnPayrollSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (dgPayroll.SelectedItem is not AdminPayrollItem payroll)
        {
            return;
        }

        panelPayrollDetail.IsVisible = true;
        (int month, int year) = GetSelectedPayrollPeriod();
        ShowPayrollDetailsFor(payroll, month, year);
    }

    private void ShowPayrollDetailsFor(AdminPayrollItem payroll, int month, int year)
    {
        txtPayrollDetailEmployee.Text = $"{payroll.EmployeeId} - {payroll.EmployeeName}";
        dgPayrollDetails.ItemsSource = _adminService.GetEmployeePayrollDetails(
            payroll.DbEmployeeId,
            month,
            year,
            payroll.RawHourlyRate);
    }

    private void OnConfirmPaymentClick(object? sender, RoutedEventArgs e)
    {
        if (dgPayroll.SelectedItem is not AdminPayrollItem payroll)
        {
            SetStatusMessage("Vui lòng chọn một nhân viên trong bảng tiền công để xác nhận thanh toán.", isError: true);
            return;
        }

        (int month, int year) = GetSelectedPayrollPeriod();
        OperationResult result = _adminService.ConfirmPayrollPayment(payroll.DbEmployeeId, month, year);
        if (!result.Success)
        {
            SetStatusMessage(result.Message, isError: true);
            return;
        }

        int paidEmpId = payroll.DbEmployeeId;
        LoadPayrolls();
        LoadDashboard();

        if (dgPayroll.ItemsSource is IEnumerable<AdminPayrollItem> items)
        {
            AdminPayrollItem? match = items.FirstOrDefault(x => x.DbEmployeeId == paidEmpId);
            if (match is not null)
            {
                dgPayroll.SelectedItem = match;
            }
        }

        SetStatusMessage(result.Message);
    }

    #endregion

    #region Tab 05: Tài khoản cá nhân & Đổi mật khẩu

    private void LoadAdminAccountProfile()
    {
        if (_currentAccount is null)
        {
            return;
        }

        AdminAccountProfile? profile = _adminService.GetAdminProfile(_currentAccount.Id);
        if (profile is null)
        {
            return;
        }

        _currentAccount = _currentAccount with
        {
            Username = profile.Username,
            FullName = profile.FullName
        };

        txtAdminName.Text = profile.FullName;
        txtAdminInitials.Text = profile.Initials;

        // Facebook-style Profile Header & Intro
        txtProfileAvatarInitials.Text = profile.Initials;
        txtProfileHeaderName.Text = profile.FullName;
        txtProfileHeaderMeta.Text = $"@{profile.Username} · Mã TK: {profile.AccountCode} · {profile.RoleDisplayName}";
        txtProfileCoverRoleBadge.Text = profile.RoleDisplayName;

        AdminDashboardSummary dash = _adminService.GetDashboardSummary(DateTime.Today);
        txtProfileStatRole.Text = profile.RoleDisplayName;
        txtProfileStatEmployees.Text = $"{dash.ActiveEmployees} nhân viên";
        txtProfileStatTodayShifts.Text = $"{dash.TodayShiftsCount} ca";

        txtIntroRole.Text = $"{profile.RoleDisplayName} tại PartTimeManager";
        txtIntroAccountCode.Text = profile.AccountCode;
        txtIntroUsername.Text = $"@{profile.Username}";
        txtIntroGender.Text = UiHelper.DisplayOrUnset(profile.Gender);
        txtIntroBirthDate.Text = profile.DateOfBirth.HasValue
            ? profile.DateOfBirth.Value.ToString("dd/MM/yyyy")
            : "Chưa cập nhật";
        txtIntroPhone.Text = UiHelper.DisplayOrUnset(profile.Phone);
        txtIntroEmail.Text = UiHelper.DisplayOrUnset(profile.Email);
        txtIntroAddress.Text = UiHelper.DisplayOrUnset(profile.Address);

        // Editable Form
        txtAccountId.Text = profile.AccountCode;
        txtAccountRole.Text = profile.RoleDisplayName;
        txtAccountUsername.Text = profile.Username;
        txtAccountFullName.Text = profile.FullName;
        dpAccountBirthDate.SelectedDate = profile.DateOfBirth.HasValue
            ? new DateTimeOffset(profile.DateOfBirth.Value)
            : null;
        cbAccountGender.SelectedIndex = UiHelper.GetGenderIndex(profile.Gender);
        txtAccountPhone.Text = profile.Phone ?? string.Empty;
        txtAccountEmail.Text = profile.Email ?? string.Empty;
        txtAccountAddress.Text = profile.Address ?? string.Empty;
    }

    private void OnJumpToEditProfileClick(object? sender, RoutedEventArgs e)
    {
        txtAccountFullName.BringIntoView();
        txtAccountFullName.Focus();
    }

    private void OnJumpToChangePasswordClick(object? sender, RoutedEventArgs e)
    {
        txtCurrentPassword.BringIntoView();
        txtCurrentPassword.Focus();
    }

    private void OnSaveAccountInfoClick(object? sender, RoutedEventArgs e)
    {
        if (_currentAccount is null)
        {
            return;
        }

        OperationResult result = _adminService.UpdateAdminProfile(
            _currentAccount.Id,
            txtAccountUsername.Text ?? string.Empty,
            txtAccountFullName.Text ?? string.Empty,
            dpAccountBirthDate.SelectedDate?.Date,
            UiHelper.GetSelectedComboBoxText(cbAccountGender),
            txtAccountPhone.Text,
            txtAccountEmail.Text,
            txtAccountAddress.Text);

        if (!result.Success)
        {
            SetStatusMessage(result.Message, isError: true);
            return;
        }

        LoadAdminAccountProfile();
        SetStatusMessage(result.Message);
    }

    private void OnChangePasswordClick(object? sender, RoutedEventArgs e)
    {
        if (_currentAccount is null)
        {
            return;
        }

        OperationResult result = _adminService.ChangePassword(
            _currentAccount.Id,
            txtCurrentPassword.Text ?? string.Empty,
            txtNewPassword.Text ?? string.Empty,
            txtConfirmNewPassword.Text ?? string.Empty);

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
}
