using System;

namespace PartTimeManager.Models;

public static class UserRoles
{
    public const string Admin = "Admin";
    public const string Employee = "Employee";
}

public sealed record UserAccount(
    int Id,
    string AccountCode,
    string Username,
    string Role,
    string FullName,
    bool IsActive)
{
    public string RoleDisplayName => Role switch
    {
        UserRoles.Admin => "Quản lý",
        UserRoles.Employee => "Nhân viên",
        _ => Role
    };

    public string Initials
    {
        get
        {
            if (string.IsNullOrWhiteSpace(FullName))
            {
                return AccountCode.Length >= 2 ? AccountCode[..2].ToUpperInvariant() : "PT";
            }

            string[] parts = FullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1)
            {
                return parts[0].Length >= 2
                    ? parts[0][..2].ToUpperInvariant()
                    : parts[0].ToUpperInvariant();
            }

            char first = char.ToUpperInvariant(parts[^2][0]);
            char second = char.ToUpperInvariant(parts[^1][0]);
            return string.Concat(first, second);
        }
    }
}
