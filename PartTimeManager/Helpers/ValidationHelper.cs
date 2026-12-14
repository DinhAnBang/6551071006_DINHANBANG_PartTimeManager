using System;
using System.Net.Mail;
using System.Text.RegularExpressions;
using PartTimeManager.Models;

namespace PartTimeManager.Helpers;

public static partial class ValidationHelper
{
    [GeneratedRegex(@"^[\d\s\+\-\.]{8,15}$")]
    private static partial Regex PhonePattern();

    public static OperationResult ValidateContactInfo(
        string fullName,
        DateTime? birthDate,
        string? phone,
        string? email,
        out string trimmedName,
        out string? trimmedPhone,
        out string? trimmedEmail)
    {
        trimmedName = fullName.Trim();
        trimmedPhone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        trimmedEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();

        if (string.IsNullOrEmpty(trimmedName))
        {
            return new OperationResult(false, "Họ và tên không được để trống.");
        }

        if (birthDate.HasValue && (birthDate.Value.Date > DateTime.Today || birthDate.Value.Year < 1940))
        {
            return new OperationResult(false, "Ngày sinh không hợp lệ.");
        }

        if (trimmedPhone is not null && !PhonePattern().IsMatch(trimmedPhone))
        {
            return new OperationResult(false, "Số điện thoại không hợp lệ (cần 8-15 chữ số).");
        }

        if (trimmedEmail is not null && !MailAddress.TryCreate(trimmedEmail, out _))
        {
            return new OperationResult(false, "Địa chỉ email không hợp lệ.");
        }

        return new OperationResult(true, string.Empty);
    }
}
