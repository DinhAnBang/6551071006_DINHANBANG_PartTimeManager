using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Data.Sqlite;
using PartTimeManager.Data;
using PartTimeManager.Helpers;
using PartTimeManager.Models;

namespace PartTimeManager.Services;

public sealed class EmployeeService
{

    public EmployeeProfile GetProfileByAccountId(int accountId)
    {
        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        EnsureEmployeeRecord(connection, accountId);

        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT
                e.Id,
                a.Id,
                e.EmployeeCode,
                a.Username,
                a.Role,
                e.FullName,
                e.Gender,
                e.DateOfBirth,
                e.Phone,
                e.Email,
                e.Address,
                e.Position,
                e.HourlyRate,
                e.StartDate,
                e.WorkStatus
            FROM Employees e
            INNER JOIN Accounts a ON a.Id = e.AccountId
            WHERE a.Id = $accountId
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$accountId", accountId);

        using SqliteDataReader reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            throw new InvalidOperationException($"Không tìm thấy hồ sơ nhân viên cho tài khoản Id={accountId}.");
        }

        string role = reader.GetString(4);
        string roleDisplay = role switch
        {
            UserRoles.Admin => "Quản lý",
            UserRoles.Employee => "Nhân viên",
            _ => role
        };

        return new EmployeeProfile(
            EmployeeId: reader.GetInt32(0),
            AccountId: reader.GetInt32(1),
            EmployeeCode: reader.GetString(2),
            Username: reader.GetString(3),
            RoleDisplayName: roleDisplay,
            FullName: reader.GetString(5),
            Gender: reader.IsDBNull(6) ? null : reader.GetString(6),
            DateOfBirth: reader.IsDBNull(7) ? null : FormatHelper.ParseIsoDate(reader.GetString(7)),
            Phone: reader.IsDBNull(8) ? null : reader.GetString(8),
            Email: reader.IsDBNull(9) ? null : reader.GetString(9),
            Address: reader.IsDBNull(10) ? null : reader.GetString(10),
            Position: reader.GetString(11),
            HourlyRate: reader.GetDouble(12),
            StartDate: reader.IsDBNull(13) ? null : FormatHelper.ParseIsoDate(reader.GetString(13)),
            WorkStatus: reader.GetString(14));
    }

    public OperationResult UpdatePersonalProfile(
        int accountId,
        string fullName,
        string? gender,
        DateTime? birthDate,
        string? phone,
        string? email,
        string? address)
    {
        OperationResult validation = ValidationHelper.ValidateContactInfo(
            fullName,
            birthDate,
            phone,
            email,
            out string trimmedName,
            out string? trimmedPhone,
            out string? trimmedEmail);
        if (!validation.Success)
        {
            return validation;
        }

        string? trimmedGender = string.IsNullOrWhiteSpace(gender) ? null : gender.Trim();
        string? trimmedAddress = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
        string? dobIso = birthDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        EnsureEmployeeRecord(connection, accountId);
        using SqliteTransaction transaction = connection.BeginTransaction();

        using (SqliteCommand empCmd = connection.CreateCommand())
        {
            empCmd.Transaction = transaction;
            empCmd.CommandText = """
                UPDATE Employees
                SET FullName = $fullName,
                    Gender = $gender,
                    DateOfBirth = $dob,
                    Phone = $phone,
                    Email = $email,
                    Address = $address
                WHERE AccountId = $accountId;
                """;
            empCmd.Parameters.AddWithValue("$fullName", trimmedName);
            empCmd.Parameters.AddWithValue("$gender", (object?)trimmedGender ?? DBNull.Value);
            empCmd.Parameters.AddWithValue("$dob", (object?)dobIso ?? DBNull.Value);
            empCmd.Parameters.AddWithValue("$phone", (object?)trimmedPhone ?? DBNull.Value);
            empCmd.Parameters.AddWithValue("$email", (object?)trimmedEmail ?? DBNull.Value);
            empCmd.Parameters.AddWithValue("$address", (object?)trimmedAddress ?? DBNull.Value);
            empCmd.Parameters.AddWithValue("$accountId", accountId);
            empCmd.ExecuteNonQuery();
        }

        using (SqliteCommand accCmd = connection.CreateCommand())
        {
            accCmd.Transaction = transaction;
            accCmd.CommandText = "UPDATE Accounts SET FullName = $fullName WHERE Id = $accountId;";
            accCmd.Parameters.AddWithValue("$fullName", trimmedName);
            accCmd.Parameters.AddWithValue("$accountId", accountId);
            accCmd.ExecuteNonQuery();
        }

        transaction.Commit();
        return new OperationResult(true, "Đã lưu thông tin cá nhân vào cơ sở dữ liệu.");
    }

    public OperationResult ChangePassword(
        int accountId,
        string currentPassword,
        string newPassword,
        string confirmPassword) =>
        AuthService.ChangePassword(accountId, currentPassword, newPassword, confirmPassword);

    public List<string> GetAvailableShiftNames()
    {
        var names = new List<string>();
        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT DISTINCT ShiftName
            FROM Shifts
            ORDER BY StartTime, ShiftName;
            """;

        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    public List<EmployeeTodayShiftItem> GetTodayShifts(int employeeId, DateTime date)
    {
        var items = new List<EmployeeTodayShiftItem>();
        string isoDate = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT
                sa.Id,
                sa.AssignmentCode,
                s.ShiftName,
                s.StartTime,
                s.EndTime,
                att.ActualCheckIn,
                att.ActualCheckOut,
                COALESCE(att.Status, sa.Status) AS EffectiveStatus
            FROM ShiftAssignments sa
            INNER JOIN Shifts s ON s.Id = sa.ShiftId
            LEFT JOIN Attendances att ON att.AssignmentId = sa.Id
            WHERE sa.EmployeeId = $employeeId
              AND sa.WorkDate = $workDate
            ORDER BY s.StartTime, sa.Id;
            """;
        cmd.Parameters.AddWithValue("$employeeId", employeeId);
        cmd.Parameters.AddWithValue("$workDate", isoDate);

        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string actualIn = reader.IsDBNull(5) || string.IsNullOrWhiteSpace(reader.GetString(5))
                ? "--:--"
                : reader.GetString(5);
            string actualOut = reader.IsDBNull(6) || string.IsNullOrWhiteSpace(reader.GetString(6))
                ? "--:--"
                : reader.GetString(6);
            string status = reader.GetString(7);

            items.Add(new EmployeeTodayShiftItem(
                DbAssignmentId: reader.GetInt32(0),
                AssignmentId: reader.GetString(1),
                ShiftName: reader.GetString(2),
                ScheduledStart: reader.GetString(3),
                ScheduledEnd: reader.GetString(4),
                ActualCheckIn: actualIn,
                ActualCheckOut: actualOut,
                Status: status));
        }

        return items;
    }

    public OperationResult CheckIn(int employeeId, int assignmentId, DateTime timestamp)
    {
        string todayIso = timestamp.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string checkInText = timestamp.ToString("HH:mm", CultureInfo.InvariantCulture);

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();

        using SqliteCommand checkCmd = connection.CreateCommand();
        checkCmd.Transaction = transaction;
        checkCmd.CommandText = """
            SELECT
                sa.WorkDate,
                s.ShiftName,
                COALESCE(att.Status, sa.Status),
                att.Id,
                att.ActualCheckIn
            FROM ShiftAssignments sa
            INNER JOIN Shifts s ON s.Id = sa.ShiftId
            LEFT JOIN Attendances att ON att.AssignmentId = sa.Id
            WHERE sa.Id = $assignmentId
              AND sa.EmployeeId = $employeeId
            LIMIT 1;
            """;
        checkCmd.Parameters.AddWithValue("$assignmentId", assignmentId);
        checkCmd.Parameters.AddWithValue("$employeeId", employeeId);

        using SqliteDataReader reader = checkCmd.ExecuteReader();
        if (!reader.Read())
        {
            return new OperationResult(false, "Không tìm thấy ca làm được phân công.");
        }

        string workDate = reader.GetString(0);
        string shiftName = reader.GetString(1);
        string currentStatus = reader.GetString(2);
        long? attendanceId = reader.IsDBNull(3) ? null : reader.GetInt64(3);
        string? existingCheckIn = reader.IsDBNull(4) ? null : reader.GetString(4);
        reader.Close();

        if (workDate != todayIso)
        {
            return new OperationResult(false, "Chỉ có thể chấm công vào cho ca làm việc của ngày hôm nay.");
        }

        if (currentStatus == "Vắng mặt")
        {
            return new OperationResult(false, "Ca làm này đã được ghi nhận vắng mặt.");
        }

        if (!string.IsNullOrWhiteSpace(existingCheckIn))
        {
            return new OperationResult(false, "Ca làm này đã được chấm công vào trước đó.");
        }

        string updatedAt = DateTime.UtcNow.ToString("O");

        if (attendanceId is null)
        {
            using SqliteCommand insertAtt = connection.CreateCommand();
            insertAtt.Transaction = transaction;
            insertAtt.CommandText = """
                INSERT INTO Attendances (AttendanceCode, AssignmentId, ActualCheckIn, ActualCheckOut, WorkedHours, Status, UpdatedAt)
                VALUES ($code, $assignmentId, $checkIn, NULL, 0, 'Đang làm việc', $updatedAt);
                """;
            insertAtt.Parameters.AddWithValue("$code", DatabaseInitializer.GenerateNextAttendanceCode(connection, transaction));
            insertAtt.Parameters.AddWithValue("$assignmentId", assignmentId);
            insertAtt.Parameters.AddWithValue("$checkIn", checkInText);
            insertAtt.Parameters.AddWithValue("$updatedAt", updatedAt);
            insertAtt.ExecuteNonQuery();
        }
        else
        {
            using SqliteCommand updateAtt = connection.CreateCommand();
            updateAtt.Transaction = transaction;
            updateAtt.CommandText = """
                UPDATE Attendances
                SET ActualCheckIn = $checkIn,
                    Status = 'Đang làm việc',
                    UpdatedAt = $updatedAt
                WHERE Id = $attendanceId;
                """;
            updateAtt.Parameters.AddWithValue("$checkIn", checkInText);
            updateAtt.Parameters.AddWithValue("$updatedAt", updatedAt);
            updateAtt.Parameters.AddWithValue("$attendanceId", attendanceId.Value);
            updateAtt.ExecuteNonQuery();
        }

        using (SqliteCommand updateAssign = connection.CreateCommand())
        {
            updateAssign.Transaction = transaction;
            updateAssign.CommandText = "UPDATE ShiftAssignments SET Status = 'Đang làm việc' WHERE Id = $assignmentId;";
            updateAssign.Parameters.AddWithValue("$assignmentId", assignmentId);
            updateAssign.ExecuteNonQuery();
        }

        transaction.Commit();
        return new OperationResult(true, $"Đã chấm công vào {shiftName} lúc {checkInText}.");
    }

    public OperationResult CheckOut(int employeeId, int assignmentId, DateTime timestamp)
    {
        string checkOutText = timestamp.ToString("HH:mm", CultureInfo.InvariantCulture);

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();

        using SqliteCommand checkCmd = connection.CreateCommand();
        checkCmd.Transaction = transaction;
        checkCmd.CommandText = """
            SELECT
                s.ShiftName,
                s.StartTime,
                s.EndTime,
                att.Id,
                att.ActualCheckIn,
                att.ActualCheckOut
            FROM ShiftAssignments sa
            INNER JOIN Shifts s ON s.Id = sa.ShiftId
            LEFT JOIN Attendances att ON att.AssignmentId = sa.Id
            WHERE sa.Id = $assignmentId
              AND sa.EmployeeId = $employeeId
            LIMIT 1;
            """;
        checkCmd.Parameters.AddWithValue("$assignmentId", assignmentId);
        checkCmd.Parameters.AddWithValue("$employeeId", employeeId);

        using SqliteDataReader reader = checkCmd.ExecuteReader();
        if (!reader.Read())
        {
            return new OperationResult(false, "Không tìm thấy ca làm được phân công.");
        }

        string shiftName = reader.GetString(0);
        string scheduledStartText = reader.GetString(1);
        string scheduledEndText = reader.GetString(2);
        long? attendanceId = reader.IsDBNull(3) ? null : reader.GetInt64(3);
        string? actualCheckInText = reader.IsDBNull(4) ? null : reader.GetString(4);
        string? actualCheckOutText = reader.IsDBNull(5) ? null : reader.GetString(5);
        reader.Close();

        if (attendanceId is null || string.IsNullOrWhiteSpace(actualCheckInText))
        {
            return new OperationResult(false, "Bạn cần chấm công vào trước khi chấm công ra.");
        }

        if (!string.IsNullOrWhiteSpace(actualCheckOutText))
        {
            return new OperationResult(false, "Ca làm này đã được chấm công ra trước đó.");
        }

        (double workedHours, string finalStatus) = FormatHelper.EvaluateCheckOut(
            scheduledStartText,
            scheduledEndText,
            actualCheckInText,
            checkOutText);

        string updatedAt = DateTime.UtcNow.ToString("O");

        using (SqliteCommand updateAtt = connection.CreateCommand())
        {
            updateAtt.Transaction = transaction;
            updateAtt.CommandText = """
                UPDATE Attendances
                SET ActualCheckOut = $checkOut,
                    WorkedHours = $workedHours,
                    Status = $status,
                    UpdatedAt = $updatedAt
                WHERE Id = $attendanceId;
                """;
            updateAtt.Parameters.AddWithValue("$checkOut", checkOutText);
            updateAtt.Parameters.AddWithValue("$workedHours", workedHours);
            updateAtt.Parameters.AddWithValue("$status", finalStatus);
            updateAtt.Parameters.AddWithValue("$updatedAt", updatedAt);
            updateAtt.Parameters.AddWithValue("$attendanceId", attendanceId.Value);
            updateAtt.ExecuteNonQuery();
        }

        using (SqliteCommand updateAssign = connection.CreateCommand())
        {
            updateAssign.Transaction = transaction;
            updateAssign.CommandText = "UPDATE ShiftAssignments SET Status = $status WHERE Id = $assignmentId;";
            updateAssign.Parameters.AddWithValue("$status", finalStatus);
            updateAssign.Parameters.AddWithValue("$assignmentId", assignmentId);
            updateAssign.ExecuteNonQuery();
        }

        transaction.Commit();
        return new OperationResult(true, $"Đã chấm công ra {shiftName} lúc {checkOutText} ({finalStatus}).");
    }

    public EmployeeScheduleSummary GetSchedule(
        int employeeId,
        DateTime fromDate,
        DateTime toDate,
        string? shiftNameFilter)
    {
        var items = new List<EmployeeScheduleItem>();
        double totalScheduledHours = 0;

        string fromIso = fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string toIso = toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        bool filterByShift = !string.IsNullOrWhiteSpace(shiftNameFilter) && shiftNameFilter != "Tất cả ca làm";

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT
                sa.WorkDate,
                s.ShiftName,
                s.StartTime,
                s.EndTime,
                e.Position,
                COALESCE(att.Status, sa.Status) AS EffectiveStatus
            FROM ShiftAssignments sa
            INNER JOIN Shifts s ON s.Id = sa.ShiftId
            INNER JOIN Employees e ON e.Id = sa.EmployeeId
            LEFT JOIN Attendances att ON att.AssignmentId = sa.Id
            WHERE sa.EmployeeId = $employeeId
              AND sa.WorkDate BETWEEN $fromDate AND $toDate
              AND ($filterShift = 0 OR s.ShiftName = $shiftName)
            ORDER BY sa.WorkDate, s.StartTime, sa.Id;
            """;
        cmd.Parameters.AddWithValue("$employeeId", employeeId);
        cmd.Parameters.AddWithValue("$fromDate", fromIso);
        cmd.Parameters.AddWithValue("$toDate", toIso);
        cmd.Parameters.AddWithValue("$filterShift", filterByShift ? 1 : 0);
        cmd.Parameters.AddWithValue("$shiftName", shiftNameFilter ?? string.Empty);

        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string workDateIso = reader.GetString(0);
            DateTime? parsedDate = FormatHelper.ParseIsoDate(workDateIso);
            string workDateText = parsedDate?.ToString("dd/MM/yyyy") ?? workDateIso;
            string dayOfWeek = parsedDate.HasValue ? FormatHelper.GetVietnameseDayOfWeek(parsedDate.Value.DayOfWeek) : string.Empty;
            string shiftName = reader.GetString(1);
            string startTime = reader.GetString(2);
            string endTime = reader.GetString(3);
            string position = reader.GetString(4);
            string status = reader.GetString(5);

            totalScheduledHours += FormatHelper.CalculateScheduledHours(startTime, endTime);

            items.Add(new EmployeeScheduleItem(
                WorkDate: workDateText,
                DayOfWeek: dayOfWeek,
                ShiftName: shiftName,
                StartTime: startTime,
                EndTime: endTime,
                Position: string.IsNullOrWhiteSpace(position) ? "--" : position,
                Status: status));
        }

        return new EmployeeScheduleSummary(items, items.Count, Math.Round(totalScheduledHours, 2));
    }

    public EmployeeAttendanceSummary GetAttendanceHistory(
        int employeeId,
        DateTime fromDate,
        DateTime toDate,
        string? statusFilter)
    {
        var items = new List<EmployeeAttendanceItem>();
        int completedShifts = 0;
        double totalWorkedHours = 0;
        int lateCount = 0;
        int earlyLeaveCount = 0;
        int absentCount = 0;

        string fromIso = fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string toIso = toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        bool filterByStatus = !string.IsNullOrWhiteSpace(statusFilter) && statusFilter != "Tất cả trạng thái";

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT
                sa.WorkDate,
                s.ShiftName,
                s.StartTime,
                s.EndTime,
                att.ActualCheckIn,
                att.ActualCheckOut,
                COALESCE(att.WorkedHours, 0) AS WorkedHours,
                COALESCE(att.Status, sa.Status) AS EffectiveStatus
            FROM ShiftAssignments sa
            INNER JOIN Shifts s ON s.Id = sa.ShiftId
            LEFT JOIN Attendances att ON att.AssignmentId = sa.Id
            WHERE sa.EmployeeId = $employeeId
              AND sa.WorkDate BETWEEN $fromDate AND $toDate
              AND ($filterStatus = 0 OR COALESCE(att.Status, sa.Status) = $status)
            ORDER BY sa.WorkDate DESC, s.StartTime DESC, sa.Id DESC;
            """;
        cmd.Parameters.AddWithValue("$employeeId", employeeId);
        cmd.Parameters.AddWithValue("$fromDate", fromIso);
        cmd.Parameters.AddWithValue("$toDate", toIso);
        cmd.Parameters.AddWithValue("$filterStatus", filterByStatus ? 1 : 0);
        cmd.Parameters.AddWithValue("$status", statusFilter ?? string.Empty);

        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string workDateText = FormatHelper.FormatDate(reader.GetString(0));
            string shiftName = reader.GetString(1);
            string scheduledStart = reader.GetString(2);
            string scheduledEnd = reader.GetString(3);
            string actualIn = reader.IsDBNull(4) || string.IsNullOrWhiteSpace(reader.GetString(4)) ? "--:--" : reader.GetString(4);
            string actualOut = reader.IsDBNull(5) || string.IsNullOrWhiteSpace(reader.GetString(5)) ? "--:--" : reader.GetString(5);
            double workedHours = reader.GetDouble(6);
            string status = reader.GetString(7);

            bool hasCompleted = actualIn != "--:--" && actualOut != "--:--";
            if (hasCompleted)
            {
                completedShifts++;
            }

            totalWorkedHours += workedHours;
            switch (status)
            {
                case "Đi muộn":
                    lateCount++;
                    break;
                case "Về sớm":
                    earlyLeaveCount++;
                    break;
                case "Vắng mặt":
                    absentCount++;
                    break;
            }

            string hoursText = status == "Đang làm việc"
                ? "Đang làm"
                : FormatHelper.FormatHours(workedHours);

            items.Add(new EmployeeAttendanceItem(
                WorkDate: workDateText,
                ShiftName: shiftName,
                ScheduledStart: scheduledStart,
                ScheduledEnd: scheduledEnd,
                ActualCheckIn: actualIn,
                ActualCheckOut: actualOut,
                TotalHours: hoursText,
                Status: status));
        }

        return new EmployeeAttendanceSummary(
            Items: items,
            CompletedShifts: completedShifts,
            TotalWorkedHours: Math.Round(totalWorkedHours, 2),
            LateCount: lateCount,
            EarlyLeaveCount: earlyLeaveCount,
            AbsentCount: absentCount);
    }

    public EmployeePayrollSummary GetMonthlyPayroll(int employeeId, int month, int year)
    {
        var items = new List<EmployeePayrollItem>();
        string monthPrefix = $"{year:D4}-{month:D2}-%";

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();

        double employeeHourlyRate = 0;
        using (SqliteCommand rateCmd = connection.CreateCommand())
        {
            rateCmd.CommandText = "SELECT HourlyRate FROM Employees WHERE Id = $employeeId LIMIT 1;";
            rateCmd.Parameters.AddWithValue("$employeeId", employeeId);
            object? result = rateCmd.ExecuteScalar();
            if (result is not null && result != DBNull.Value)
            {
                employeeHourlyRate = Convert.ToDouble(result, CultureInfo.InvariantCulture);
            }
        }

        double? savedRate = null;
        string? savedPaymentStatus = null;
        using (SqliteCommand payrollCmd = connection.CreateCommand())
        {
            payrollCmd.CommandText = """
                SELECT HourlyRate, PaymentStatus
                FROM Payrolls
                WHERE EmployeeId = $employeeId
                  AND Month = $month
                  AND Year = $year
                LIMIT 1;
                """;
            payrollCmd.Parameters.AddWithValue("$employeeId", employeeId);
            payrollCmd.Parameters.AddWithValue("$month", month);
            payrollCmd.Parameters.AddWithValue("$year", year);

            using SqliteDataReader prReader = payrollCmd.ExecuteReader();
            if (prReader.Read())
            {
                double rate = prReader.GetDouble(0);
                if (rate > 0)
                {
                    savedRate = rate;
                }
                savedPaymentStatus = prReader.GetString(1);
            }
        }

        double appliedRate = savedRate ?? employeeHourlyRate;
        double totalHours = 0;
        double totalAmount = 0;

        using (SqliteCommand shiftsCmd = connection.CreateCommand())
        {
            shiftsCmd.CommandText = """
                SELECT
                    sa.WorkDate,
                    s.ShiftName,
                    att.ActualCheckIn,
                    att.ActualCheckOut,
                    att.WorkedHours
                FROM ShiftAssignments sa
                INNER JOIN Shifts s ON s.Id = sa.ShiftId
                INNER JOIN Attendances att ON att.AssignmentId = sa.Id
                WHERE sa.EmployeeId = $employeeId
                  AND sa.WorkDate LIKE $monthPrefix
                  AND att.ActualCheckIn IS NOT NULL
                  AND att.ActualCheckOut IS NOT NULL
                ORDER BY sa.WorkDate, s.StartTime, sa.Id;
                """;
            shiftsCmd.Parameters.AddWithValue("$employeeId", employeeId);
            shiftsCmd.Parameters.AddWithValue("$monthPrefix", monthPrefix);

            using SqliteDataReader reader = shiftsCmd.ExecuteReader();
            while (reader.Read())
            {
                string workDateText = FormatHelper.FormatDate(reader.GetString(0));
                string shiftName = reader.GetString(1);
                string actualIn = reader.GetString(2);
                string actualOut = reader.GetString(3);
                double workHours = reader.GetDouble(4);
                double amount = Math.Round(workHours * appliedRate, 0);

                totalHours += workHours;
                totalAmount += amount;

                items.Add(new EmployeePayrollItem(
                    WorkDate: workDateText,
                    ShiftName: shiftName,
                    ActualCheckIn: actualIn,
                    ActualCheckOut: actualOut,
                    WorkHours: FormatHelper.FormatHours(workHours),
                    HourlyRate: FormatHelper.FormatCurrency(appliedRate),
                    Amount: FormatHelper.FormatCurrency(amount)));
            }
        }

        string paymentStatus = savedPaymentStatus
            ?? (items.Count > 0 ? "Chưa thanh toán" : "Chưa có dữ liệu");
        bool isPaid = paymentStatus == "Đã thanh toán";

        return new EmployeePayrollSummary(
            Items: items,
            AppliedHourlyRate: appliedRate,
            CompletedShifts: items.Count,
            TotalHours: Math.Round(totalHours, 2),
            TotalAmount: Math.Round(totalAmount, 0),
            PaymentStatus: paymentStatus,
            IsPaid: isPaid);
    }

    private static void EnsureEmployeeRecord(SqliteConnection connection, int accountId)
    {
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT OR IGNORE INTO Employees (AccountId, EmployeeCode, FullName, Position, HourlyRate, WorkStatus)
            SELECT Id, AccountCode, FullName, '', 0, 'Đang làm việc'
            FROM Accounts
            WHERE Id = $accountId;
            """;
        cmd.Parameters.AddWithValue("$accountId", accountId);
        cmd.ExecuteNonQuery();
    }
}
