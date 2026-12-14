using System;
using System.IO;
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
                """;
            createCmd.ExecuteNonQuery();
        }

        EnsureAccountProfileColumns(connection);
        SeedDefaultAccounts(connection);
        EnsureEmployeeRecordsForAccounts(connection);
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
}
