using System;
using System.Text;
using Rh.MessageFormat.Abstractions.Models;

namespace Rh.MessageFormat.Formatting.Dates;

/// <summary>
/// A date and time with the offset from UTC it was taken at, for the time zone fields of a pattern.
/// </summary>
internal readonly struct ZonedDateTime
{
    public readonly DateTime Value;
    private readonly TimeSpan _offset;
    private readonly bool _isLocal;

    public ZonedDateTime(DateTime value, TimeSpan offset)
    {
        Value = value;
        _offset = offset;
        _isLocal = false;
    }

    private ZonedDateTime(DateTime value)
    {
        Value = value;
        _offset = TimeSpan.Zero;
        _isLocal = true;
    }

    /// <summary>The offset from UTC; for a local date it is looked up only when a pattern writes the zone.</summary>
    public TimeSpan Offset => _isLocal ? TimeZoneInfo.Local.GetUtcOffset(Value) : _offset;

    /// <summary>A date in the local time zone.</summary>
    public static ZonedDateTime Local(DateTime value)
    {
        return new ZonedDateTime(value);
    }
}

/// <summary>
/// Formats a date with an ICU pattern ("MMM d, y", "h:mm a", "EEEE 'at' HH:mm") and the CLDR names of the
/// locale, appending to the output without intermediate strings. Every ICU field of the Gregorian calendar
/// is written; time zones are written in the localized GMT and ISO 8601 formats.
/// </summary>
internal static class IcuDateFormatter
{
    private const char Quote = '\'';
    private const int TicksDigits = 7;
    private const int MaxNumberDigits = 20;
    private const int MinutesPerHour = 60;
    private const int NoonHour = 12;
    private const long JulianDayOfDayZero = 1721426;

    /// <summary>Appends <paramref name="date"/> formatted with <paramref name="pattern"/> to <paramref name="output"/>.</summary>
    public static void Format(ZonedDateTime date, string pattern, CalendarData calendar, WeekData week, StringBuilder output)
    {
        var i = 0;
        while (i < pattern.Length)
        {
            var c = pattern[i];
            if (c == Quote)
            {
                i = AppendQuoted(pattern, i, output);
                continue;
            }

            if (!IsPatternLetter(c))
            {
                output.Append(c);
                i++;
                continue;
            }

            var count = 1;
            while (i + count < pattern.Length && pattern[i + count] == c)
            {
                count++;
            }

            WriteField(c, count, date, pattern, calendar, week, output);
            i += count;
        }
    }

    /// <summary>ASCII letters are pattern fields; everything else is literal.</summary>
    public static bool IsPatternLetter(char c)
    {
        return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
    }

    /// <summary>Appends quoted text starting at the quote at <paramref name="start"/>; returns the index after it.</summary>
    private static int AppendQuoted(string pattern, int start, StringBuilder output)
    {
        // "''" is an apostrophe
        if (start + 1 < pattern.Length && pattern[start + 1] == Quote)
        {
            output.Append(Quote);
            return start + 2;
        }

        var i = start + 1;
        while (i < pattern.Length)
        {
            if (pattern[i] == Quote)
            {
                if (i + 1 < pattern.Length && pattern[i + 1] == Quote)
                {
                    output.Append(Quote);
                    i += 2;
                    continue;
                }

                return i + 1;
            }

            output.Append(pattern[i]);
            i++;
        }

        return i;
    }

    private static void WriteField(char field, int count, ZonedDateTime zoned, string pattern, CalendarData calendar,
        WeekData week, StringBuilder output)
    {
        var date = zoned.Value;
        switch (field)
        {
            case 'G':
                AppendName(calendar.GetEra(1, TextWidth(count)), 1, output);
                break;
            case 'y':
                AppendYear(date.Year, count, output);
                break;
            case 'Y':
                CalendarWeek.GetWeekOfYear(date, week.FirstDay, week.MinDays, out var weekYear);
                AppendYear(weekYear, count, output);
                break;
            case 'u':
            case 'r':
            case 'U':
                AppendNumber(date.Year, count, output);
                break;
            case 'Q':
            case 'q':
                AppendNamedNumber((date.Month - 1) / 3 + 1, count, field == 'q', output,
                    static (cal, value, width, standAlone) => cal.GetQuarter(value, width, standAlone), calendar);
                break;
            case 'M':
            case 'L':
                AppendNamedNumber(date.Month, count, field == 'L', output,
                    static (cal, value, width, standAlone) => cal.GetMonth(value, width, standAlone), calendar);
                break;
            case 'w':
                AppendNumber(CalendarWeek.GetWeekOfYear(date, week.FirstDay, week.MinDays, out _), Math.Min(count, 2), output);
                break;
            case 'W':
                AppendNumber(CalendarWeek.GetWeekOfMonth(date, week.FirstDay, week.MinDays), 1, output);
                break;
            case 'd':
                AppendNumber(date.Day, Math.Min(count, 2), output);
                break;
            case 'D':
                AppendNumber(date.DayOfYear, count, output);
                break;
            case 'F':
                AppendNumber((date.Day - 1) / 7 + 1, 1, output);
                break;
            case 'g':
                AppendNumber(date.Ticks / TimeSpan.TicksPerDay + JulianDayOfDayZero, count, output);
                break;
            case 'E':
                AppendName(calendar.GetDay((int)date.DayOfWeek, WeekdayWidth(count < 3 ? 3 : count), false),
                    (int)date.DayOfWeek + 1, output);
                break;
            case 'e':
            case 'c':
                if (count <= 2)
                {
                    AppendNumber(CalendarWeek.GetLocalDayOfWeek(date.DayOfWeek, week.FirstDay), field == 'c' ? 1 : count, output);
                    break;
                }

                AppendName(calendar.GetDay((int)date.DayOfWeek, WeekdayWidth(count), field == 'c'), (int)date.DayOfWeek + 1, output);
                break;
            case 'a':
                AppendDayPeriod(date.Hour < NoonHour ? DayPeriod.Am : DayPeriod.Pm, count, calendar, date, output);
                break;
            case 'b':
            case 'B':
                AppendDayPeriod(FlexibleDayPeriod(field, date, pattern, calendar), count, calendar, date, output);
                break;
            case 'h':
                AppendNumber(date.Hour % 12 == 0 ? 12 : date.Hour % 12, Math.Min(count, 2), output);
                break;
            case 'H':
                AppendNumber(date.Hour, Math.Min(count, 2), output);
                break;
            case 'K':
                AppendNumber(date.Hour % 12, Math.Min(count, 2), output);
                break;
            case 'k':
                AppendNumber(date.Hour == 0 ? 24 : date.Hour, Math.Min(count, 2), output);
                break;
            case 'm':
                AppendNumber(date.Minute, Math.Min(count, 2), output);
                break;
            case 's':
                AppendNumber(date.Second, Math.Min(count, 2), output);
                break;
            case 'S':
                AppendFraction(date.Ticks % TimeSpan.TicksPerSecond, count, output);
                break;
            case 'A':
                AppendNumber((long)date.TimeOfDay.TotalMilliseconds, count, output);
                break;
            case 'z':
            case 'v':
            case 'O':
                AppendLocalizedGmt(zoned.Offset, longFormat: count >= 4, calendar, output);
                break;
            case 'V':
                if (count == 2 && zoned.Offset == TimeSpan.Zero)
                {
                    output.Append("UTC");
                    break;
                }

                AppendLocalizedGmt(zoned.Offset, longFormat: true, calendar, output);
                break;
            case 'Z':
                if (count == 4)
                {
                    AppendLocalizedGmt(zoned.Offset, longFormat: true, calendar, output);
                }
                else
                {
                    AppendIsoOffset(zoned.Offset, count == 5 ? 5 : 2, utcAsZ: count == 5, output);
                }

                break;
            case 'X':
            case 'x':
                AppendIsoOffset(zoned.Offset, count, utcAsZ: field == 'X', output);
                break;
            default:
                // "l" and other letters ICU does not format: nothing
                break;
        }
    }

    private static CalendarNameWidth TextWidth(int count)
    {
        return count switch
        {
            4 => CalendarNameWidth.Wide,
            5 => CalendarNameWidth.Narrow,
            _ => CalendarNameWidth.Abbreviated
        };
    }

    private static CalendarNameWidth WeekdayWidth(int count)
    {
        return count switch
        {
            4 => CalendarNameWidth.Wide,
            5 => CalendarNameWidth.Narrow,
            6 => CalendarNameWidth.Short,
            _ => CalendarNameWidth.Abbreviated
        };
    }

    /// <summary>"y" is the year, "yy" its last two digits, "yyy…" the year padded.</summary>
    private static void AppendYear(int year, int count, StringBuilder output)
    {
        if (count == 2)
        {
            AppendNumber(year % 100, 2, output);
            return;
        }

        AppendNumber(year, count, output);
    }

    private delegate string? NameGetter(CalendarData calendar, int value, CalendarNameWidth width, bool standAlone);

    /// <summary>One or two letters are the number ("M" 1, "MM" 01); three to five the name of that width.</summary>
    private static void AppendNamedNumber(int value, int count, bool standAlone, StringBuilder output, NameGetter getName,
        CalendarData calendar)
    {
        if (count <= 2)
        {
            AppendNumber(value, count, output);
            return;
        }

        AppendName(getName(calendar, value, TextWidth(count), standAlone), value, output);
    }

    /// <summary>Appends a name, or the number when the locale has none.</summary>
    private static void AppendName(string? name, int fallback, StringBuilder output)
    {
        if (name != null)
        {
            output.Append(name);
            return;
        }

        AppendNumber(fallback, 1, output);
    }

    /// <summary>
    /// The flexible day period of "B" ("in the afternoon") or, for "b", noon or AM/PM. Noon is used at 12:00
    /// when the pattern shows no minutes and seconds other than zero; midnight is not used, as in ICU.
    /// </summary>
    private static DayPeriod FlexibleDayPeriod(char field, DateTime date, string pattern, CalendarData calendar)
    {
        var rules = calendar.DayPeriodRules;
        var hasNoon = false;
        foreach (var rule in rules)
        {
            if (rule.Period == DayPeriod.Noon)
            {
                hasNoon = true;
                break;
            }
        }

        if (date.Hour == NoonHour && hasNoon &&
            (date.Minute == 0 || !HasField(pattern, 'm')) && (date.Second == 0 || !HasField(pattern, 's')))
        {
            return DayPeriod.Noon;
        }

        if (field == 'b')
        {
            return date.Hour < NoonHour ? DayPeriod.Am : DayPeriod.Pm;
        }

        var minute = date.Hour * MinutesPerHour;
        foreach (var rule in rules)
        {
            if (rule.From == rule.Before)
            {
                continue;
            }

            var inPeriod = rule.From < rule.Before
                ? minute >= rule.From && minute < rule.Before
                : minute >= rule.From || minute < rule.Before;
            if (inPeriod)
            {
                return rule.Period;
            }
        }

        return date.Hour < NoonHour ? DayPeriod.Am : DayPeriod.Pm;
    }

    private static void AppendDayPeriod(DayPeriod period, int count, CalendarData calendar, DateTime date, StringBuilder output)
    {
        var width = TextWidth(count);
        var name = calendar.GetDayPeriod(period, width);
        if (name == null && period != DayPeriod.Am && period != DayPeriod.Pm)
        {
            name = calendar.GetDayPeriod(date.Hour < NoonHour ? DayPeriod.Am : DayPeriod.Pm, width);
        }

        output.Append(name ?? (date.Hour < NoonHour ? "AM" : "PM"));
    }

    /// <summary>Whether the pattern has the field outside quoted text.</summary>
    private static bool HasField(string pattern, char field)
    {
        var quoted = false;
        foreach (var c in pattern)
        {
            if (c == Quote)
            {
                quoted = !quoted;
            }
            else if (!quoted && c == field)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The first <paramref name="count"/> digits of the fraction of a second ("SSS" milliseconds).</summary>
    private static void AppendFraction(long ticks, int count, StringBuilder output)
    {
        Span<char> digits = stackalloc char[TicksDigits];
        for (var i = TicksDigits - 1; i >= 0; i--)
        {
            digits[i] = (char)('0' + ticks % 10);
            ticks /= 10;
        }

        for (var i = 0; i < count; i++)
        {
            output.Append(i < TicksDigits ? digits[i] : '0');
        }
    }

    /// <summary>Appends a non-negative number with at least <paramref name="minDigits"/> digits.</summary>
    public static void AppendNumber(long value, int minDigits, StringBuilder output)
    {
        if (value < 0)
        {
            output.Append('-');
            value = -value;
        }

        Span<char> digits = stackalloc char[MaxNumberDigits];
        var length = 0;
        do
        {
            digits[MaxNumberDigits - 1 - length] = (char)('0' + value % 10);
            value /= 10;
            length++;
        }
        while (value > 0 && length < MaxNumberDigits);

        for (var i = length; i < minDigits; i++)
        {
            output.Append('0');
        }

        output.Append(digits.Slice(MaxNumberDigits - length));
    }

    /// <summary>
    /// The localized GMT format: "GMT" at offset zero, else "GMT{0}" with the hour format ("+HH:mm;-HH:mm").
    /// The short format writes the hour without padding and drops zero minutes: "GMT+3", "GMT-3:30".
    /// </summary>
    private static void AppendLocalizedGmt(TimeSpan offset, bool longFormat, CalendarData calendar, StringBuilder output)
    {
        if (offset == TimeSpan.Zero)
        {
            output.Append(calendar.GmtZeroFormat);
            return;
        }

        var gmt = calendar.GmtFormat;
        var placeholder = gmt.IndexOf("{0}", StringComparison.Ordinal);
        if (placeholder < 0)
        {
            output.Append(gmt);
            return;
        }

        output.Append(gmt, 0, placeholder);
        AppendHourFormat(offset, longFormat, calendar.HourFormat, output);
        output.Append(gmt, placeholder + 3, gmt.Length - placeholder - 3);
    }

    private static void AppendHourFormat(TimeSpan offset, bool longFormat, string hourFormat, StringBuilder output)
    {
        var separator = hourFormat.IndexOf(';');
        var negative = offset < TimeSpan.Zero;
        var start = negative && separator >= 0 ? separator + 1 : 0;
        var end = !negative && separator >= 0 ? separator : hourFormat.Length;
        var hours = Math.Abs(offset.Hours);
        var minutes = Math.Abs(offset.Minutes);
        var afterHours = -1;

        var i = start;
        while (i < end)
        {
            var c = hourFormat[i];
            var count = 1;
            while (i + count < end && hourFormat[i + count] == c)
            {
                count++;
            }

            if (c == 'H')
            {
                AppendNumber(hours, longFormat ? count : 1, output);
                afterHours = output.Length;
            }
            else if (c == 'm')
            {
                if (!longFormat && minutes == 0)
                {
                    // "+3", not "+3:00": drop the separator before the minutes too
                    if (afterHours >= 0)
                    {
                        output.Length = afterHours;
                    }
                }
                else
                {
                    AppendNumber(minutes, 2, output);
                }
            }
            else
            {
                output.Append(hourFormat, i, count);
            }

            i += count;
        }
    }

    /// <summary>
    /// ISO 8601 offsets: "X" +03 (+0330 with minutes), "XX" +0300, "XXX" +03:00, "XXXX" +0300, "XXXXX" +03:00;
    /// "X" writes "Z" at offset zero, "x" "+00".
    /// </summary>
    private static void AppendIsoOffset(TimeSpan offset, int count, bool utcAsZ, StringBuilder output)
    {
        if (utcAsZ && offset == TimeSpan.Zero)
        {
            output.Append('Z');
            return;
        }

        output.Append(offset < TimeSpan.Zero ? '-' : '+');
        var hours = Math.Abs(offset.Hours);
        var minutes = Math.Abs(offset.Minutes);
        AppendNumber(hours, 2, output);

        if (count == 1 && minutes == 0)
        {
            return;
        }

        if (count == 3 || count == 5)
        {
            output.Append(':');
        }

        AppendNumber(minutes, 2, output);
    }
}
