using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace PartTimeManager.Views;

public partial class AdminWindow : Window
{
    public AdminWindow()
    {
        InitializeComponent();
        txtCurrentDate.Text = DateTime.Now.ToString("dd/MM/yyyy");
        NavigateToPage(0);
        LoadSamplePreviewData();
    }

    #region Tương tác giao diện (Navigation, Drawer & Password Toggle)

    private void OnNavItemClick(object? sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string tag } && int.TryParse(tag, out int pageIndex))
        {
            NavigateToPage(pageIndex);
        }
    }

    private void OnQuickNavClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && int.TryParse(tag, out int pageIndex))
        {
            NavigateToPage(pageIndex);
        }
    }

    private void NavigateToPage(int pageIndex)
    {
        tabMain.SelectedIndex = pageIndex;

        navDashboard.IsChecked = pageIndex == 0;
        navEmployees.IsChecked = pageIndex == 1;
        navShifts.IsChecked = pageIndex == 2;
        navAttendance.IsChecked = pageIndex == 3;
        navPayroll.IsChecked = pageIndex == 4;
        navAccount.IsChecked = pageIndex == 5;

        (txtPageTitle.Text, txtPageSubtitle.Text) = pageIndex switch
        {
            0 => ("Tổng quan hệ thống", "Theo dõi nhanh nhân sự, ca làm việc, chấm công và tiền công"),
            1 => ("Quản lý nhân viên", "Tìm kiếm, thêm mới và cập nhật hồ sơ nhân viên part-time"),
            2 => ("Quản lý ca làm & phân công", "Thiết lập khung giờ ca làm và sắp xếp lịch cho nhân viên"),
            3 => ("Quản lý chấm công", "Theo dõi giờ vào/ra thực tế và điều chỉnh dữ liệu chấm công"),
            4 => ("Quản lý tiền công", "Tổng hợp giờ làm, tính lương theo tháng và xác nhận thanh toán"),
            5 => ("Tài khoản cá nhân", "Cập nhật thông tin quản lý và thay đổi mật khẩu đăng nhập"),
            _ => ("PartTimeManager", string.Empty)
        };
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
        dgEmployees.SelectedItem = null;
        panelEmployeeForm.IsVisible = true;
        txtEmployeeFormMode.Text = "Thêm mới";
        txtEmployeeId.Text = string.Empty;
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
        txtEmployeeId.Focus();
        SetStatusMessage("Đang nhập thông tin nhân viên mới");
    }

    private void OnShowEmployeePasswordChanged(object? sender, RoutedEventArgs e)
    {
        txtEmployeePassword.PasswordChar = chkShowEmployeePassword.IsChecked == true ? '\0' : '*';
    }

    private void OnClearShiftClick(object? sender, RoutedEventArgs e)
    {
        dgShifts.SelectedItem = null;
        txtShiftId.Text = string.Empty;
        txtShiftName.Text = string.Empty;
        tpShiftStartTime.SelectedTime = null;
        tpShiftEndTime.SelectedTime = null;
        SetStatusMessage("Đã làm mới form ca làm");
    }

    private void OnFilterAttendanceTodayClick(object? sender, RoutedEventArgs e)
    {
        var today = new DateTimeOffset(DateTime.Today);
        dpAttendanceFrom.SelectedDate = today;
        dpAttendanceTo.SelectedDate = today;
        SetStatusMessage("Đã chọn bộ lọc ngày hôm nay");
    }

    private void OnToggleAttendancePanelClick(object? sender, RoutedEventArgs e)
    {
        panelAttendanceAdjust.IsVisible = !panelAttendanceAdjust.IsVisible;
    }

    private void OnCloseAttendancePanelClick(object? sender, RoutedEventArgs e)
    {
        panelAttendanceAdjust.IsVisible = false;
    }

    private void OnViewPayrollDetailClick(object? sender, RoutedEventArgs e)
    {
        panelPayrollDetail.IsVisible = true;
    }

    private void OnClosePayrollDetailClick(object? sender, RoutedEventArgs e)
    {
        panelPayrollDetail.IsVisible = false;
    }

    private void OnShowAccountPasswordChanged(object? sender, RoutedEventArgs e)
    {
        char mask = chkShowAccountPassword.IsChecked == true ? '\0' : '*';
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

    private readonly Dictionary<string, List<SamplePayrollDetailItem>> _samplePayrollDetails = new();

    private void LoadSamplePreviewData()
    {
        DateTime today = DateTime.Today;
        string todayText = today.ToString("dd/MM/yyyy");

        // Header / Sidebar user
        txtAdminName.Text = "Đinh An Bằng";
        txtAdminInitials.Text = "AB";

        // Tab 00: Tổng quan
        txtDashActiveEmployees.Text = "6 nhân viên";
        txtDashEmployeesNote.Text = "5 đang làm việc · 1 tạm nghỉ";
        txtDashTodayShifts.Text = "4 ca";
        txtDashShiftsNote.Text = "Sáng (2) · Chiều (1) · Tối (1)";
        txtDashCheckedIn.Text = "3 / 4";
        txtDashAttendanceNote.Text = "2 đúng giờ · 1 đi muộn";
        txtDashMonthlyPayroll.Text = "12.460.000 VNĐ";
        txtDashPayrollNote.Text = "Còn 2 bảng lương chưa thanh toán";

        dgDashboardTodayShifts.ItemsSource = new List<SampleDashboardShiftItem>
        {
            new("Ca sáng", "07:30 - 11:30", "Nguyễn Văn An", "Thu ngân", "Đúng giờ"),
            new("Ca sáng", "07:30 - 11:30", "Trần Thị Bình", "Pha chế", "Đi muộn (07:42)"),
            new("Ca chiều", "13:00 - 17:00", "Lê Minh Châu", "Phục vụ", "Đang làm việc"),
            new("Ca tối", "18:00 - 22:00", "Phạm Quốc Dũng", "Thu ngân", "Chưa vào ca")
        };

        // Tab 01: Nhân viên
        var employees = new List<SampleEmployeeItem>
        {
            new("NV001", "Nguyễn Văn An", "Nam", "18/05/2004", "0912345678", "nguyenvanan@example.com", "123 Lê Lợi, Q.1, TP.HCM", "Thu ngân", "28.000 VNĐ", "28000", "15/01/2026", "nv.an", "Đang làm việc"),
            new("NV002", "Trần Thị Bình", "Nữ", "02/09/2005", "0987654321", "tranthibinh@example.com", "45 Nguyễn Huệ, Q.1, TP.HCM", "Pha chế", "30.000 VNĐ", "30000", "01/02/2026", "tt.binh", "Đang làm việc"),
            new("NV003", "Lê Minh Châu", "Nữ", "14/11/2004", "0903456789", "leminhchau@example.com", "78 Hai Bà Trưng, Q.3, TP.HCM", "Phục vụ", "26.000 VNĐ", "26000", "10/03/2026", "lm.chau", "Đang làm việc"),
            new("NV004", "Phạm Quốc Dũng", "Nam", "22/07/2003", "0934567890", "phamquocdung@example.com", "12 Điện Biên Phủ, Bình Thạnh", "Thu ngân", "28.000 VNĐ", "28000", "20/04/2026", "pq.dung", "Đang làm việc"),
            new("NV005", "Hoàng Gia Huy", "Nam", "08/01/2005", "0978123456", "hoanggiahuy@example.com", "99 Cách Mạng Tháng 8, Q.10", "Phục vụ", "25.000 VNĐ", "25000", "05/05/2026", "hg.huy", "Tạm nghỉ")
        };

        dgEmployees.ItemsSource = employees;
        txtEmployeeCountSummary.Text = $"Hiển thị {employees.Count} nhân viên · Nhấp vào dòng để chỉnh sửa.";
        if (employees.Count > 0)
        {
            dgEmployees.SelectedIndex = 0;
        }

        // Tab 02: Ca làm & Phân công
        var shifts = new List<SampleShiftItem>
        {
            new("CA01", "Ca sáng", "07:30", "11:30"),
            new("CA02", "Ca chiều", "13:00", "17:00"),
            new("CA03", "Ca tối", "18:00", "22:00")
        };
        dgShifts.ItemsSource = shifts;
        if (shifts.Count > 0)
        {
            dgShifts.SelectedIndex = 0;
        }

        dpAssignDate.SelectedDate = new DateTimeOffset(today);
        cbAssignShift.ItemsSource = new List<string> { "Ca sáng (07:30 - 11:30)", "Ca chiều (13:00 - 17:00)", "Ca tối (18:00 - 22:00)" };
        cbAssignShift.SelectedIndex = 0;
        cbAssignEmployee.ItemsSource = new List<string> { "NV001 - Nguyễn Văn An", "NV002 - Trần Thị Bình", "NV003 - Lê Minh Châu", "NV004 - Phạm Quốc Dũng" };
        cbAssignEmployee.SelectedIndex = 0;

        dpShiftFilterFrom.SelectedDate = new DateTimeOffset(today);
        dpShiftFilterTo.SelectedDate = new DateTimeOffset(today.AddDays(6));
        cbShiftFilterEmployee.ItemsSource = new List<string> { "Tất cả nhân viên", "NV001 - Nguyễn Văn An", "NV002 - Trần Thị Bình", "NV003 - Lê Minh Châu" };
        cbShiftFilterEmployee.SelectedIndex = 0;
        cbShiftFilterShift.ItemsSource = new List<string> { "Tất cả ca", "Ca sáng", "Ca chiều", "Ca tối" };
        cbShiftFilterShift.SelectedIndex = 0;

        dgShiftAssignments.ItemsSource = new List<SampleShiftAssignmentItem>
        {
            new("PC001", todayText, "NV001", "Nguyễn Văn An", "Ca sáng", "07:30", "11:30", "Đã hoàn thành"),
            new("PC002", todayText, "NV002", "Trần Thị Bình", "Ca sáng", "07:30", "11:30", "Đã hoàn thành"),
            new("PC003", todayText, "NV003", "Lê Minh Châu", "Ca chiều", "13:00", "17:00", "Đang làm việc"),
            new("PC004", todayText, "NV004", "Phạm Quốc Dũng", "Ca tối", "18:00", "22:00", "Đã phân công"),
            new("PC005", today.AddDays(1).ToString("dd/MM/yyyy"), "NV001", "Nguyễn Văn An", "Ca chiều", "13:00", "17:00", "Đã phân công")
        };

        // Tab 03: Chấm công
        dpAttendanceFrom.SelectedDate = new DateTimeOffset(new DateTime(today.Year, today.Month, 1));
        dpAttendanceTo.SelectedDate = new DateTimeOffset(today);
        cbAttendanceEmployee.ItemsSource = new List<string> { "Tất cả nhân viên", "NV001 - Nguyễn Văn An", "NV002 - Trần Thị Bình", "NV003 - Lê Minh Châu" };
        cbAttendanceEmployee.SelectedIndex = 0;

        var attendances = new List<SampleAttendanceItem>
        {
            new("CC001", todayText, "NV001", "Nguyễn Văn An", "Ca sáng", "07:30", "11:30", "07:28", "11:32", "4,0 giờ", "Đúng giờ"),
            new("CC002", todayText, "NV002", "Trần Thị Bình", "Ca sáng", "07:30", "11:30", "07:42", "11:30", "3,8 giờ", "Đi muộn"),
            new("CC003", todayText, "NV003", "Lê Minh Châu", "Ca chiều", "13:00", "17:00", "12:56", "--:--", "Đang làm", "Đúng giờ"),
            new("CC004", today.AddDays(-1).ToString("dd/MM/yyyy"), "NV004", "Phạm Quốc Dũng", "Ca tối", "18:00", "22:00", "--:--", "--:--", "0 giờ", "Vắng mặt")
        };
        dgAttendances.ItemsSource = attendances;
        txtAttendanceSummary.Text = $"Tổng {attendances.Count} bản ghi · 1 đi muộn · 1 vắng mặt";
        if (attendances.Count > 1)
        {
            dgAttendances.SelectedIndex = 1;
        }

        // Tab 04: Tiền công
        cbPayrollMonth.SelectedIndex = Math.Clamp(today.Month - 1, 0, 11);
        cbPayrollYear.SelectedIndex = today.Year switch
        {
            2024 => 0,
            2025 => 1,
            _ => 2
        };
        cbPayrollEmployee.ItemsSource = new List<string> { "Tất cả nhân viên", "NV001 - Nguyễn Văn An", "NV002 - Trần Thị Bình", "NV003 - Lê Minh Châu" };
        cbPayrollEmployee.SelectedIndex = 0;

        txtTotalEmployeesCount.Text = "4 nhân viên";
        txtTotalWorkHours.Text = "162,5 giờ";
        txtTotalPayrollAmount.Text = "4.520.000 VNĐ";
        txtTotalPaidAmount.Text = "2.240.000 VNĐ";
        txtTotalUnpaidAmount.Text = "2.280.000 VNĐ";

        _samplePayrollDetails["NV001"] =
        [
            new("01/12/2026", "Ca sáng", "07:28 - 11:30", "4,0 giờ", "112.000 VNĐ"),
            new("03/12/2026", "Ca chiều", "13:00 - 17:00", "4,0 giờ", "112.000 VNĐ"),
            new("05/12/2026", "Ca sáng", "07:30 - 11:30", "4,0 giờ", "112.000 VNĐ")
        ];
        _samplePayrollDetails["NV002"] =
        [
            new("02/12/2026", "Ca sáng", "07:42 - 11:30", "3,8 giờ", "114.000 VNĐ"),
            new("04/12/2026", "Ca tối", "18:00 - 22:00", "4,0 giờ", "120.000 VNĐ")
        ];

        var payrollItems = new List<SamplePayrollItem>
        {
            new("NV001", "Nguyễn Văn An", "12 ca", "48,0 giờ", "28.000 VNĐ", "1.344.000 VNĐ", "Chưa thanh toán"),
            new("NV002", "Trần Thị Bình", "10 ca", "39,5 giờ", "30.000 VNĐ", "1.185.000 VNĐ", "Đã thanh toán"),
            new("NV003", "Lê Minh Châu", "11 ca", "40,5 giờ", "26.000 VNĐ", "1.055.000 VNĐ", "Đã thanh toán"),
            new("NV004", "Phạm Quốc Dũng", "9 ca", "34,5 giờ", "28.000 VNĐ", "936.000 VNĐ", "Chưa thanh toán")
        };
        dgPayroll.ItemsSource = payrollItems;
        if (payrollItems.Count > 0)
        {
            dgPayroll.SelectedIndex = 0;
        }

        // Tab 05: Tài khoản
        txtAccountId.Text = "AD001";
        txtAccountRole.Text = "Quản lý";
        txtAccountUsername.Text = "admin.bang";
        txtAccountFullName.Text = "Đinh An Bằng";
        dpAccountBirthDate.SelectedDate = new DateTimeOffset(new DateTime(2006, 8, 20));
        cbAccountGender.SelectedIndex = 0;
        txtAccountPhone.Text = "0901234567";
        txtAccountEmail.Text = "admin@parttimemanager.vn";
        txtAccountAddress.Text = "TP. Hồ Chí Minh";

        SetStatusMessage("Sẵn sàng (đang hiển thị dữ liệu xem trước)");
    }

    private void OnEmployeeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (dgEmployees.SelectedItem is not SampleEmployeeItem emp)
        {
            return;
        }

        panelEmployeeForm.IsVisible = true;
        txtEmployeeFormMode.Text = "Chỉnh sửa";
        txtEmployeeId.Text = emp.EmployeeId;
        txtEmployeeName.Text = emp.FullName;
        cbEmployeeGender.SelectedIndex = emp.Gender switch
        {
            "Nam" => 0,
            "Nữ" => 1,
            _ => 2
        };
        if (DateTime.TryParseExact(emp.DateOfBirth, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime dob))
        {
            dpEmployeeBirthDate.SelectedDate = new DateTimeOffset(dob);
        }
        txtEmployeePhone.Text = emp.Phone;
        txtEmployeeEmail.Text = emp.Email;
        txtEmployeeAddress.Text = emp.Address;
        txtEmployeePosition.Text = emp.Position;
        txtEmployeeHourlyRate.Text = emp.RawHourlyRate;
        if (DateTime.TryParseExact(emp.StartDate, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime startDate))
        {
            dpEmployeeStartDate.SelectedDate = new DateTimeOffset(startDate);
        }
        txtEmployeeUsername.Text = emp.Username;
        txtEmployeePassword.Text = string.Empty;
        cbEmployeeStatus.SelectedIndex = emp.Status switch
        {
            "Đang làm việc" => 0,
            "Tạm nghỉ" => 1,
            _ => 2
        };
    }

    private void OnShiftSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (dgShifts.SelectedItem is not SampleShiftItem shift)
        {
            return;
        }

        txtShiftId.Text = shift.ShiftId;
        txtShiftName.Text = shift.ShiftName;
        if (TimeSpan.TryParse(shift.StartTime, out TimeSpan start))
        {
            tpShiftStartTime.SelectedTime = start;
        }
        if (TimeSpan.TryParse(shift.EndTime, out TimeSpan end))
        {
            tpShiftEndTime.SelectedTime = end;
        }
    }

    private void OnShiftAssignmentSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (dgShiftAssignments.SelectedItem is not SampleShiftAssignmentItem item)
        {
            return;
        }

        if (DateTime.TryParseExact(item.WorkDate, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime workDate))
        {
            dpAssignDate.SelectedDate = new DateTimeOffset(workDate);
        }
    }

    private void OnAttendanceSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (dgAttendances.SelectedItem is not SampleAttendanceItem att)
        {
            return;
        }

        panelAttendanceAdjust.IsVisible = true;
        txtSelectedAttendanceInfo.Text = $"{att.EmployeeId} - {att.EmployeeName} ({att.ShiftName}, {att.WorkDate})";
        tpAdjustCheckIn.SelectedTime = TimeSpan.TryParse(att.ActualCheckIn, out TimeSpan checkIn) ? checkIn : null;
        tpAdjustCheckOut.SelectedTime = TimeSpan.TryParse(att.ActualCheckOut, out TimeSpan checkOut) ? checkOut : null;
        txtAdjustReason.Text = string.Empty;
    }

    private void OnPayrollSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (dgPayroll.SelectedItem is not SamplePayrollItem payroll)
        {
            return;
        }

        panelPayrollDetail.IsVisible = true;
        txtPayrollDetailEmployee.Text = $"{payroll.EmployeeId} - {payroll.EmployeeName}";
        dgPayrollDetails.ItemsSource = _samplePayrollDetails.TryGetValue(payroll.EmployeeId, out var details)
            ? details
            : new List<SamplePayrollDetailItem>();
    }

    internal sealed record SampleDashboardShiftItem(
        string ShiftName,
        string TimeRange,
        string EmployeeName,
        string Position,
        string Status);

    internal sealed record SampleEmployeeItem(
        string EmployeeId,
        string FullName,
        string Gender,
        string DateOfBirth,
        string Phone,
        string Email,
        string Address,
        string Position,
        string HourlyRate,
        string RawHourlyRate,
        string StartDate,
        string Username,
        string Status);

    internal sealed record SampleShiftItem(
        string ShiftId,
        string ShiftName,
        string StartTime,
        string EndTime);

    internal sealed record SampleShiftAssignmentItem(
        string AssignmentId,
        string WorkDate,
        string EmployeeId,
        string EmployeeName,
        string ShiftName,
        string StartTime,
        string EndTime,
        string Status);

    internal sealed record SampleAttendanceItem(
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
        string Status);

    internal sealed record SamplePayrollItem(
        string EmployeeId,
        string EmployeeName,
        string TotalShifts,
        string TotalHours,
        string HourlyRate,
        string TotalPay,
        string PaymentStatus);

    internal sealed record SamplePayrollDetailItem(
        string WorkDate,
        string ShiftName,
        string TimeRange,
        string Hours,
        string Amount);

    #endregion
}
