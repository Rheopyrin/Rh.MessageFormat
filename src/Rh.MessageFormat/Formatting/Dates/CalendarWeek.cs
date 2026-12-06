using System;

namespace Rh.MessageFormat.Formatting.Dates;

/// <summary>
/// Weeks as ICU counts them for a locale: week 1 of a year is the first week, starting on the locale's first
/// day, that has at least minDays days of the year. The days before it are in the last week of the year before;
/// the days of the last week that are in week 1 of the next year belong to that year (ICU "w" and "Y").
/// </summary>
internal static class CalendarWeek
{
    private const int DaysPerWeek = 7;

    /// <summary>
    /// The week of year (1–53) of <paramref name="date"/> and the year the week belongs to: in en-US
    /// 2024-12-29 is week 1 of 2025, in de it is week 52 of 2024.
    /// </summary>
    public static int GetWeekOfYear(DateTime date, DayOfWeek firstDay, int minDays, out int weekYear)
    {
        var day = DayNumber(date);
        var year = date.Year;
        var start = FirstWeekStart(year, firstDay, minDays);

        if (day < start)
        {
            year--;
            start = FirstWeekStart(year, firstDay, minDays);
        }
        else if (year < DateTime.MaxValue.Year)
        {
            var next = FirstWeekStart(year + 1, firstDay, minDays);
            if (day >= next)
            {
                year++;
                start = next;
            }
        }

        weekYear = year;
        return (day - start) / DaysPerWeek + 1;
    }

    /// <summary>
    /// The week of month (0–6) of <paramref name="date"/>: week 1 is the first week with at least minDays days
    /// of the month, the days before it are week 0 (ICU "W").
    /// </summary>
    public static int GetWeekOfMonth(DateTime date, DayOfWeek firstDay, int minDays)
    {
        var firstOfMonth = new DateTime(date.Year, date.Month, 1);
        var offset = DaysFromWeekStart(firstOfMonth.DayOfWeek, firstDay);
        var firstWeekCounts = DaysPerWeek - offset >= minDays;
        return (date.Day - 1 + offset) / DaysPerWeek + (firstWeekCounts ? 1 : 0);
    }

    /// <summary>The day of week counted from the locale's first day, 1–7 (ICU "e" and "c").</summary>
    public static int GetLocalDayOfWeek(DayOfWeek dayOfWeek, DayOfWeek firstDay)
    {
        return DaysFromWeekStart(dayOfWeek, firstDay) + 1;
    }

    /// <summary>The first day of week 1 of <paramref name="year"/>, as a day number.</summary>
    private static int FirstWeekStart(int year, DayOfWeek firstDay, int minDays)
    {
        // Year 0 (before DateTime.MinValue): count back from January 1 of year 1
        var jan1 = year >= 1 ? DayNumber(new DateTime(year, 1, 1)) : DayNumber(DateTime.MinValue) - 365;
        var jan1DayOfWeek = (DayOfWeek)(((jan1 % DaysPerWeek) + DaysPerWeek + (int)DayOfWeek.Monday) % DaysPerWeek);
        var offset = DaysFromWeekStart(jan1DayOfWeek, firstDay);
        var weekStart = jan1 - offset;
        return DaysPerWeek - offset >= minDays ? weekStart : weekStart + DaysPerWeek;
    }

    private static int DaysFromWeekStart(DayOfWeek dayOfWeek, DayOfWeek firstDay)
    {
        return ((int)dayOfWeek - (int)firstDay + DaysPerWeek) % DaysPerWeek;
    }

    /// <summary>Days since 0001-01-01, a Monday.</summary>
    private static int DayNumber(DateTime date)
    {
        return (int)(date.Ticks / TimeSpan.TicksPerDay);
    }
}
