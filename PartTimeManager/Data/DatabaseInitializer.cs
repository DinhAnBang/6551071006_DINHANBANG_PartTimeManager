using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using PartTimeManager.Models;
using PartTimeManager.Services;

namespace PartTimeManager.Data;

public static class DatabaseInitializer
{
    public static string DatabasePath => Path.Combine(AppContext.BaseDirectory, "PartTimeManager.db");

    public static string ConnectionString => new SqliteConnectionStringBuilder
    {
        DataSource = DatabasePath,
        ForeignKeys = true
    }.ToString();

    public static SqliteConnection CreateConnection()
    {
        var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        return connection;
    }

    public static void Initialize()
    {
        using SqliteConnection connection = CreateConnection();

        using (SqliteCommand createCmd = connection.CreateCommand())
        {
            createCmd.CommandText = """
                CREATE TABLE IF NOT EXISTS Accounts (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    AccountCode TEXT NOT NULL UNIQUE,
                    Username TEXT NOT NULL UNIQUE COLLATE NOCASE,
                    PasswordHash TEXT NOT NULL,
                    Role TEXT NOT NULL CHECK (Role IN ('Admin', 'Employee')),
                    FullName TEXT NOT NULL,
                    Gender TEXT,
                    DateOfBirth TEXT,
                    Phone TEXT,
                    Email TEXT,
                    Address TEXT,
                    IsActive INTEGER NOT NULL DEFAULT 1,
                    CreatedAt TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS Employees (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    AccountId INTEGER NOT NULL UNIQUE,
                    EmployeeCode TEXT NOT NULL UNIQUE,
                    FullName TEXT NOT NULL,
                    Gender TEXT,
                    DateOfBirth TEXT,
                    Phone TEXT,
                    Email TEXT,
                    Address TEXT,
                    Position TEXT NOT NULL DEFAULT '',
                    HourlyRate REAL NOT NULL DEFAULT 0,
                    StartDate TEXT,
                    WorkStatus TEXT NOT NULL DEFAULT 'Đang làm việc',
                    FOREIGN KEY (AccountId) REFERENCES Accounts(Id) ON DELETE CASCADE
                );

                CREATE TABLE IF NOT EXISTS Shifts (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    ShiftCode TEXT NOT NULL UNIQUE,
                    ShiftName TEXT NOT NULL,
                    StartTime TEXT NOT NULL,
                    EndTime TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS ShiftAssignments (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    AssignmentCode TEXT NOT NULL UNIQUE,
                    WorkDate TEXT NOT NULL,
                    EmployeeId INTEGER NOT NULL,
                    ShiftId INTEGER NOT NULL,
                    Status TEXT NOT NULL DEFAULT 'Chưa vào ca',
                    FOREIGN KEY (EmployeeId) REFERENCES Employees(Id) ON DELETE CASCADE,
                    FOREIGN KEY (ShiftId) REFERENCES Shifts(Id) ON DELETE RESTRICT,
                    UNIQUE (WorkDate, EmployeeId, ShiftId)
                );

                CREATE TABLE IF NOT EXISTS Attendances (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    AttendanceCode TEXT NOT NULL UNIQUE,
                    AssignmentId INTEGER NOT NULL UNIQUE,
                    ActualCheckIn TEXT,
                    ActualCheckOut TEXT,
                    WorkedHours REAL NOT NULL DEFAULT 0,
                    Status TEXT NOT NULL DEFAULT 'Chưa vào ca',
                    AdjustReason TEXT,
                    UpdatedAt TEXT NOT NULL,
                    FOREIGN KEY (AssignmentId) REFERENCES ShiftAssignments(Id) ON DELETE CASCADE
                );

                CREATE TABLE IF NOT EXISTS Payrolls (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    EmployeeId INTEGER NOT NULL,
                    Month INTEGER NOT NULL CHECK (Month BETWEEN 1 AND 12),
                    Year INTEGER NOT NULL,
                    TotalShifts INTEGER NOT NULL DEFAULT 0,
                    TotalHours REAL NOT NULL DEFAULT 0,
                    HourlyRate REAL NOT NULL DEFAULT 0,
                    TotalAmount REAL NOT NULL DEFAULT 0,
                    PaymentStatus TEXT NOT NULL DEFAULT 'Chưa thanh toán',
                    PaidAt TEXT,
                    UpdatedAt TEXT NOT NULL,
                    FOREIGN KEY (EmployeeId) REFERENCES Employees(Id) ON DELETE CASCADE,
                    UNIQUE (EmployeeId, Month, Year)
                );

                CREATE TABLE IF NOT EXISTS DemoSeedMarkers (
                    Marker TEXT PRIMARY KEY,
                    CreatedAt TEXT NOT NULL
                );
                """;
            createCmd.ExecuteNonQuery();
        }

        EnsureAccountProfileColumns(connection);
        SeedDefaultAccounts(connection);
        SeedDemoAccounts(connection);
        EnsureEmployeeRecordsForAccounts(connection);
        SeedDemoEmployeeProfiles(connection);
        SeedDemoShifts(connection);
        MigrateDemoAssignmentCodes(connection);
        MigrateAttendanceCodes(connection);
        SeedDemoAssignments(connection);
        SeedDemoPayrolls(connection);
    }

    private static void EnsureAccountProfileColumns(SqliteConnection connection)
    {
        var existingColumns = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (SqliteCommand infoCmd = connection.CreateCommand())
        {
            infoCmd.CommandText = "PRAGMA table_info(Accounts);";
            using SqliteDataReader reader = infoCmd.ExecuteReader();
            while (reader.Read())
            {
                existingColumns.Add(reader.GetString(1));
            }
        }

        foreach (string column in new[] { "Gender", "DateOfBirth", "Phone", "Email", "Address" })
        {
            if (!existingColumns.Contains(column))
            {
                using SqliteCommand alterCmd = connection.CreateCommand();
                alterCmd.CommandText = $"ALTER TABLE Accounts ADD COLUMN {column} TEXT;";
                alterCmd.ExecuteNonQuery();
            }
        }
    }

    private static void SeedDefaultAccounts(SqliteConnection connection)
    {
        using SqliteCommand countCmd = connection.CreateCommand();
        countCmd.CommandText = "SELECT COUNT(*) FROM Accounts;";
        long existingCount = (long)(countCmd.ExecuteScalar() ?? 0L);

        if (existingCount > 0)
        {
            return;
        }

        string createdAt = DateTime.UtcNow.ToString("O");
        (string Code, string Username, string Password, string Role, string FullName)[] accounts =
        [
            ("AD001", "admin", "admin123", UserRoles.Admin, "Quản trị viên"),
            ("NV001", "employee", "employee123", UserRoles.Employee, "Nhân viên")
        ];

        using SqliteTransaction transaction = connection.BeginTransaction();
        foreach (var acc in accounts)
        {
            using SqliteCommand insertCmd = connection.CreateCommand();
            insertCmd.Transaction = transaction;
            insertCmd.CommandText = """
                INSERT INTO Accounts (AccountCode, Username, PasswordHash, Role, FullName, IsActive, CreatedAt)
                VALUES ($code, $username, $passwordHash, $role, $fullName, 1, $createdAt);
                """;
            insertCmd.Parameters.AddWithValue("$code", acc.Code);
            insertCmd.Parameters.AddWithValue("$username", acc.Username);
            insertCmd.Parameters.AddWithValue("$passwordHash", PasswordHasher.Hash(acc.Password));
            insertCmd.Parameters.AddWithValue("$role", acc.Role);
            insertCmd.Parameters.AddWithValue("$fullName", acc.FullName);
            insertCmd.Parameters.AddWithValue("$createdAt", createdAt);
            insertCmd.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    private static void EnsureEmployeeRecordsForAccounts(SqliteConnection connection)
    {
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT OR IGNORE INTO Employees (AccountId, EmployeeCode, FullName, Position, HourlyRate, WorkStatus)
            SELECT Id, AccountCode, FullName, '', 0, 'Đang làm việc'
            FROM Accounts
            WHERE Role = 'Employee';
            """;
        cmd.ExecuteNonQuery();
    }

    private static void SeedDemoAccounts(SqliteConnection connection)
    {
        string createdAt = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        (string Code, string Username, string Password, string FullName, string Gender, string BirthDate, string Phone, string Email, string Address)[] demoAccounts =
        [
            ("NV002", "demo02", "demo123", "Trần Quốc Bảo", "Nam", "2002-04-18", "0902000002", "bao.demo@example.com", "Hải Châu, Đà Nẵng"),
            ("NV003", "demo03", "demo123", "Lê Thu Hà", "Nữ", "2003-09-06", "0902000003", "ha.demo@example.com", "Thanh Khê, Đà Nẵng"),
            ("NV004", "demo04", "demo123", "Phạm Minh Khoa", "Nam", "2001-12-21", "0902000004", "khoa.demo@example.com", "Sơn Trà, Đà Nẵng"),
            ("NV005", "demo05", "demo123", "Võ Ngọc Mai", "Nữ", "2002-07-14", "0902000005", "mai.demo@example.com", "Ngũ Hành Sơn, Đà Nẵng")
        ];

        using SqliteTransaction transaction = connection.BeginTransaction();
        foreach (var account in demoAccounts)
        {
            using SqliteCommand insertCmd = connection.CreateCommand();
            insertCmd.Transaction = transaction;
            insertCmd.CommandText = """
                INSERT OR IGNORE INTO Accounts (
                    AccountCode, Username, PasswordHash, Role, FullName, Gender,
                    DateOfBirth, Phone, Email, Address, IsActive, CreatedAt)
                VALUES (
                    $code, $username, $passwordHash, 'Employee', $fullName, $gender,
                    $birthDate, $phone, $email, $address, 1, $createdAt);
                """;
            insertCmd.Parameters.AddWithValue("$code", account.Code);
            insertCmd.Parameters.AddWithValue("$username", account.Username);
            insertCmd.Parameters.AddWithValue("$passwordHash", PasswordHasher.Hash(account.Password));
            insertCmd.Parameters.AddWithValue("$fullName", account.FullName);
            insertCmd.Parameters.AddWithValue("$gender", account.Gender);
            insertCmd.Parameters.AddWithValue("$birthDate", account.BirthDate);
            insertCmd.Parameters.AddWithValue("$phone", account.Phone);
            insertCmd.Parameters.AddWithValue("$email", account.Email);
            insertCmd.Parameters.AddWithValue("$address", account.Address);
            insertCmd.Parameters.AddWithValue("$createdAt", createdAt);
            insertCmd.ExecuteNonQuery();

            using SqliteCommand completeAccountCmd = connection.CreateCommand();
            completeAccountCmd.Transaction = transaction;
            completeAccountCmd.CommandText = """
                UPDATE Accounts
                SET Address = $address
                WHERE Username = $username AND (Address IS NULL OR Address = '');
                """;
            completeAccountCmd.Parameters.AddWithValue("$address", account.Address);
            completeAccountCmd.Parameters.AddWithValue("$username", account.Username);
            completeAccountCmd.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    private static void SeedDemoEmployeeProfiles(SqliteConnection connection)
    {
        using (SqliteCommand accountCmd = connection.CreateCommand())
        {
            accountCmd.CommandText = """
                UPDATE Accounts
                SET FullName = 'Nguyễn Minh Anh', Gender = 'Nữ', DateOfBirth = '2002-05-12',
                    Phone = '0902000001', Email = 'minhanh.demo@example.com',
                    Address = 'Hải Châu, Đà Nẵng'
                WHERE Username = 'employee' AND FullName = 'Nhân viên';
                """;
            accountCmd.ExecuteNonQuery();
        }

        using (SqliteCommand employeeCmd = connection.CreateCommand())
        {
            employeeCmd.CommandText = """
                UPDATE Employees
                SET FullName = 'Nguyễn Minh Anh', Gender = 'Nữ', DateOfBirth = '2002-05-12',
                    Phone = '0902000001', Email = 'minhanh.demo@example.com',
                    Address = 'Hải Châu, Đà Nẵng', Position = 'Thu ngân',
                    HourlyRate = 35000, StartDate = '2026-09-01'
                WHERE EmployeeCode = 'NV001' AND FullName = 'Nhân viên';
                """;
            employeeCmd.ExecuteNonQuery();
        }

        (string Code, string Username, string Position, double HourlyRate, string StartDate)[] employeeProfiles =
        [
            ("NV002", "demo02", "Phục vụ", 32000, "2026-09-08"),
            ("NV003", "demo03", "Thu ngân", 35000, "2026-09-15"),
            ("NV004", "demo04", "Pha chế", 38000, "2026-10-01"),
            ("NV005", "demo05", "Phục vụ", 32000, "2026-10-12")
        ];

        foreach (var profile in employeeProfiles)
        {
            using SqliteCommand employeeCmd = connection.CreateCommand();
            employeeCmd.CommandText = """
                INSERT OR IGNORE INTO Employees (
                    AccountId, EmployeeCode, FullName, Gender, DateOfBirth, Phone,
                    Email, Position, HourlyRate, StartDate, WorkStatus)
                SELECT Id, $code, FullName, Gender, DateOfBirth, Phone,
                       Email, $position, $hourlyRate, $startDate, 'Đang làm việc'
                FROM Accounts
                WHERE Username = $username AND Role = 'Employee';
                """;
            employeeCmd.Parameters.AddWithValue("$code", profile.Code);
            employeeCmd.Parameters.AddWithValue("$username", profile.Username);
            employeeCmd.Parameters.AddWithValue("$position", profile.Position);
            employeeCmd.Parameters.AddWithValue("$hourlyRate", profile.HourlyRate);
            employeeCmd.Parameters.AddWithValue("$startDate", profile.StartDate);
            employeeCmd.ExecuteNonQuery();

            using SqliteCommand completeProfileCmd = connection.CreateCommand();
            completeProfileCmd.CommandText = """
                UPDATE Employees
                SET Gender = COALESCE(NULLIF(Gender, ''),
                        (SELECT Gender FROM Accounts WHERE Id = Employees.AccountId)),
                    DateOfBirth = COALESCE(NULLIF(DateOfBirth, ''),
                        (SELECT DateOfBirth FROM Accounts WHERE Id = Employees.AccountId)),
                    Phone = COALESCE(NULLIF(Phone, ''),
                        (SELECT Phone FROM Accounts WHERE Id = Employees.AccountId)),
                    Email = COALESCE(NULLIF(Email, ''),
                        (SELECT Email FROM Accounts WHERE Id = Employees.AccountId)),
                    Address = COALESCE(NULLIF(Address, ''),
                        (SELECT Address FROM Accounts WHERE Id = Employees.AccountId)),
                    Position = CASE WHEN Position = '' THEN $position ELSE Position END,
                    HourlyRate = CASE WHEN HourlyRate = 0 THEN $hourlyRate ELSE HourlyRate END,
                    StartDate = COALESCE(NULLIF(StartDate, ''), $startDate)
                WHERE EmployeeCode = $code
                  AND AccountId = (SELECT Id FROM Accounts WHERE Username = $username);
                """;
            completeProfileCmd.Parameters.AddWithValue("$code", profile.Code);
            completeProfileCmd.Parameters.AddWithValue("$username", profile.Username);
            completeProfileCmd.Parameters.AddWithValue("$position", profile.Position);
            completeProfileCmd.Parameters.AddWithValue("$hourlyRate", profile.HourlyRate);
            completeProfileCmd.Parameters.AddWithValue("$startDate", profile.StartDate);
            completeProfileCmd.ExecuteNonQuery();
        }
    }

    private static void SeedDemoShifts(SqliteConnection connection)
    {
        (string Code, string Name, string Start, string End)[] shifts =
        [
            ("DEMO-S", "Ca sáng", "08:00", "12:00"),
            ("DEMO-C", "Ca chiều", "13:00", "17:00"),
            ("DEMO-T", "Ca tối", "18:00", "22:00")
        ];

        foreach (var shift in shifts)
        {
            using SqliteCommand cmd = connection.CreateCommand();
            cmd.CommandText = """
                INSERT OR IGNORE INTO Shifts (ShiftCode, ShiftName, StartTime, EndTime)
                VALUES ($code, $name, $start, $end);
                """;
            cmd.Parameters.AddWithValue("$code", shift.Code);
            cmd.Parameters.AddWithValue("$name", shift.Name);
            cmd.Parameters.AddWithValue("$start", shift.Start);
            cmd.Parameters.AddWithValue("$end", shift.End);
            cmd.ExecuteNonQuery();
        }
    }

    private static void MigrateDemoAssignmentCodes(SqliteConnection connection)
    {
        var legacyIds = new System.Collections.Generic.List<long>();
        using (SqliteCommand findCmd = connection.CreateCommand())
        {
            findCmd.CommandText = "SELECT Id FROM ShiftAssignments WHERE AssignmentCode LIKE 'DEMO-%' ORDER BY WorkDate DESC, Id;";
            using SqliteDataReader reader = findCmd.ExecuteReader();
            while (reader.Read())
            {
                legacyIds.Add(reader.GetInt64(0));
            }
        }

        foreach (long id in legacyIds)
        {
            using SqliteCommand updateCmd = connection.CreateCommand();
            updateCmd.CommandText = "UPDATE ShiftAssignments SET AssignmentCode = $code WHERE Id = $id;";
            updateCmd.Parameters.AddWithValue("$code", GenerateNextAssignmentCode(connection));
            updateCmd.Parameters.AddWithValue("$id", id);
            updateCmd.ExecuteNonQuery();
        }
    }

    private static string GenerateNextAssignmentCode(SqliteConnection connection)
    {
        int maxNumber = 0;
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT AssignmentCode FROM ShiftAssignments;";
        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string code = reader.GetString(0);
            if (code.StartsWith("PC", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(code[2..], NumberStyles.None, CultureInfo.InvariantCulture, out int number) &&
                number > maxNumber)
            {
                maxNumber = number;
            }
        }

        return $"PC{maxNumber + 1:D6}";
    }

    private static void MigrateAttendanceCodes(SqliteConnection connection)
    {
        var attendanceRows = new System.Collections.Generic.List<(long Id, string Code)>();
        using (SqliteCommand findCmd = connection.CreateCommand())
        {
            findCmd.CommandText = """
                SELECT att.Id, att.AttendanceCode
                FROM Attendances att
                INNER JOIN ShiftAssignments sa ON sa.Id = att.AssignmentId
                ORDER BY sa.WorkDate DESC, att.Id;
                """;
            using SqliteDataReader reader = findCmd.ExecuteReader();
            while (reader.Read())
            {
                attendanceRows.Add((reader.GetInt64(0), reader.GetString(1)));
            }
        }

        bool needsMigration = attendanceRows.Any(row =>
            row.Code.Length != 8 ||
            !row.Code.StartsWith("CC", StringComparison.Ordinal) ||
            !int.TryParse(row.Code[2..], NumberStyles.None, CultureInfo.InvariantCulture, out _));
        if (!needsMigration)
        {
            return;
        }

        using SqliteTransaction transaction = connection.BeginTransaction();
        foreach (var row in attendanceRows)
        {
            using SqliteCommand temporaryCmd = connection.CreateCommand();
            temporaryCmd.Transaction = transaction;
            temporaryCmd.CommandText = "UPDATE Attendances SET AttendanceCode = $code WHERE Id = $id;";
            temporaryCmd.Parameters.AddWithValue("$code", $"__ATT_MIGRATION_{row.Id:D10}__");
            temporaryCmd.Parameters.AddWithValue("$id", row.Id);
            temporaryCmd.ExecuteNonQuery();
        }

        int sequence = 1;
        foreach (var row in attendanceRows)
        {
            using SqliteCommand updateCmd = connection.CreateCommand();
            updateCmd.Transaction = transaction;
            updateCmd.CommandText = "UPDATE Attendances SET AttendanceCode = $code WHERE Id = $id;";
            updateCmd.Parameters.AddWithValue("$code", $"CC{sequence:D6}");
            updateCmd.Parameters.AddWithValue("$id", row.Id);
            updateCmd.ExecuteNonQuery();
            sequence++;
        }

        transaction.Commit();
    }

    public static string GenerateNextAttendanceCode(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        int maxNumber = 0;
        using SqliteCommand cmd = connection.CreateCommand();
        if (transaction is not null)
        {
            cmd.Transaction = transaction;
        }
        cmd.CommandText = "SELECT AttendanceCode FROM Attendances;";
        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string code = reader.GetString(0);
            if (code.StartsWith("CC", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(code[2..], NumberStyles.None, CultureInfo.InvariantCulture, out int number) &&
                number > maxNumber)
            {
                maxNumber = number;
            }
        }

        return $"CC{maxNumber + 1:D6}";
    }

    private static void SeedDemoAssignments(SqliteConnection connection)
    {
        DateTime today = DateTime.Today;
        string[] employeeCodes = ["NV001", "NV002", "NV003", "NV004", "NV005"];
        string[] shiftCodes = ["DEMO-S", "DEMO-C", "DEMO-T"];

        bool seedHistory;
        using (SqliteCommand historyCmd = connection.CreateCommand())
        {
            historyCmd.CommandText = "SELECT COUNT(*) FROM DemoSeedMarkers WHERE Marker = 'attendance-history-v1';";
            seedHistory = Convert.ToInt64(historyCmd.ExecuteScalar(), CultureInfo.InvariantCulture) == 0;
        }

        InsertDemoAssignment(connection, "NV001", "DEMO-S", today,
            "07:56", "12:04", 4.13, "Đã hoàn thành");
        InsertDemoAssignment(connection, "NV001", "DEMO-T", today, null, null, 0, null);
        InsertDemoAssignment(connection, "NV002", "DEMO-S", today,
            "07:56", "12:04", 4.13, "Đã hoàn thành");
        InsertDemoAssignment(connection, "NV003", "DEMO-C", today,
            "13:12", "17:00", 3.8, "Đi muộn");
        InsertDemoAssignment(connection, "NV004", "DEMO-T", today,
            null, null, 0, "Vắng mặt");
        InsertDemoAssignment(connection, "NV005", "DEMO-C", today, null, null, 0, null);

        if (seedHistory)
        {
            for (int dayOffset = 1; dayOffset <= 9; dayOffset++)
            {
                DateTime workDate = today.AddDays(-dayOffset);
                for (int employeeIndex = 0; employeeIndex < employeeCodes.Length; employeeIndex++)
                {
                    string shiftCode = shiftCodes[(dayOffset + employeeIndex) % shiftCodes.Length];
                    int scenario = (dayOffset + employeeIndex) % 7;

                    if (scenario == 0)
                    {
                        InsertDemoAssignment(connection, employeeCodes[employeeIndex], shiftCode, workDate,
                            null, null, 0, "Vắng mặt");
                        continue;
                    }

                    string scheduledStart = shiftCode switch
                    {
                        "DEMO-S" => "08:00",
                        "DEMO-C" => "13:00",
                        _ => "18:00"
                    };
                    string scheduledEnd = shiftCode switch
                    {
                        "DEMO-S" => "12:00",
                        "DEMO-C" => "17:00",
                        _ => "22:00"
                    };

                    TimeSpan start = TimeSpan.ParseExact(scheduledStart, "hh\\:mm", CultureInfo.InvariantCulture);
                    TimeSpan end = TimeSpan.ParseExact(scheduledEnd, "hh\\:mm", CultureInfo.InvariantCulture);
                    string actualIn;
                    string actualOut;
                    string status;
                    if (scenario == 1)
                    {
                        actualIn = (start + TimeSpan.FromMinutes(12)).ToString(@"hh\:mm", CultureInfo.InvariantCulture);
                        actualOut = scheduledEnd;
                        status = "Đi muộn";
                    }
                    else if (scenario == 2)
                    {
                        actualIn = scheduledStart;
                        actualOut = (end - TimeSpan.FromMinutes(20)).ToString(@"hh\:mm", CultureInfo.InvariantCulture);
                        status = "Về sớm";
                    }
                    else
                    {
                        actualIn = (start - TimeSpan.FromMinutes(5)).ToString(@"hh\:mm", CultureInfo.InvariantCulture);
                        actualOut = (end + TimeSpan.FromMinutes(5)).ToString(@"hh\:mm", CultureInfo.InvariantCulture);
                        status = "Đã hoàn thành";
                    }

                    double hours = (TimeSpan.ParseExact(actualOut, "hh\\:mm", CultureInfo.InvariantCulture) -
                                    TimeSpan.ParseExact(actualIn, "hh\\:mm", CultureInfo.InvariantCulture)).TotalHours;
                    InsertDemoAssignment(connection, employeeCodes[employeeIndex], shiftCode, workDate,
                        actualIn, actualOut, Math.Round(hours, 2), status);
                }
            }

            using SqliteCommand markerCmd = connection.CreateCommand();
            markerCmd.CommandText = "INSERT OR IGNORE INTO DemoSeedMarkers (Marker, CreatedAt) VALUES ('attendance-history-v1', $createdAt);";
            markerCmd.Parameters.AddWithValue("$createdAt", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            markerCmd.ExecuteNonQuery();
        }

    }

    private static void InsertDemoAssignment(
        SqliteConnection connection,
        string employeeCode,
        string shiftCode,
        DateTime workDate,
        string? actualCheckIn,
        string? actualCheckOut,
        double workedHours,
        string? attendanceStatus)
    {
        string dateText = workDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string status = attendanceStatus ?? "Chưa vào ca";
        long? assignmentId = FindDemoAssignmentId(connection, employeeCode, shiftCode, dateText);

        if (assignmentId is null)
        {
            using SqliteCommand assignmentCmd = connection.CreateCommand();
            assignmentCmd.CommandText = """
                INSERT OR IGNORE INTO ShiftAssignments (AssignmentCode, WorkDate, EmployeeId, ShiftId, Status)
                SELECT $assignmentCode, $workDate, e.Id, s.Id, $status
                FROM Employees e
                INNER JOIN Shifts s ON s.ShiftCode = $shiftCode
                WHERE e.EmployeeCode = $employeeCode;
                """;
            assignmentCmd.Parameters.AddWithValue("$assignmentCode", GenerateNextAssignmentCode(connection));
            assignmentCmd.Parameters.AddWithValue("$workDate", dateText);
            assignmentCmd.Parameters.AddWithValue("$status", status);
            assignmentCmd.Parameters.AddWithValue("$shiftCode", shiftCode);
            assignmentCmd.Parameters.AddWithValue("$employeeCode", employeeCode);
            assignmentCmd.ExecuteNonQuery();
            assignmentId = FindDemoAssignmentId(connection, employeeCode, shiftCode, dateText);
        }

        if (assignmentId is null || attendanceStatus is null)
        {
            return;
        }

        using (SqliteCommand existingAttendanceCmd = connection.CreateCommand())
        {
            existingAttendanceCmd.CommandText = "SELECT COUNT(*) FROM Attendances WHERE AssignmentId = $assignmentId;";
            existingAttendanceCmd.Parameters.AddWithValue("$assignmentId", assignmentId.Value);
            if (Convert.ToInt64(existingAttendanceCmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0)
            {
                return;
            }
        }

        using SqliteCommand attendanceCmd = connection.CreateCommand();
        attendanceCmd.CommandText = """
            INSERT INTO Attendances (
                AttendanceCode, AssignmentId, ActualCheckIn, ActualCheckOut,
                WorkedHours, Status, UpdatedAt)
            VALUES ($attendanceCode, $assignmentId, $actualCheckIn, $actualCheckOut,
                    $workedHours, $status, $updatedAt);
            """;
        attendanceCmd.Parameters.AddWithValue("$attendanceCode", GenerateNextAttendanceCode(connection));
        attendanceCmd.Parameters.AddWithValue("$assignmentId", assignmentId.Value);
        attendanceCmd.Parameters.AddWithValue("$actualCheckIn", (object?)actualCheckIn ?? DBNull.Value);
        attendanceCmd.Parameters.AddWithValue("$actualCheckOut", (object?)actualCheckOut ?? DBNull.Value);
        attendanceCmd.Parameters.AddWithValue("$workedHours", workedHours);
        attendanceCmd.Parameters.AddWithValue("$status", attendanceStatus);
        attendanceCmd.Parameters.AddWithValue("$updatedAt", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        attendanceCmd.ExecuteNonQuery();
    }

    private static long? FindDemoAssignmentId(
        SqliteConnection connection,
        string employeeCode,
        string shiftCode,
        string workDate)
    {
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT sa.Id
            FROM ShiftAssignments sa
            INNER JOIN Employees e ON e.Id = sa.EmployeeId
            INNER JOIN Shifts s ON s.Id = sa.ShiftId
            WHERE sa.WorkDate = $workDate
              AND e.EmployeeCode = $employeeCode
              AND s.ShiftCode = $shiftCode
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$workDate", workDate);
        cmd.Parameters.AddWithValue("$employeeCode", employeeCode);
        cmd.Parameters.AddWithValue("$shiftCode", shiftCode);
        object? result = cmd.ExecuteScalar();
        return result is null || result == DBNull.Value
            ? null
            : Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    private static void SeedDemoPayrolls(SqliteConnection connection)
    {
        int month = DateTime.Today.Month;
        int year = DateTime.Today.Year;
        string monthPrefix = $"{year:D4}-{month:D2}-%";
        string updatedAt = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);

        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT OR IGNORE INTO Payrolls (
                EmployeeId, Month, Year, TotalShifts, TotalHours, HourlyRate,
                TotalAmount, PaymentStatus, PaidAt, UpdatedAt)
            SELECT
                e.Id,
                $month,
                $year,
                COUNT(att.Id),
                ROUND(SUM(att.WorkedHours), 2),
                e.HourlyRate,
                ROUND(SUM(att.WorkedHours * e.HourlyRate), 0),
                CASE WHEN e.EmployeeCode = 'NV002' THEN 'Đã thanh toán' ELSE 'Chưa thanh toán' END,
                CASE WHEN e.EmployeeCode = 'NV002' THEN $updatedAt ELSE NULL END,
                $updatedAt
            FROM Employees e
            INNER JOIN ShiftAssignments sa ON sa.EmployeeId = e.Id
            INNER JOIN Attendances att ON att.AssignmentId = sa.Id
            WHERE sa.WorkDate LIKE $monthPrefix
              AND att.ActualCheckIn IS NOT NULL
              AND att.ActualCheckOut IS NOT NULL
            GROUP BY e.Id, e.EmployeeCode, e.HourlyRate;
            """;
        cmd.Parameters.AddWithValue("$month", month);
        cmd.Parameters.AddWithValue("$year", year);
        cmd.Parameters.AddWithValue("$monthPrefix", monthPrefix);
        cmd.Parameters.AddWithValue("$updatedAt", updatedAt);
        cmd.ExecuteNonQuery();
    }
}
