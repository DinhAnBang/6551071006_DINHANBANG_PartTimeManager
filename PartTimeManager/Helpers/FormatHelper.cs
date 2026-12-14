using System;
using System.Globalization;

namespace PartTimeManager.Helpers;

public static class FormatHelper
{
    public static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");

    public static string FormatCurrency(double amount) =>
        $"{Math.Round(amount).ToString("N0", ViCulture)} VNĐ";

    public static string FormatHourlyRate(double hourlyRate) =>
        $"{Math.Round(hourlyRate).ToString("N0", ViCulture)} VNĐ/giờ";

    public static string FormatHours(double hours)
    {
        double rounded = Math.Round(hours, 2);
        return rounded == 0
            ? "0 giờ"
            : $"{rounded.ToString("0.#", ViCulture)} giờ";
    }

    public static string FormatDurationText(string? checkInText, string? checkOutText)
    {
        if (string.IsNullOrWhiteSpace(checkInText) || checkInText == "--:--")
        {
            return "0 giờ 00 phút";
        }

        if (string.IsNullOrWhiteSpace(checkOutText) || checkOutText == "--:--")
        {
            if (TimeSpan.TryParse(checkInText, out TimeSpan activeCheckIn))
            {
                TimeSpan now = DateTime.Now.TimeOfDay;
                TimeSpan elapsed = now >= activeCheckIn
                    ? now - activeCheckIn
                    : (TimeSpan.FromHours(24) - activeCheckIn) + now;
                return $"Đang trong ca ({(int)elapsed.TotalHours} giờ {elapsed.Minutes:00} phút)";
            }

            return "Đang trong ca...";
        }

        if (TimeSpan.TryParse(checkInText, out TimeSpan checkIn) &&
            TimeSpan.TryParse(checkOutText, out TimeSpan checkOut))
        {
            TimeSpan duration = checkOut >= checkIn
                ? checkOut - checkIn
                : (TimeSpan.FromHours(24) - checkIn) + checkOut;
            return $"{(int)duration.TotalHours} giờ {duration.Minutes:00} phút";
        }

        return "--";
    }

    public static double CalculateScheduledHours(string startTimeText, string endTimeText)
    {
        if (!TimeSpan.TryParse(startTimeText, out TimeSpan start) ||
            !TimeSpan.TryParse(endTimeText, out TimeSpan end))
        {
            return 0;
        }

        TimeSpan duration = end >= start
            ? end - start
            : (TimeSpan.FromHours(24) - start) + end;
        return Math.Round(duration.TotalHours, 2);
    }

    public static (double WorkedHours, string Status) EvaluateCheckOut(
        string scheduledStartText,
        string scheduledEndText,
        string actualCheckInText,
        string actualCheckOutText)
    {
        if (!TimeSpan.TryParse(actualCheckInText, out TimeSpan actualIn) ||
            !TimeSpan.TryParse(actualCheckOutText, out TimeSpan actualOut))
        {
            return (0, "Đã hoàn thành");
        }

        bool hasSchedule =
            TimeSpan.TryParse(scheduledStartText, out TimeSpan scheduledStart) &
            TimeSpan.TryParse(scheduledEndText, out TimeSpan scheduledEnd);

        bool isOvernight = hasSchedule && scheduledEnd < scheduledStart;
        if (isOvernight)
        {
            scheduledEnd += TimeSpan.FromHours(24);
            if (actualIn < TimeSpan.FromHours(12) && scheduledStart >= TimeSpan.FromHours(12))
            {
                actualIn += TimeSpan.FromHours(24);
            }
            if (actualOut < actualIn)
            {
                actualOut += TimeSpan.FromHours(24);
            }
        }

        TimeSpan duration = actualOut >= actualIn ? actualOut - actualIn : TimeSpan.Zero;
        double workedHours = Math.Round(duration.TotalHours, 2);

        if (!hasSchedule)
        {
            return (workedHours, "Đã hoàn thành");
        }

        string status = actualIn > scheduledStart
            ? "Đi muộn"
            : actualOut < scheduledEnd
                ? "Về sớm"
                : "Đã hoàn thành";

        return (workedHours, status);
    }

    public static string FormatDate(string? isoDate, string fallback = "--")
    {
        if (DateTime.TryParseExact(isoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime dt))
        {
            return dt.ToString("dd/MM/yyyy");
        }

        return fallback;
    }

    public static DateTime? ParseIsoDate(string? isoDate)
    {
        return DateTime.TryParseExact(isoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime dt)
            ? dt
            : null;
    }

    public static string GetVietnameseDayOfWeek(DayOfWeek dayOfWeek) => dayOfWeek switch
    {
        DayOfWeek.Monday => "Thứ Hai",
        DayOfWeek.Tuesday => "Thứ Ba",
        DayOfWeek.Wednesday => "Thứ Tư",
        DayOfWeek.Thursday => "Thứ Năm",
        DayOfWeek.Friday => "Thứ Sáu",
        DayOfWeek.Saturday => "Thứ Bảy",
        DayOfWeek.Sunday => "Chủ Nhật",
        _ => string.Empty
    };
}
