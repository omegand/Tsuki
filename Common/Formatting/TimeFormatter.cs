using System;
using System.Globalization;

namespace Tsuki.Common.Formatting;

internal static class TimeFormatter
{
    public static string Format(TimeSpan time)
    {
        var safeTime = time < TimeSpan.Zero ? TimeSpan.Zero : time;
        return safeTime.TotalHours >= 1
            ? string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", (int)safeTime.TotalHours, safeTime.Minutes, safeTime.Seconds)
            : string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", (int)safeTime.TotalMinutes, safeTime.Seconds);
    }

    public static string FormatOptional(TimeSpan? time, string empty = "--:--")
    {
        return time is { } value && value > TimeSpan.Zero ? Format(value) : empty;
    }
}