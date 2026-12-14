using Microsoft.Data.Sqlite;
using PartTimeManager.Data;
using PartTimeManager.Models;

namespace PartTimeManager.Services;

public sealed record AuthResult(bool Success, string ErrorMessage, UserAccount? Account);

public sealed class AuthService
{
    public AuthResult Login(string username, string password)
    {
        string trimmedUsername = username.Trim();
        if (string.IsNullOrEmpty(trimmedUsername) || string.IsNullOrEmpty(password))
        {
            return new AuthResult(false, "Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu.", null);
        }

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT Id, AccountCode, Username, PasswordHash, Role, FullName, IsActive
            FROM Accounts
            WHERE Username = $username
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$username", trimmedUsername);

        using SqliteDataReader reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            return new AuthResult(false, "Tên đăng nhập hoặc mật khẩu không đúng.", null);
        }

        string passwordHash = reader.GetString(3);
        if (!PasswordHasher.Verify(password, passwordHash))
        {
            return new AuthResult(false, "Tên đăng nhập hoặc mật khẩu không đúng.", null);
        }

        bool isActive = reader.GetInt32(6) == 1;
        if (!isActive)
        {
            return new AuthResult(false, "Tài khoản này hiện đang bị khóa.", null);
        }

        var account = new UserAccount(
            Id: reader.GetInt32(0),
            AccountCode: reader.GetString(1),
            Username: reader.GetString(2),
            Role: reader.GetString(4),
            FullName: reader.GetString(5),
            IsActive: isActive);

        return new AuthResult(true, string.Empty, account);
    }

    public static OperationResult ChangePassword(
        int accountId,
        string currentPassword,
        string newPassword,
        string confirmPassword)
    {
        if (string.IsNullOrEmpty(currentPassword))
        {
            return new OperationResult(false, "Vui lòng nhập mật khẩu hiện tại.");
        }

        if (string.IsNullOrEmpty(newPassword))
        {
            return new OperationResult(false, "Vui lòng nhập mật khẩu mới.");
        }

        if (newPassword.Length < 6)
        {
            return new OperationResult(false, "Mật khẩu mới phải có ít nhất 6 ký tự.");
        }

        if (newPassword != confirmPassword)
        {
            return new OperationResult(false, "Xác nhận mật khẩu mới không khớp.");
        }

        if (newPassword == currentPassword)
        {
            return new OperationResult(false, "Mật khẩu mới phải khác mật khẩu hiện tại.");
        }

        using SqliteConnection connection = DatabaseInitializer.CreateConnection();
        using SqliteCommand selectCmd = connection.CreateCommand();
        selectCmd.CommandText = "SELECT PasswordHash FROM Accounts WHERE Id = $accountId LIMIT 1;";
        selectCmd.Parameters.AddWithValue("$accountId", accountId);

        if (selectCmd.ExecuteScalar() is not string storedHash)
        {
            return new OperationResult(false, "Không tìm thấy tài khoản.");
        }

        if (!PasswordHasher.Verify(currentPassword, storedHash))
        {
            return new OperationResult(false, "Mật khẩu hiện tại không đúng.");
        }

        using SqliteCommand updateCmd = connection.CreateCommand();
        updateCmd.CommandText = "UPDATE Accounts SET PasswordHash = $passwordHash WHERE Id = $accountId;";
        updateCmd.Parameters.AddWithValue("$passwordHash", PasswordHasher.Hash(newPassword));
        updateCmd.Parameters.AddWithValue("$accountId", accountId);
        updateCmd.ExecuteNonQuery();

        return new OperationResult(true, "Đổi mật khẩu thành công.");
    }
}
