using System;
using System.Globalization;
using System.Linq;

namespace LimitTesting;

static class Format
{
    public static string Percent(double value) =>
        $"{Math.Round(value, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture)}%";

    public static string Remaining(double utilization) =>
        $"{Math.Round(Math.Max(0, 100 - utilization), MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture)}% left";

    public static string Countdown(DateTimeOffset to, DateTimeOffset now)
    {
        var seconds = Math.Max(0, (int)(to - now).TotalSeconds);
        var days = seconds / 86_400;
        var hours = seconds % 86_400 / 3_600;
        var minutes = seconds % 3_600 / 60;
        if (days > 0) return $"{days}d {hours}h";
        if (hours > 0) return $"{hours}h {minutes}m";
        return $"{Math.Max(minutes, 1)}m";
    }

    public static string ResetText(DateTimeOffset date, DateTimeOffset now)
    {
        var interval = date - now;
        if (interval <= TimeSpan.Zero) return "Resetting now";
        if (interval < TimeSpan.FromDays(1)) return $"Resets in {Countdown(date, now)}";
        return $"Resets {WeekdayTime(date)}";
    }

    public static string WeekdayTime(DateTimeOffset date)
    {
        var local = date.ToLocalTime();
        return $"{local.ToString("ddd", CultureInfo.CurrentCulture)} {local.ToString("t", CultureInfo.CurrentCulture)}";
    }

    public static string MonthDay(DateTimeOffset date) =>
        date.ToLocalTime().ToString("MMM d", CultureInfo.CurrentCulture);

    public static int DaysRemaining(DateTimeOffset date, DateTimeOffset now) =>
        Math.Max(0, (date.ToLocalTime().Date - now.ToLocalTime().Date).Days);

    public static string Relative(DateTimeOffset date, DateTimeOffset now)
    {
        var seconds = Math.Max(0, (int)(now - date).TotalSeconds);
        if (seconds < 60) return "Updated just now";
        if (seconds < 3_600) return $"Updated {seconds / 60} min ago";
        return $"Updated {seconds / 3_600} hr ago";
    }

    public static string Words(string raw)
    {
        var parts = raw.Replace('_', ' ').Replace('-', ' ')
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => char.ToUpperInvariant(word[0]) + word[1..]);
        return string.Join(' ', parts);
    }

    public static string Number(double value) =>
        value.ToString("0.##", CultureInfo.CurrentCulture);
}
