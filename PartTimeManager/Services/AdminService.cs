using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Data.Sqlite;
using PartTimeManager.Data;
using PartTimeManager.Helpers;
using PartTimeManager.Models;

namespace PartTimeManager.Services;

public sealed class AdminService
{
    #region Tab 00: Tổng quan (Dashboard)

    public AdminDashboardSummary GetDashboardSummary(DateTime date)
    {
        string todayIso = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string monthPrefix = $"{date.Year:D4}-{date.Month:D2}-%";

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();

        int totalEmployees = 0;
        int activeEmployees = 0;
        int pausedEmployees = 0;

        using (SqliteCommand empCmd = connection.CreateCommand())
        {
            empCmd.CommandText = "SELECT WorkStatus, COUNT(*) FROM Employees GROUP BY WorkStatus;";
            using SqliteDataReader reader = empCmd.ExecuteReader();
            while (reader.Read())
            {
                string status = reader.GetString(0);
                int count = reader.GetInt32(1);
                totalEmployees += count;
                if (status == "Đang làm việc")
                {
                    activeEmployees += count;
                }
                else if (status == "Tạm nghỉ")
                {
                    pausedEmployees += count;
                }
            }
        }

        var todayShifts = new List<AdminDashboardShiftItem>();
        var shiftCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        int checkedInCount = 0;
        int onTimeCount = 0;
        int lateCount = 0;

        using (SqliteCommand shiftCmd = connection.CreateCommand())
        {
            shiftCmd.CommandText = """
                SELECT
                    s.ShiftName,
                    s.StartTime,
                    s.EndTime,
                    e.FullName,
                    e.Position,
                    att.ActualCheckIn,
                    COALESCE(att.Status, sa.Status) AS EffectiveStatus
                FROM ShiftAssignments sa
                INNER JOIN Shifts s ON s.Id = sa.ShiftId
                INNER JOIN Employees e ON e.Id = sa.EmployeeId
                LEFT JOIN Attendances att ON att.AssignmentId = sa.Id
                WHERE sa.WorkDate = $today
                ORDER BY s.StartTime, e.FullName;
                """;
            shiftCmd.Parameters.AddWithValue("$today", todayIso);

            using SqliteDataReader reader = shiftCmd.ExecuteReader();
            while (reader.Read())
            {
                string shiftName = reader.GetString(0);
                string startTime = reader.GetString(1);
                string endTime = reader.GetString(2);
                string empName = reader.GetString(3);
                string position = reader.GetString(4);
                string? actualIn = reader.IsDBNull(5) ? null : reader.GetString(5);
                string status = reader.GetString(6);

                shiftCounts[shiftName] = shiftCounts.TryGetValue(shiftName, out int existing) ? existing + 1 : 1;

                if (!string.IsNullOrWhiteSpace(actualIn))
                {
                    checkedInCount++;
                    bool isLate = status == "Đi muộn" ||
                        (TimeSpan.TryParse(actualIn, out TimeSpan inTs) &&
                         TimeSpan.TryParse(startTime, out TimeSpan startTs) &&
                         inTs > startTs);
                    if (isLate)
                    {
                        lateCount++;
                    }
                    else
                    {
                        onTimeCount++;
                    }
                }

                todayShifts.Add(new AdminDashboardShiftItem(
                    ShiftName: shiftName,
                    TimeRange: $"{startTime} - {endTime}",
                    EmployeeName: empName,
                    Position: string.IsNullOrWhiteSpace(position) ? "--" : position,
                    Status: status));
            }
        }

        string breakdownNote = shiftCounts.Count > 0
            ? string.Join(" · ", shiftCounts.Select(kvp => $"{kvp.Key} ({kvp.Value})"))
            : "Chưa có ca phân công hôm nay";

        double monthlyPayrollTotal = 0;
        int unpaidPayrollCount = 0;
        bool hasCalculatedPayrolls = false;

        using (SqliteCommand prCmd = connection.CreateCommand())
        {
            prCmd.CommandText = """
                SELECT TotalAmount, PaymentStatus
                FROM Payrolls
                WHERE Month = $month AND Year = $year;
                """;
            prCmd.Parameters.AddWithValue("$month", date.Month);
            prCmd.Parameters.AddWithValue("$year", date.Year);

            using SqliteDataReader reader = prCmd.ExecuteReader();
            while (reader.Read())
            {
                hasCalculatedPayrolls = true;
                monthlyPayrollTotal += reader.GetDouble(0);
                if (reader.GetString(1) != "Đã thanh toán")
                {
                    unpaidPayrollCount++;
                }
            }
        }

        if (!hasCalculatedPayrolls)
        {
            using SqliteCommand estCmd = connection.CreateCommand();
            estCmd.CommandText = """
                SELECT COALESCE(SUM(ROUND(att.WorkedHours * e.HourlyRate, 0)), 0)
                FROM ShiftAssignments sa
                INNER JOIN Employees e ON e.Id = sa.EmployeeId
                INNER JOIN Attendances att ON att.AssignmentId = sa.Id
                WHERE sa.WorkDate LIKE $monthPrefix
                  AND att.ActualCheckIn IS NOT NULL
                  AND att.ActualCheckOut IS NOT NULL;
                """;
            estCmd.Parameters.AddWithValue("$monthPrefix", monthPrefix);
            object? estResult = estCmd.ExecuteScalar();
            if (estResult is not null && estResult != DBNull.Value)
            {
                monthlyPayrollTotal = Convert.ToDouble(estResult, CultureInfo.InvariantCulture);
            }
        }

        return new AdminDashboardSummary(
            TotalEmployees: totalEmployees,
            ActiveEmployees: activeEmployees,
            PausedEmployees: pausedEmployees,
            TodayShiftsCount: todayShifts.Count,
            ShiftsBreakdownNote: breakdownNote,
            CheckedInCount: checkedInCount,
            OnTimeCount: onTimeCount,
            LateCount: lateCount,
            MonthlyPayrollTotal: Math.Round(monthlyPayrollTotal, 0),
            UnpaidPayrollCount: unpaidPayrollCount,
            HasCalculatedPayrolls: hasCalculatedPayrolls,
            TodayShifts: todayShifts);
    }

    #endregion

    #region Tab 01: Quản lý nhân viên

    public List<AdminEmployeeItem> GetEmployees(string? keyword, string? statusFilter)
    {
        var items = new List<AdminEmployeeItem>();
        string trimmedKeyword = keyword?.Trim() ?? string.Empty;
        bool hasKeyword = !string.IsNullOrEmpty(trimmedKeyword);
        bool filterStatus = !string.IsNullOrWhiteSpace(statusFilter) && statusFilter != "Tất cả trạng thái";

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT
                e.Id,
                e.AccountId,
                e.EmployeeCode,
                e.FullName,
                e.Gender,
                e.DateOfBirth,
                e.Phone,
                e.Email,
                e.Address,
                e.Position,
                e.HourlyRate,
                e.StartDate,
                a.Username,
                e.WorkStatus
            FROM Employees e
            INNER JOIN Accounts a ON a.Id = e.AccountId
            WHERE ($hasKeyword = 0
                   OR e.EmployeeCode LIKE $pattern
                   OR e.FullName LIKE $pattern
                   OR COALESCE(e.Phone, '') LIKE $pattern
                   OR COALESCE(e.Email, '') LIKE $pattern
                   OR a.Username LIKE $pattern)
              AND ($filterStatus = 0 OR e.WorkStatus = $status)
            ORDER BY e.EmployeeCode, e.Id;
            """;
        cmd.Parameters.AddWithValue("$hasKeyword", hasKeyword ? 1 : 0);
        cmd.Parameters.AddWithValue("$pattern", $"%{trimmedKeyword}%");
        cmd.Parameters.AddWithValue("$filterStatus", filterStatus ? 1 : 0);
        cmd.Parameters.AddWithValue("$status", statusFilter ?? string.Empty);

        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string? dobIso = reader.IsDBNull(5) ? null : reader.GetString(5);
            string? startIso = reader.IsDBNull(11) ? null : reader.GetString(11);
            double hourlyRate = reader.GetDouble(10);

            items.Add(new AdminEmployeeItem(
                DbEmployeeId: reader.GetInt32(0),
                AccountId: reader.GetInt32(1),
                EmployeeId: reader.GetString(2),
                FullName: reader.GetString(3),
                Gender: reader.IsDBNull(4) ? "--" : reader.GetString(4),
                DateOfBirth: FormatHelper.FormatDate(dobIso),
                RawBirthDate: FormatHelper.ParseIsoDate(dobIso),
                Phone: reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
                Email: reader.IsDBNull(7) ? string.Empty : reader.GetString(7),
                Address: reader.IsDBNull(8) ? string.Empty : reader.GetString(8),
                Position: string.IsNullOrWhiteSpace(reader.GetString(9)) ? "--" : reader.GetString(9),
                HourlyRate: FormatHelper.FormatCurrency(hourlyRate),
                RawHourlyRate: hourlyRate,
                StartDate: FormatHelper.FormatDate(startIso),
                RawStartDate: FormatHelper.ParseIsoDate(startIso),
                Username: reader.GetString(12),
                Status: reader.GetString(13)));
        }

        return items;
    }

    public string SuggestNextEmployeeCode()
    {
        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT EmployeeCode FROM Employees;";
        int maxNumber = 0;

        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string code = reader.GetString(0);
            if (code.StartsWith("NV", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(code[2..], out int num) &&
                num > maxNumber)
            {
                maxNumber = num;
            }
        }

        return $"NV{(maxNumber + 1):D3}";
    }

    public OperationResult SaveEmployee(SaveEmployeeRequest request)
    {
        string employeeCode = request.EmployeeCode.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(employeeCode))
        {
            return new OperationResult(false, "Mã nhân viên không được để trống.");
        }
        if (employeeCode.Length > 20 || employeeCode.Any(ch => !char.IsLetterOrDigit(ch) && ch is not '-' and not '_'))
        {
            return new OperationResult(false, "Mã nhân viên chỉ được gồm chữ, số, dấu gạch ngang hoặc gạch dưới (tối đa 20 ký tự).");
        }

        if (string.IsNullOrWhiteSpace(request.Gender) || request.Gender.Trim() is not ("Nam" or "Nữ" or "Khác"))
        {
            return new OperationResult(false, "Vui lòng chọn giới tính.");
        }
        if (!request.DateOfBirth.HasValue)
        {
            return new OperationResult(false, "Vui lòng chọn ngày sinh.");
        }
        if (string.IsNullOrWhiteSpace(request.Phone))
        {
            return new OperationResult(false, "Vui lòng nhập số điện thoại.");
        }
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            return new OperationResult(false, "Vui lòng nhập email.");
        }
        if (string.IsNullOrWhiteSpace(request.Address))
        {
            return new OperationResult(false, "Vui lòng nhập địa chỉ.");
        }
        if (request.Address.Trim().Length > 200)
        {
            return new OperationResult(false, "Địa chỉ không được vượt quá 200 ký tự.");
        }
        if (!request.StartDate.HasValue)
        {
            return new OperationResult(false, "Vui lòng chọn ngày bắt đầu làm việc.");
        }
        if (request.StartDate.Value.Date > DateTime.Today)
        {
            return new OperationResult(false, "Ngày bắt đầu làm việc không được ở tương lai.");
        }
        if (request.DateOfBirth.Value.Date > request.StartDate.Value.Date)
        {
            return new OperationResult(false, "Ngày bắt đầu làm việc phải sau ngày sinh.");
        }

        OperationResult contactValidation = ValidationHelper.ValidateContactInfo(
            request.FullName,
            request.DateOfBirth,
            request.Phone,
            request.Email,
            out string fullName,
            out string? phone,
            out string? email);
        if (!contactValidation.Success)
        {
            return contactValidation;
        }

        string position = request.Position.Trim();
        if (string.IsNullOrEmpty(position))
        {
            return new OperationResult(false, "Vui lòng nhập vị trí làm việc.");
        }

        if (!TryParseHourlyRate(request.HourlyRateText, out double hourlyRate) || hourlyRate <= 0)
        {
            return new OperationResult(false, "Lương/giờ phải là số dương hợp lệ (ví dụ: 28000).");
        }

        string username = request.Username.Trim();
        if (string.IsNullOrEmpty(username))
        {
            return new OperationResult(false, "Tên đăng nhập không được để trống.");
        }
        if (username.Length is < 3 or > 30 ||
            username.Any(ch => !char.IsLetterOrDigit(ch) && ch is not '.' and not '_' and not '-'))
        {
            return new OperationResult(false, "Tên đăng nhập cần dài 3–30 ký tự, chỉ gồm chữ, số, dấu chấm, gạch ngang hoặc gạch dưới.");
        }

        bool isNew = request.DbEmployeeId is null;
        if (isNew)
        {
            if (string.IsNullOrEmpty(request.Password) || request.Password.Length < 6)
            {
                return new OperationResult(false, "Mật khẩu khởi tạo phải có ít nhất 6 ký tự.");
            }
        }
        else if (!string.IsNullOrEmpty(request.Password) && request.Password.Length < 6)
        {
            return new OperationResult(false, "Mật khẩu mới phải có ít nhất 6 ký tự.");
        }

        string workStatus = string.IsNullOrWhiteSpace(request.WorkStatus) ? "Đang làm việc" : request.WorkStatus.Trim();
        int isActive = workStatus == "Đã nghỉ việc" ? 0 : 1;
        string? gender = string.IsNullOrWhiteSpace(request.Gender) ? null : request.Gender.Trim();
        string? address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        string? dobIso = request.DateOfBirth?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string? startIso = request.StartDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();

        int? existingAccountId = null;
        if (!isNew)
        {
            using SqliteCommand findAcc = connection.CreateCommand();
            findAcc.Transaction = transaction;
            findAcc.CommandText = "SELECT AccountId FROM Employees WHERE Id = $id LIMIT 1;";
            findAcc.Parameters.AddWithValue("$id", request.DbEmployeeId!.Value);
            object? accScalar = findAcc.ExecuteScalar();
            if (accScalar is null || accScalar == DBNull.Value)
            {
                return new OperationResult(false, "Không tìm thấy nhân viên cần cập nhật.");
            }

            existingAccountId = Convert.ToInt32(accScalar, CultureInfo.InvariantCulture);
        }

        using (SqliteCommand dupCode = connection.CreateCommand())
        {
            dupCode.Transaction = transaction;
            dupCode.CommandText = """
                SELECT COUNT(*)
                FROM Accounts
                WHERE UPPER(AccountCode) = $code
                  AND ($excludeAccId IS NULL OR Id != $excludeAccId);
                """;
            dupCode.Parameters.AddWithValue("$code", employeeCode);
            dupCode.Parameters.AddWithValue("$excludeAccId", (object?)existingAccountId ?? DBNull.Value);
            if (Convert.ToInt64(dupCode.ExecuteScalar()) > 0)
            {
                return new OperationResult(false, $"Mã nhân viên '{employeeCode}' đã tồn tại.");
            }
        }

        using (SqliteCommand dupUser = connection.CreateCommand())
        {
            dupUser.Transaction = transaction;
            dupUser.CommandText = """
                SELECT COUNT(*)
                FROM Accounts
                WHERE Username = $username
                  AND ($excludeAccId IS NULL OR Id != $excludeAccId);
                """;
            dupUser.Parameters.AddWithValue("$username", username);
            dupUser.Parameters.AddWithValue("$excludeAccId", (object?)existingAccountId ?? DBNull.Value);
            if (Convert.ToInt64(dupUser.ExecuteScalar()) > 0)
            {
                return new OperationResult(false, $"Tên đăng nhập '{username}' đã được sử dụng.");
            }
        }

        if (isNew)
        {
            long newAccountId;
            using (SqliteCommand insAcc = connection.CreateCommand())
            {
                insAcc.Transaction = transaction;
                insAcc.CommandText = """
                    INSERT INTO Accounts (AccountCode, Username, PasswordHash, Role, FullName, IsActive, CreatedAt)
                    VALUES ($code, $username, $hash, 'Employee', $fullName, $isActive, $createdAt);
                    SELECT last_insert_rowid();
                    """;
                insAcc.Parameters.AddWithValue("$code", employeeCode);
                insAcc.Parameters.AddWithValue("$username", username);
                insAcc.Parameters.AddWithValue("$hash", PasswordHasher.Hash(request.Password));
                insAcc.Parameters.AddWithValue("$fullName", fullName);
                insAcc.Parameters.AddWithValue("$isActive", isActive);
                insAcc.Parameters.AddWithValue("$createdAt", DateTime.UtcNow.ToString("O"));
                newAccountId = Convert.ToInt64(insAcc.ExecuteScalar());
            }

            using (SqliteCommand insEmp = connection.CreateCommand())
            {
                insEmp.Transaction = transaction;
                insEmp.CommandText = """
                    INSERT INTO Employees (
                        AccountId, EmployeeCode, FullName, Gender, DateOfBirth,
                        Phone, Email, Address, Position, HourlyRate, StartDate, WorkStatus)
                    VALUES (
                        $accountId, $code, $fullName, $gender, $dob,
                        $phone, $email, $address, $position, $hourlyRate, $startDate, $workStatus);
                    """;
                insEmp.Parameters.AddWithValue("$accountId", newAccountId);
                BindEmployeeParams(insEmp, employeeCode, fullName, gender, dobIso, phone, email, address, position, hourlyRate, startIso, workStatus);
                insEmp.ExecuteNonQuery();
            }

            transaction.Commit();
            return new OperationResult(true, $"Đã thêm nhân viên {employeeCode} - {fullName}.");
        }
        else
        {
            using (SqliteCommand updAcc = connection.CreateCommand())
            {
                updAcc.Transaction = transaction;
                if (!string.IsNullOrEmpty(request.Password))
                {
                    updAcc.CommandText = """
                        UPDATE Accounts
                        SET AccountCode = $code,
                            Username = $username,
                            FullName = $fullName,
                            PasswordHash = $hash,
                            IsActive = $isActive
                        WHERE Id = $accountId;
                        """;
                    updAcc.Parameters.AddWithValue("$hash", PasswordHasher.Hash(request.Password));
                }
                else
                {
                    updAcc.CommandText = """
                        UPDATE Accounts
                        SET AccountCode = $code,
                            Username = $username,
                            FullName = $fullName,
                            IsActive = $isActive
                        WHERE Id = $accountId;
                        """;
                }

                updAcc.Parameters.AddWithValue("$code", employeeCode);
                updAcc.Parameters.AddWithValue("$username", username);
                updAcc.Parameters.AddWithValue("$fullName", fullName);
                updAcc.Parameters.AddWithValue("$isActive", isActive);
                updAcc.Parameters.AddWithValue("$accountId", existingAccountId!.Value);
                updAcc.ExecuteNonQuery();
            }

            using (SqliteCommand updEmp = connection.CreateCommand())
            {
                updEmp.Transaction = transaction;
                updEmp.CommandText = """
                    UPDATE Employees
                    SET EmployeeCode = $code,
                        FullName = $fullName,
                        Gender = $gender,
                        DateOfBirth = $dob,
                        Phone = $phone,
                        Email = $email,
                        Address = $address,
                        Position = $position,
                        HourlyRate = $hourlyRate,
                        StartDate = $startDate,
                        WorkStatus = $workStatus
                    WHERE Id = $empId;
                    """;
                updEmp.Parameters.AddWithValue("$empId", request.DbEmployeeId!.Value);
                BindEmployeeParams(updEmp, employeeCode, fullName, gender, dobIso, phone, email, address, position, hourlyRate, startIso, workStatus);
                updEmp.ExecuteNonQuery();
            }

            transaction.Commit();
            return new OperationResult(true, $"Đã cập nhật hồ sơ nhân viên {employeeCode} - {fullName}.");
        }
    }

    public OperationResult DeleteEmployee(int dbEmployeeId)
    {
        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();

        int accountId;
        string code;
        string name;
        using (SqliteCommand findCmd = connection.CreateCommand())
        {
            findCmd.Transaction = transaction;
            findCmd.CommandText = "SELECT AccountId, EmployeeCode, FullName FROM Employees WHERE Id = $id LIMIT 1;";
            findCmd.Parameters.AddWithValue("$id", dbEmployeeId);
            using SqliteDataReader reader = findCmd.ExecuteReader();
            if (!reader.Read())
            {
                return new OperationResult(false, "Không tìm thấy nhân viên cần xóa.");
            }

            accountId = reader.GetInt32(0);
            code = reader.GetString(1);
            name = reader.GetString(2);
        }

        using (SqliteCommand delCmd = connection.CreateCommand())
        {
            delCmd.Transaction = transaction;
            delCmd.CommandText = "DELETE FROM Accounts WHERE Id = $accountId;";
            delCmd.Parameters.AddWithValue("$accountId", accountId);
            delCmd.ExecuteNonQuery();
        }

        transaction.Commit();
        return new OperationResult(true, $"Đã xóa nhân viên {code} - {name}.");
    }

    private static void BindEmployeeParams(
        SqliteCommand cmd,
        string employeeCode,
        string fullName,
        string? gender,
        string? dobIso,
        string? phone,
        string? email,
        string? address,
        string position,
        double hourlyRate,
        string? startIso,
        string workStatus)
    {
        cmd.Parameters.AddWithValue("$code", employeeCode);
        cmd.Parameters.AddWithValue("$fullName", fullName);
        cmd.Parameters.AddWithValue("$gender", (object?)gender ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$dob", (object?)dobIso ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$phone", (object?)phone ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$email", (object?)email ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$address", (object?)address ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$position", position);
        cmd.Parameters.AddWithValue("$hourlyRate", hourlyRate);
        cmd.Parameters.AddWithValue("$startDate", (object?)startIso ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$workStatus", workStatus);
    }

    private static bool TryParseHourlyRate(string? rawText, out double value)
    {
        string cleaned = (rawText ?? string.Empty).Replace(".", string.Empty).Replace(",", string.Empty).Trim();
        return double.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
    }

    #endregion

    #region Tab 02: Ca làm & Phân công

    public List<AdminShiftItem> GetShifts()
    {
        var items = new List<AdminShiftItem>();
        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT Id, ShiftCode, ShiftName, StartTime, EndTime FROM Shifts ORDER BY StartTime, ShiftCode;";

        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            items.Add(new AdminShiftItem(
                DbShiftId: reader.GetInt32(0),
                ShiftId: reader.GetString(1),
                ShiftName: reader.GetString(2),
                StartTime: reader.GetString(3),
                EndTime: reader.GetString(4)));
        }

        return items;
    }

    public OperationResult AddShift(string shiftCode, string shiftName, TimeSpan? startTime, TimeSpan? endTime)
    {
        OperationResult validation = ValidateShiftInput(shiftCode, shiftName, startTime, endTime, out string code, out string name, out string startStr, out string endStr);
        if (!validation.Success)
        {
            return validation;
        }

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using (SqliteCommand dupCmd = connection.CreateCommand())
        {
            dupCmd.CommandText = "SELECT COUNT(*) FROM Shifts WHERE UPPER(ShiftCode) = $code;";
            dupCmd.Parameters.AddWithValue("$code", code);
            if (Convert.ToInt64(dupCmd.ExecuteScalar()) > 0)
            {
                return new OperationResult(false, $"Mã ca '{code}' đã tồn tại.");
            }
        }

        using SqliteCommand insCmd = connection.CreateCommand();
        insCmd.CommandText = """
            INSERT INTO Shifts (ShiftCode, ShiftName, StartTime, EndTime)
            VALUES ($code, $name, $start, $end);
            """;
        insCmd.Parameters.AddWithValue("$code", code);
        insCmd.Parameters.AddWithValue("$name", name);
        insCmd.Parameters.AddWithValue("$start", startStr);
        insCmd.Parameters.AddWithValue("$end", endStr);
        insCmd.ExecuteNonQuery();

        return new OperationResult(true, $"Đã thêm ca làm {code} - {name}.");
    }

    public OperationResult UpdateShift(int dbShiftId, string shiftCode, string shiftName, TimeSpan? startTime, TimeSpan? endTime)
    {
        OperationResult validation = ValidateShiftInput(shiftCode, shiftName, startTime, endTime, out string code, out string name, out string startStr, out string endStr);
        if (!validation.Success)
        {
            return validation;
        }

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using (SqliteCommand dupCmd = connection.CreateCommand())
        {
            dupCmd.CommandText = "SELECT COUNT(*) FROM Shifts WHERE UPPER(ShiftCode) = $code AND Id != $id;";
            dupCmd.Parameters.AddWithValue("$code", code);
            dupCmd.Parameters.AddWithValue("$id", dbShiftId);
            if (Convert.ToInt64(dupCmd.ExecuteScalar()) > 0)
            {
                return new OperationResult(false, $"Mã ca '{code}' đã tồn tại.");
            }
        }

        using SqliteCommand updCmd = connection.CreateCommand();
        updCmd.CommandText = """
            UPDATE Shifts
            SET ShiftCode = $code,
                ShiftName = $name,
                StartTime = $start,
                EndTime = $end
            WHERE Id = $id;
            """;
        updCmd.Parameters.AddWithValue("$code", code);
        updCmd.Parameters.AddWithValue("$name", name);
        updCmd.Parameters.AddWithValue("$start", startStr);
        updCmd.Parameters.AddWithValue("$end", endStr);
        updCmd.Parameters.AddWithValue("$id", dbShiftId);
        int affected = updCmd.ExecuteNonQuery();

        return affected > 0
            ? new OperationResult(true, $"Đã cập nhật ca làm {code} - {name}.")
            : new OperationResult(false, "Không tìm thấy ca làm cần sửa.");
    }

    public OperationResult DeleteShift(int dbShiftId)
    {
        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using (SqliteCommand checkCmd = connection.CreateCommand())
        {
            checkCmd.CommandText = "SELECT COUNT(*) FROM ShiftAssignments WHERE ShiftId = $shiftId;";
            checkCmd.Parameters.AddWithValue("$shiftId", dbShiftId);
            if (Convert.ToInt64(checkCmd.ExecuteScalar()) > 0)
            {
                return new OperationResult(false, "Không thể xóa ca làm này vì đã có dữ liệu phân công liên quan.");
            }
        }

        using SqliteCommand delCmd = connection.CreateCommand();
        delCmd.CommandText = "DELETE FROM Shifts WHERE Id = $id;";
        delCmd.Parameters.AddWithValue("$id", dbShiftId);
        int affected = delCmd.ExecuteNonQuery();

        return affected > 0
            ? new OperationResult(true, "Đã xóa ca làm.")
            : new OperationResult(false, "Không tìm thấy ca làm cần xóa.");
    }

    public List<ShiftSelectOption> GetShiftSelectOptions()
    {
        return GetShifts()
            .Select(s => new ShiftSelectOption(s.DbShiftId, s.ShiftName, s.StartTime, s.EndTime))
            .ToList();
    }

    public List<EmployeeSelectOption> GetEmployeeSelectOptions(bool activeOnly = false)
    {
        var list = new List<EmployeeSelectOption>();
        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT Id, EmployeeCode, FullName
            FROM Employees
            WHERE ($activeOnly = 0 OR WorkStatus != 'Đã nghỉ việc')
            ORDER BY EmployeeCode, FullName;
            """;
        cmd.Parameters.AddWithValue("$activeOnly", activeOnly ? 1 : 0);

        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new EmployeeSelectOption(reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
        }

        return list;
    }

    public List<AdminShiftAssignmentItem> GetShiftAssignments(
        DateTime fromDate,
        DateTime toDate,
        int? employeeIdFilter,
        int? shiftIdFilter)
    {
        var items = new List<AdminShiftAssignmentItem>();
        string fromIso = fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string toIso = toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT
                sa.Id,
                sa.EmployeeId,
                sa.ShiftId,
                sa.AssignmentCode,
                sa.WorkDate,
                e.EmployeeCode,
                e.FullName,
                s.ShiftName,
                s.StartTime,
                s.EndTime,
                COALESCE(att.Status, sa.Status) AS EffectiveStatus
            FROM ShiftAssignments sa
            INNER JOIN Employees e ON e.Id = sa.EmployeeId
            INNER JOIN Shifts s ON s.Id = sa.ShiftId
            LEFT JOIN Attendances att ON att.AssignmentId = sa.Id
            WHERE sa.WorkDate BETWEEN $fromDate AND $toDate
              AND ($empId IS NULL OR sa.EmployeeId = $empId)
              AND ($shiftId IS NULL OR sa.ShiftId = $shiftId)
            ORDER BY sa.WorkDate, s.StartTime, e.EmployeeCode;
            """;
        cmd.Parameters.AddWithValue("$fromDate", fromIso);
        cmd.Parameters.AddWithValue("$toDate", toIso);
        cmd.Parameters.AddWithValue("$empId", (object?)employeeIdFilter ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$shiftId", (object?)shiftIdFilter ?? DBNull.Value);

        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string workDateIso = reader.GetString(4);
            items.Add(new AdminShiftAssignmentItem(
                DbAssignmentId: reader.GetInt32(0),
                DbEmployeeId: reader.GetInt32(1),
                DbShiftId: reader.GetInt32(2),
                AssignmentId: reader.GetString(3),
                WorkDate: FormatHelper.FormatDate(workDateIso),
                RawWorkDate: FormatHelper.ParseIsoDate(workDateIso) ?? DateTime.Today,
                EmployeeId: reader.GetString(5),
                EmployeeName: reader.GetString(6),
                ShiftName: reader.GetString(7),
                StartTime: reader.GetString(8),
                EndTime: reader.GetString(9),
                Status: reader.GetString(10)));
        }

        return items;
    }

    public OperationResult CreateShiftAssignment(DateTime workDate, int shiftId, int employeeId)
    {
        string workDateIso = workDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using (SqliteCommand empStatusCmd = connection.CreateCommand())
        {
            empStatusCmd.CommandText = "SELECT WorkStatus FROM Employees WHERE Id = $empId LIMIT 1;";
            empStatusCmd.Parameters.AddWithValue("$empId", employeeId);
            if (empStatusCmd.ExecuteScalar() is not string status)
            {
                return new OperationResult(false, "Không tìm thấy nhân viên được chọn.");
            }
            if (status == "Đã nghỉ việc")
            {
                return new OperationResult(false, "Không thể phân công nhân viên đã nghỉ việc.");
            }
        }

        using (SqliteCommand dupCmd = connection.CreateCommand())
        {
            dupCmd.CommandText = """
                SELECT COUNT(*)
                FROM ShiftAssignments
                WHERE WorkDate = $workDate AND EmployeeId = $empId AND ShiftId = $shiftId;
                """;
            dupCmd.Parameters.AddWithValue("$workDate", workDateIso);
            dupCmd.Parameters.AddWithValue("$empId", employeeId);
            dupCmd.Parameters.AddWithValue("$shiftId", shiftId);
            if (Convert.ToInt64(dupCmd.ExecuteScalar()) > 0)
            {
                return new OperationResult(false, "Nhân viên này đã được phân công vào ca này trong ngày đã chọn.");
            }
        }

        string nextCode = GenerateNextAssignmentCode(connection);

        using SqliteCommand insCmd = connection.CreateCommand();
        insCmd.CommandText = """
            INSERT INTO ShiftAssignments (AssignmentCode, WorkDate, EmployeeId, ShiftId, Status)
            VALUES ($code, $workDate, $empId, $shiftId, 'Chưa vào ca');
            """;
        insCmd.Parameters.AddWithValue("$code", nextCode);
        insCmd.Parameters.AddWithValue("$workDate", workDateIso);
        insCmd.Parameters.AddWithValue("$empId", employeeId);
        insCmd.Parameters.AddWithValue("$shiftId", shiftId);
        insCmd.ExecuteNonQuery();

        return new OperationResult(true, $"Đã phân công ca làm ({nextCode}) ngày {workDate:dd/MM/yyyy}.");
    }

    public OperationResult UpdateShiftAssignment(int dbAssignmentId, DateTime workDate, int shiftId, int employeeId)
    {
        string workDateIso = workDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using (SqliteCommand checkAtt = connection.CreateCommand())
        {
            checkAtt.CommandText = "SELECT ActualCheckIn FROM Attendances WHERE AssignmentId = $id LIMIT 1;";
            checkAtt.Parameters.AddWithValue("$id", dbAssignmentId);
            object? res = checkAtt.ExecuteScalar();
            if (res is string checkIn && !string.IsNullOrWhiteSpace(checkIn))
            {
                return new OperationResult(false, "Không thể sửa phân công đã có dữ liệu chấm công.");
            }
        }

        using (SqliteCommand dupCmd = connection.CreateCommand())
        {
            dupCmd.CommandText = """
                SELECT COUNT(*)
                FROM ShiftAssignments
                WHERE WorkDate = $workDate AND EmployeeId = $empId AND ShiftId = $shiftId AND Id != $id;
                """;
            dupCmd.Parameters.AddWithValue("$workDate", workDateIso);
            dupCmd.Parameters.AddWithValue("$empId", employeeId);
            dupCmd.Parameters.AddWithValue("$shiftId", shiftId);
            dupCmd.Parameters.AddWithValue("$id", dbAssignmentId);
            if (Convert.ToInt64(dupCmd.ExecuteScalar()) > 0)
            {
                return new OperationResult(false, "Nhân viên này đã được phân công vào ca này trong ngày đã chọn.");
            }
        }

        using SqliteCommand updCmd = connection.CreateCommand();
        updCmd.CommandText = """
            UPDATE ShiftAssignments
            SET WorkDate = $workDate,
                ShiftId = $shiftId,
                EmployeeId = $empId
            WHERE Id = $id;
            """;
        updCmd.Parameters.AddWithValue("$workDate", workDateIso);
        updCmd.Parameters.AddWithValue("$shiftId", shiftId);
        updCmd.Parameters.AddWithValue("$empId", employeeId);
        updCmd.Parameters.AddWithValue("$id", dbAssignmentId);
        int affected = updCmd.ExecuteNonQuery();

        return affected > 0
            ? new OperationResult(true, "Đã cập nhật phân công ca làm.")
            : new OperationResult(false, "Không tìm thấy phân công cần sửa.");
    }

    public OperationResult DeleteShiftAssignment(int dbAssignmentId)
    {
        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM ShiftAssignments WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", dbAssignmentId);
        int affected = cmd.ExecuteNonQuery();

        return affected > 0
            ? new OperationResult(true, "Đã hủy phân công ca làm.")
            : new OperationResult(false, "Không tìm thấy phân công cần hủy.");
    }

    private static OperationResult ValidateShiftInput(
        string shiftCode,
        string shiftName,
        TimeSpan? startTime,
        TimeSpan? endTime,
        out string code,
        out string name,
        out string startStr,
        out string endStr)
    {
        code = shiftCode.Trim().ToUpperInvariant();
        name = shiftName.Trim();
        startStr = string.Empty;
        endStr = string.Empty;

        if (string.IsNullOrEmpty(code))
        {
            return new OperationResult(false, "Mã ca không được để trống.");
        }
        if (string.IsNullOrEmpty(name))
        {
            return new OperationResult(false, "Tên ca không được để trống.");
        }
        if (!startTime.HasValue || !endTime.HasValue)
        {
            return new OperationResult(false, "Vui lòng chọn giờ bắt đầu và giờ kết thúc.");
        }

        var start = new TimeSpan(startTime.Value.Hours, startTime.Value.Minutes, 0);
        var end = new TimeSpan(endTime.Value.Hours, endTime.Value.Minutes, 0);
        if (start == end)
        {
            return new OperationResult(false, "Giờ bắt đầu và giờ kết thúc không được trùng nhau.");
        }

        startStr = start.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
        endStr = end.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
        return new OperationResult(true, string.Empty);
    }

    private static string GenerateNextAssignmentCode(SqliteConnection connection)
    {
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT AssignmentCode FROM ShiftAssignments;";
        int maxNum = 0;

        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string code = reader.GetString(0);
            if (code.StartsWith("PC", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(code[2..], out int num) &&
                num > maxNum)
            {
                maxNum = num;
            }
        }

        return $"PC{(maxNum + 1):D3}";
    }

    #endregion

    #region Tab 03: Quản lý chấm công

    public AdminAttendanceSummary GetAttendances(
        DateTime fromDate,
        DateTime toDate,
        int? employeeIdFilter,
        string? statusFilter)
    {
        var items = new List<AdminAttendanceItem>();
        int lateCount = 0;
        int absentCount = 0;
        int adjustedCount = 0;

        string fromIso = fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string toIso = toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string trimmedFilter = statusFilter?.Trim() ?? string.Empty;
        bool hasStatusFilter = !string.IsNullOrEmpty(trimmedFilter) && trimmedFilter != "Tất cả trạng thái";

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteCommand cmd = connection.CreateCommand();

        string statusClause = trimmedFilter == "Đúng giờ"
            ? "AND COALESCE(att.Status, sa.Status) IN ('Đúng giờ', 'Đã hoàn thành')"
            : hasStatusFilter
                ? "AND COALESCE(att.Status, sa.Status) = $status"
                : string.Empty;

        cmd.CommandText = $"""
            SELECT
                sa.Id,
                att.Id,
                COALESCE(att.AttendanceCode, '--') AS AttendanceCode,
                sa.WorkDate,
                e.EmployeeCode,
                e.FullName,
                s.ShiftName,
                s.StartTime,
                s.EndTime,
                att.ActualCheckIn,
                att.ActualCheckOut,
                COALESCE(att.WorkedHours, 0) AS WorkedHours,
                COALESCE(att.Status, sa.Status) AS EffectiveStatus,
                COALESCE(att.AdjustReason, '') AS AdjustReason
            FROM ShiftAssignments sa
            INNER JOIN Employees e ON e.Id = sa.EmployeeId
            INNER JOIN Shifts s ON s.Id = sa.ShiftId
            LEFT JOIN Attendances att ON att.AssignmentId = sa.Id
            WHERE sa.WorkDate BETWEEN $fromDate AND $toDate
              AND ($empId IS NULL OR sa.EmployeeId = $empId)
              {statusClause}
            ORDER BY sa.WorkDate DESC, s.StartTime DESC, e.EmployeeCode;
            """;
        cmd.Parameters.AddWithValue("$fromDate", fromIso);
        cmd.Parameters.AddWithValue("$toDate", toIso);
        cmd.Parameters.AddWithValue("$empId", (object?)employeeIdFilter ?? DBNull.Value);
        if (hasStatusFilter && trimmedFilter != "Đúng giờ")
        {
            cmd.Parameters.AddWithValue("$status", trimmedFilter);
        }

        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string actualIn = reader.IsDBNull(9) || string.IsNullOrWhiteSpace(reader.GetString(9)) ? "--:--" : reader.GetString(9);
            string actualOut = reader.IsDBNull(10) || string.IsNullOrWhiteSpace(reader.GetString(10)) ? "--:--" : reader.GetString(10);
            double workedHours = reader.GetDouble(11);
            string status = reader.GetString(12);

            switch (status)
            {
                case "Đi muộn":
                    lateCount++;
                    break;
                case "Vắng mặt":
                    absentCount++;
                    break;
                case "Đã điều chỉnh":
                    adjustedCount++;
                    break;
            }

            string hoursText = status == "Đang làm việc"
                ? "Đang làm"
                : FormatHelper.FormatHours(workedHours);

            items.Add(new AdminAttendanceItem(
                DbAssignmentId: reader.GetInt32(0),
                DbAttendanceId: reader.IsDBNull(1) ? null : reader.GetInt64(1),
                AttendanceId: reader.GetString(2),
                WorkDate: FormatHelper.FormatDate(reader.GetString(3)),
                EmployeeId: reader.GetString(4),
                EmployeeName: reader.GetString(5),
                ShiftName: reader.GetString(6),
                ScheduledStart: reader.GetString(7),
                ScheduledEnd: reader.GetString(8),
                ActualCheckIn: actualIn,
                ActualCheckOut: actualOut,
                TotalHours: hoursText,
                Status: status,
                AdjustReason: reader.GetString(13)));
        }

        return new AdminAttendanceSummary(items, lateCount, absentCount, adjustedCount);
    }

    public OperationResult AdjustAttendance(
        int dbAssignmentId,
        TimeSpan? checkIn,
        TimeSpan? checkOut,
        string reason)
    {
        string trimmedReason = reason.Trim();
        if (string.IsNullOrEmpty(trimmedReason))
        {
            return new OperationResult(false, "Vui lòng nhập lý do điều chỉnh chấm công.");
        }

        if (!checkIn.HasValue && checkOut.HasValue)
        {
            return new OperationResult(false, "Vui lòng chọn giờ vào thực tế trước khi nhập giờ ra.");
        }

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();

        string scheduledStart;
        string scheduledEnd;
        long? existingAttId;
        using (SqliteCommand infoCmd = connection.CreateCommand())
        {
            infoCmd.Transaction = transaction;
            infoCmd.CommandText = """
                SELECT s.StartTime, s.EndTime, att.Id
                FROM ShiftAssignments sa
                INNER JOIN Shifts s ON s.Id = sa.ShiftId
                LEFT JOIN Attendances att ON att.AssignmentId = sa.Id
                WHERE sa.Id = $id
                LIMIT 1;
                """;
            infoCmd.Parameters.AddWithValue("$id", dbAssignmentId);
            using SqliteDataReader reader = infoCmd.ExecuteReader();
            if (!reader.Read())
            {
                return new OperationResult(false, "Không tìm thấy bản ghi phân công/chấm công.");
            }

            scheduledStart = reader.GetString(0);
            scheduledEnd = reader.GetString(1);
            existingAttId = reader.IsDBNull(2) ? null : reader.GetInt64(2);
        }

        string? inText = checkIn.HasValue ? new TimeSpan(checkIn.Value.Hours, checkIn.Value.Minutes, 0).ToString(@"hh\:mm", CultureInfo.InvariantCulture) : null;
        string? outText = checkOut.HasValue ? new TimeSpan(checkOut.Value.Hours, checkOut.Value.Minutes, 0).ToString(@"hh\:mm", CultureInfo.InvariantCulture) : null;

        double workedHours = 0;
        string status;

        if (inText is null && outText is null)
        {
            status = "Vắng mặt";
        }
        else if (inText is not null && outText is null)
        {
            status = "Đang làm việc";
        }
        else
        {
            (workedHours, _) = FormatHelper.EvaluateCheckOut(scheduledStart, scheduledEnd, inText!, outText!);
            status = "Đã điều chỉnh";
        }

        string updatedAt = DateTime.UtcNow.ToString("O");
        if (existingAttId is null)
        {
            using SqliteCommand insCmd = connection.CreateCommand();
            insCmd.Transaction = transaction;
            insCmd.CommandText = """
                INSERT INTO Attendances (
                    AttendanceCode, AssignmentId, ActualCheckIn, ActualCheckOut,
                    WorkedHours, Status, AdjustReason, UpdatedAt)
                VALUES ($code, $assignmentId, $in, $out, $hours, $status, $reason, $updatedAt);
                """;
            insCmd.Parameters.AddWithValue("$code", $"CC{dbAssignmentId:D3}");
            insCmd.Parameters.AddWithValue("$assignmentId", dbAssignmentId);
            insCmd.Parameters.AddWithValue("$in", (object?)inText ?? DBNull.Value);
            insCmd.Parameters.AddWithValue("$out", (object?)outText ?? DBNull.Value);
            insCmd.Parameters.AddWithValue("$hours", workedHours);
            insCmd.Parameters.AddWithValue("$status", status);
            insCmd.Parameters.AddWithValue("$reason", trimmedReason);
            insCmd.Parameters.AddWithValue("$updatedAt", updatedAt);
            insCmd.ExecuteNonQuery();
        }
        else
        {
            using SqliteCommand updCmd = connection.CreateCommand();
            updCmd.Transaction = transaction;
            updCmd.CommandText = """
                UPDATE Attendances
                SET ActualCheckIn = $in,
                    ActualCheckOut = $out,
                    WorkedHours = $hours,
                    Status = $status,
                    AdjustReason = $reason,
                    UpdatedAt = $updatedAt
                WHERE Id = $attId;
                """;
            updCmd.Parameters.AddWithValue("$in", (object?)inText ?? DBNull.Value);
            updCmd.Parameters.AddWithValue("$out", (object?)outText ?? DBNull.Value);
            updCmd.Parameters.AddWithValue("$hours", workedHours);
            updCmd.Parameters.AddWithValue("$status", status);
            updCmd.Parameters.AddWithValue("$reason", trimmedReason);
            updCmd.Parameters.AddWithValue("$updatedAt", updatedAt);
            updCmd.Parameters.AddWithValue("$attId", existingAttId.Value);
            updCmd.ExecuteNonQuery();
        }

        using (SqliteCommand updSa = connection.CreateCommand())
        {
            updSa.Transaction = transaction;
            updSa.CommandText = "UPDATE ShiftAssignments SET Status = $status WHERE Id = $id;";
            updSa.Parameters.AddWithValue("$status", status);
            updSa.Parameters.AddWithValue("$id", dbAssignmentId);
            updSa.ExecuteNonQuery();
        }

        transaction.Commit();
        return new OperationResult(true, $"Đã lưu điều chỉnh chấm công ({status}).");
    }

    #endregion

    #region Tab 04: Quản lý tiền công

    public AdminPayrollSummary GetMonthlyPayrolls(
        int month,
        int year,
        int? employeeIdFilter,
        string? statusFilter)
    {
        var items = new List<AdminPayrollItem>();
        double totalHours = 0;
        double totalAmount = 0;
        double paidAmount = 0;
        double unpaidAmount = 0;

        bool filterStatus = !string.IsNullOrWhiteSpace(statusFilter) && statusFilter != "Tất cả";

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT
                p.EmployeeId,
                e.EmployeeCode,
                e.FullName,
                p.TotalShifts,
                p.TotalHours,
                p.HourlyRate,
                p.TotalAmount,
                p.PaymentStatus
            FROM Payrolls p
            INNER JOIN Employees e ON e.Id = p.EmployeeId
            WHERE p.Month = $month
              AND p.Year = $year
              AND ($empId IS NULL OR p.EmployeeId = $empId)
              AND ($filterStatus = 0 OR p.PaymentStatus = $status)
            ORDER BY e.EmployeeCode, e.FullName;
            """;
        cmd.Parameters.AddWithValue("$month", month);
        cmd.Parameters.AddWithValue("$year", year);
        cmd.Parameters.AddWithValue("$empId", (object?)employeeIdFilter ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$filterStatus", filterStatus ? 1 : 0);
        cmd.Parameters.AddWithValue("$status", statusFilter ?? string.Empty);

        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            int shifts = reader.GetInt32(3);
            double hours = reader.GetDouble(4);
            double rate = reader.GetDouble(5);
            double amount = reader.GetDouble(6);
            string payStatus = reader.GetString(7);

            totalHours += hours;
            totalAmount += amount;
            if (payStatus == "Đã thanh toán")
            {
                paidAmount += amount;
            }
            else
            {
                unpaidAmount += amount;
            }

            items.Add(new AdminPayrollItem(
                DbEmployeeId: reader.GetInt32(0),
                EmployeeId: reader.GetString(1),
                EmployeeName: reader.GetString(2),
                RawShifts: shifts,
                TotalShifts: $"{shifts} ca",
                RawHours: hours,
                TotalHours: FormatHelper.FormatHours(hours),
                RawHourlyRate: rate,
                HourlyRate: FormatHelper.FormatCurrency(rate),
                RawTotalPay: amount,
                TotalPay: FormatHelper.FormatCurrency(amount),
                PaymentStatus: payStatus));
        }

        return new AdminPayrollSummary(
            Items: items,
            EmployeesCount: items.Count,
            TotalHours: Math.Round(totalHours, 2),
            TotalAmount: Math.Round(totalAmount, 0),
            PaidAmount: Math.Round(paidAmount, 0),
            UnpaidAmount: Math.Round(unpaidAmount, 0));
    }

    public OperationResult CalculateMonthlyPayrolls(int month, int year)
    {
        string monthPrefix = $"{year:D4}-{month:D2}-%";
        string nowIso = DateTime.UtcNow.ToString("O");

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();

        var aggregates = new List<(int EmployeeId, int Shifts, double Hours, double Rate, double Amount)>();
        using (SqliteCommand aggCmd = connection.CreateCommand())
        {
            aggCmd.Transaction = transaction;
            aggCmd.CommandText = """
                SELECT
                    e.Id,
                    COUNT(att.Id) AS TotalShifts,
                    COALESCE(SUM(att.WorkedHours), 0) AS TotalHours,
                    e.HourlyRate
                FROM Employees e
                INNER JOIN ShiftAssignments sa ON sa.EmployeeId = e.Id
                INNER JOIN Attendances att ON att.AssignmentId = sa.Id
                WHERE sa.WorkDate LIKE $monthPrefix
                  AND att.ActualCheckIn IS NOT NULL
                  AND att.ActualCheckOut IS NOT NULL
                GROUP BY e.Id, e.HourlyRate;
                """;
            aggCmd.Parameters.AddWithValue("$monthPrefix", monthPrefix);

            using SqliteDataReader reader = aggCmd.ExecuteReader();
            while (reader.Read())
            {
                int empId = reader.GetInt32(0);
                int shifts = reader.GetInt32(1);
                double hours = Math.Round(reader.GetDouble(2), 2);
                double rate = reader.GetDouble(3);
                double amount = Math.Round(hours * rate, 0);
                aggregates.Add((empId, shifts, hours, rate, amount));
            }
        }

        // Clean stale unpaid rows if employee no longer has completed shifts in that month
        using (SqliteCommand cleanCmd = connection.CreateCommand())
        {
            cleanCmd.Transaction = transaction;
            cleanCmd.CommandText = """
                DELETE FROM Payrolls
                WHERE Month = $month
                  AND Year = $year
                  AND PaymentStatus != 'Đã thanh toán'
                  AND EmployeeId NOT IN (
                      SELECT DISTINCT sa.EmployeeId
                      FROM ShiftAssignments sa
                      INNER JOIN Attendances att ON att.AssignmentId = sa.Id
                      WHERE sa.WorkDate LIKE $monthPrefix
                        AND att.ActualCheckIn IS NOT NULL
                        AND att.ActualCheckOut IS NOT NULL
                  );
                """;
            cleanCmd.Parameters.AddWithValue("$month", month);
            cleanCmd.Parameters.AddWithValue("$year", year);
            cleanCmd.Parameters.AddWithValue("$monthPrefix", monthPrefix);
            cleanCmd.ExecuteNonQuery();
        }

        int updatedCount = 0;
        foreach (var item in aggregates)
        {
            string? existingStatus = null;
            using (SqliteCommand findPr = connection.CreateCommand())
            {
                findPr.Transaction = transaction;
                findPr.CommandText = "SELECT PaymentStatus FROM Payrolls WHERE EmployeeId = $empId AND Month = $month AND Year = $year LIMIT 1;";
                findPr.Parameters.AddWithValue("$empId", item.EmployeeId);
                findPr.Parameters.AddWithValue("$month", month);
                findPr.Parameters.AddWithValue("$year", year);
                existingStatus = findPr.ExecuteScalar() as string;
            }

            if (existingStatus == "Đã thanh toán")
            {
                continue;
            }

            if (existingStatus is null)
            {
                using SqliteCommand insPr = connection.CreateCommand();
                insPr.Transaction = transaction;
                insPr.CommandText = """
                    INSERT INTO Payrolls (
                        EmployeeId, Month, Year, TotalShifts, TotalHours,
                        HourlyRate, TotalAmount, PaymentStatus, PaidAt, UpdatedAt)
                    VALUES (
                        $empId, $month, $year, $shifts, $hours,
                        $rate, $amount, 'Chưa thanh toán', NULL, $updatedAt);
                    """;
                insPr.Parameters.AddWithValue("$empId", item.EmployeeId);
                insPr.Parameters.AddWithValue("$month", month);
                insPr.Parameters.AddWithValue("$year", year);
                insPr.Parameters.AddWithValue("$shifts", item.Shifts);
                insPr.Parameters.AddWithValue("$hours", item.Hours);
                insPr.Parameters.AddWithValue("$rate", item.Rate);
                insPr.Parameters.AddWithValue("$amount", item.Amount);
                insPr.Parameters.AddWithValue("$updatedAt", nowIso);
                insPr.ExecuteNonQuery();
            }
            else
            {
                using SqliteCommand updPr = connection.CreateCommand();
                updPr.Transaction = transaction;
                updPr.CommandText = """
                    UPDATE Payrolls
                    SET TotalShifts = $shifts,
                        TotalHours = $hours,
                        HourlyRate = $rate,
                        TotalAmount = $amount,
                        UpdatedAt = $updatedAt
                    WHERE EmployeeId = $empId AND Month = $month AND Year = $year;
                    """;
                updPr.Parameters.AddWithValue("$shifts", item.Shifts);
                updPr.Parameters.AddWithValue("$hours", item.Hours);
                updPr.Parameters.AddWithValue("$rate", item.Rate);
                updPr.Parameters.AddWithValue("$amount", item.Amount);
                updPr.Parameters.AddWithValue("$updatedAt", nowIso);
                updPr.Parameters.AddWithValue("$empId", item.EmployeeId);
                updPr.Parameters.AddWithValue("$month", month);
                updPr.Parameters.AddWithValue("$year", year);
                updPr.ExecuteNonQuery();
            }

            updatedCount++;
        }

        transaction.Commit();

        if (aggregates.Count == 0)
        {
            return new OperationResult(true, $"Chưa có ca làm hoàn thành nào trong tháng {month:D2}/{year}.");
        }

        return new OperationResult(true, $"Đã tính tiền công tháng {month:D2}/{year} (cập nhật {updatedCount}/{aggregates.Count} bảng lương).");
    }

    public OperationResult ConfirmPayrollPayment(int employeeId, int month, int year)
    {
        string nowIso = DateTime.UtcNow.ToString("O");
        using SqliteConnection connection = DatabaseInitializer.CreateConnection();

        using (SqliteCommand checkCmd = connection.CreateCommand())
        {
            checkCmd.CommandText = "SELECT PaymentStatus FROM Payrolls WHERE EmployeeId = $empId AND Month = $month AND Year = $year LIMIT 1;";
            checkCmd.Parameters.AddWithValue("$empId", employeeId);
            checkCmd.Parameters.AddWithValue("$month", month);
            checkCmd.Parameters.AddWithValue("$year", year);

            if (checkCmd.ExecuteScalar() is not string status)
            {
                return new OperationResult(false, "Chưa có bảng lương cho nhân viên này. Vui lòng bấm 'Tính tiền công' trước.");
            }
            if (status == "Đã thanh toán")
            {
                return new OperationResult(false, "Bảng lương này đã được xác nhận thanh toán trước đó.");
            }
        }

        using SqliteCommand updCmd = connection.CreateCommand();
        updCmd.CommandText = """
            UPDATE Payrolls
            SET PaymentStatus = 'Đã thanh toán',
                PaidAt = $paidAt,
                UpdatedAt = $paidAt
            WHERE EmployeeId = $empId AND Month = $month AND Year = $year;
            """;
        updCmd.Parameters.AddWithValue("$paidAt", nowIso);
        updCmd.Parameters.AddWithValue("$empId", employeeId);
        updCmd.Parameters.AddWithValue("$month", month);
        updCmd.Parameters.AddWithValue("$year", year);
        updCmd.ExecuteNonQuery();

        return new OperationResult(true, $"Đã xác nhận thanh toán tiền công tháng {month:D2}/{year}.");
    }

    public List<AdminPayrollDetailItem> GetEmployeePayrollDetails(int employeeId, int month, int year, double appliedHourlyRate)
    {
        var details = new List<AdminPayrollDetailItem>();
        string monthPrefix = $"{year:D4}-{month:D2}-%";

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT
                sa.WorkDate,
                s.ShiftName,
                att.ActualCheckIn,
                att.ActualCheckOut,
                att.WorkedHours
            FROM ShiftAssignments sa
            INNER JOIN Shifts s ON s.Id = sa.ShiftId
            INNER JOIN Attendances att ON att.AssignmentId = sa.Id
            WHERE sa.EmployeeId = $empId
              AND sa.WorkDate LIKE $monthPrefix
              AND att.ActualCheckIn IS NOT NULL
              AND att.ActualCheckOut IS NOT NULL
            ORDER BY sa.WorkDate, s.StartTime, sa.Id;
            """;
        cmd.Parameters.AddWithValue("$empId", employeeId);
        cmd.Parameters.AddWithValue("$monthPrefix", monthPrefix);

        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            double hours = reader.GetDouble(4);
            double amount = Math.Round(hours * appliedHourlyRate, 0);

            details.Add(new AdminPayrollDetailItem(
                WorkDate: FormatHelper.FormatDate(reader.GetString(0)),
                ShiftName: reader.GetString(1),
                TimeRange: $"{reader.GetString(2)} - {reader.GetString(3)}",
                Hours: FormatHelper.FormatHours(hours),
                Amount: FormatHelper.FormatCurrency(amount)));
        }

        return details;
    }

    #endregion

    #region Tab 05: Tài khoản cá nhân Admin

    public AdminAccountProfile? GetAdminProfile(int accountId)
    {
        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT Id, AccountCode, Role, Username, FullName, DateOfBirth, Gender, Phone, Email, Address
            FROM Accounts
            WHERE Id = $accountId
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$accountId", accountId);

        using SqliteDataReader reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        return new AdminAccountProfile(
            AccountId: reader.GetInt32(0),
            AccountCode: reader.GetString(1),
            RoleDisplayName: reader.GetString(2) == UserRoles.Admin ? "Quản lý" : reader.GetString(2),
            Username: reader.GetString(3),
            FullName: reader.GetString(4),
            DateOfBirth: reader.IsDBNull(5) ? null : FormatHelper.ParseIsoDate(reader.GetString(5)),
            Gender: reader.IsDBNull(6) ? null : reader.GetString(6),
            Phone: reader.IsDBNull(7) ? null : reader.GetString(7),
            Email: reader.IsDBNull(8) ? null : reader.GetString(8),
            Address: reader.IsDBNull(9) ? null : reader.GetString(9));
    }

    public OperationResult UpdateAdminProfile(
        int accountId,
        string username,
        string fullName,
        DateTime? birthDate,
        string? gender,
        string? phone,
        string? email,
        string? address)
    {
        string trimmedUsername = username.Trim();
        if (string.IsNullOrEmpty(trimmedUsername))
        {
            return new OperationResult(false, "Tên đăng nhập không được để trống.");
        }

        OperationResult contactValidation = ValidationHelper.ValidateContactInfo(
            fullName,
            birthDate,
            phone,
            email,
            out string trimmedName,
            out string? trimmedPhone,
            out string? trimmedEmail);
        if (!contactValidation.Success)
        {
            return contactValidation;
        }

        string? trimmedGender = string.IsNullOrWhiteSpace(gender) ? null : gender.Trim();
        string? trimmedAddress = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
        string? dobIso = birthDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using (SqliteCommand dupCmd = connection.CreateCommand())
        {
            dupCmd.CommandText = "SELECT COUNT(*) FROM Accounts WHERE Username = $username AND Id != $accountId;";
            dupCmd.Parameters.AddWithValue("$username", trimmedUsername);
            dupCmd.Parameters.AddWithValue("$accountId", accountId);
            if (Convert.ToInt64(dupCmd.ExecuteScalar()) > 0)
            {
                return new OperationResult(false, $"Tên đăng nhập '{trimmedUsername}' đã được sử dụng.");
            }
        }

        using SqliteCommand updCmd = connection.CreateCommand();
        updCmd.CommandText = """
            UPDATE Accounts
            SET Username = $username,
                FullName = $fullName,
                DateOfBirth = $dob,
                Gender = $gender,
                Phone = $phone,
                Email = $email,
                Address = $address
            WHERE Id = $accountId;
            """;
        updCmd.Parameters.AddWithValue("$username", trimmedUsername);
        updCmd.Parameters.AddWithValue("$fullName", trimmedName);
        updCmd.Parameters.AddWithValue("$dob", (object?)dobIso ?? DBNull.Value);
        updCmd.Parameters.AddWithValue("$gender", (object?)trimmedGender ?? DBNull.Value);
        updCmd.Parameters.AddWithValue("$phone", (object?)trimmedPhone ?? DBNull.Value);
        updCmd.Parameters.AddWithValue("$email", (object?)trimmedEmail ?? DBNull.Value);
        updCmd.Parameters.AddWithValue("$address", (object?)trimmedAddress ?? DBNull.Value);
        updCmd.Parameters.AddWithValue("$accountId", accountId);
        updCmd.ExecuteNonQuery();

        return new OperationResult(true, "Đã cập nhật thông tin tài khoản quản lý.");
    }

    public OperationResult ChangePassword(
        int accountId,
        string currentPassword,
        string newPassword,
        string confirmPassword) =>
        AuthService.ChangePassword(accountId, currentPassword, newPassword, confirmPassword);

    #endregion
}
