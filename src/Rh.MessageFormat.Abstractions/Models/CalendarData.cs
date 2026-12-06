using System.Collections.Generic;

namespace Rh.MessageFormat.Abstractions.Models;

/// <summary>
/// The width of a calendar name: "Jan"/"January"/"J", "Mon"/"Monday"/"M"/"Mo".
/// </summary>
public enum CalendarNameWidth
{
    /// <summary>"Jan", "Mon", "Q1", "AD", "AM" (ICU MMM, EEE, QQQ, G, a).</summary>
    Abbreviated = 0,

    /// <summary>"January", "Monday", "1st quarter", "Anno Domini" (ICU MMMM, EEEE, QQQQ, GGGG, aaaa).</summary>
    Wide = 1,

    /// <summary>"J", "M", "1", "A", "a" (ICU MMMMM, EEEEE, QQQQQ, GGGGG, aaaaa).</summary>
    Narrow = 2,

    /// <summary>"Mo": weekdays only (ICU EEEEEE).</summary>
    Short = 3
}

/// <summary>
/// A CLDR day period: AM and PM, and the flexible periods of ICU's "B" ("in the morning").
/// </summary>
public enum DayPeriod
{
    /// <summary>"midnight".</summary>
    Midnight = 0,

    /// <summary>"AM".</summary>
    Am = 1,

    /// <summary>"noon".</summary>
    Noon = 2,

    /// <summary>"PM".</summary>
    Pm = 3,

    /// <summary>"in the morning" (morning1).</summary>
    Morning1 = 4,

    /// <summary>morning2.</summary>
    Morning2 = 5,

    /// <summary>"in the afternoon" (afternoon1).</summary>
    Afternoon1 = 6,

    /// <summary>afternoon2.</summary>
    Afternoon2 = 7,

    /// <summary>"in the evening" (evening1).</summary>
    Evening1 = 8,

    /// <summary>evening2.</summary>
    Evening2 = 9,

    /// <summary>"at night" (night1).</summary>
    Night1 = 10,

    /// <summary>night2.</summary>
    Night2 = 11
}

/// <summary>
/// A CLDR day period rule: <see cref="Period"/> covers the minutes of the day from <see cref="From"/>
/// up to, not including, <see cref="Before"/> ("morning1" 06:00–12:00 is 360, 720). A rule with
/// <see cref="From"/> equal to <see cref="Before"/> holds at that minute only ("noon" at 12:00).
/// </summary>
public readonly struct DayPeriodRule
{
    /// <summary>The day period.</summary>
    public readonly DayPeriod Period;

    /// <summary>The first minute of the day the period covers.</summary>
    public readonly int From;

    /// <summary>The minute the period ends before; may be below <see cref="From"/> across midnight.</summary>
    public readonly int Before;

    public DayPeriodRule(DayPeriod period, int from, int before)
    {
        Period = period;
        From = from;
        Before = before;
    }
}

/// <summary>
/// The CLDR Gregorian calendar data ICU formats dates with: names, the style patterns, the
/// skeletons of <c>availableFormats</c>, the hour cycle and the day periods of the locale.
/// Patterns are ICU patterns ("MMM d, y", "h:mm a").
/// </summary>
public sealed class CalendarData
{
    /// <summary>The number of <see cref="DayPeriod"/> values.</summary>
    public const int DayPeriodCount = 12;

    /// <summary>The number of fields of <see cref="FieldNames"/> (era to zone, as ICU numbers them).</summary>
    public const int FieldCount = 16;

    private readonly string?[]?[] _months;
    private readonly string?[]?[] _days;
    private readonly string?[]?[] _quarters;
    private readonly string?[]?[] _dayPeriods;
    private readonly string?[]?[] _eras;

    /// <param name="months">Month names, 12 each: format abbreviated, wide, narrow, then stand-alone abbreviated, wide, narrow.</param>
    /// <param name="days">Weekday names from Sunday, 7 each: format abbreviated, wide, narrow, short, then the same stand-alone.</param>
    /// <param name="quarters">Quarter names, 4 each: format abbreviated, wide, narrow, then stand-alone.</param>
    /// <param name="dayPeriods">Format day period names by <see cref="DayPeriod"/>: abbreviated, wide, narrow; null where the locale has none.</param>
    /// <param name="eras">Era names, BC then AD: abbreviated, wide, narrow.</param>
    /// <param name="dateFormats">Date style patterns: full, long, medium, short.</param>
    /// <param name="timeFormats">Time style patterns: full, long, medium, short.</param>
    /// <param name="dateTimeFormats">Date and time combinations, {1} the date and {0} the time: full, long, medium, short.</param>
    /// <param name="availableFormats">Patterns by skeleton ("yMMMd" → "MMM d, y").</param>
    /// <param name="appendItems">Patterns that add a missing field by ICU field number ("{0} ({2}: {1})"); null where none.</param>
    /// <param name="fieldNames">Field display names by ICU field number ("week"); null where none.</param>
    /// <param name="preferredHour">The region's preferred hour symbol for "j": 'h', 'H', 'K' or 'k'.</param>
    /// <param name="allowedHours">The region's allowed hour formats, first for "C": "h", "hb", "hB", "H", "HB".</param>
    /// <param name="dayPeriodRules">The language's day period rules.</param>
    /// <param name="gmtFormat">The localized GMT format, "GMT{0}".</param>
    /// <param name="gmtZeroFormat">The localized GMT format at offset zero, "GMT".</param>
    /// <param name="hourFormat">The offset format, "+HH:mm;-HH:mm".</param>
    public CalendarData(
        string?[]?[] months,
        string?[]?[] days,
        string?[]?[] quarters,
        string?[]?[] dayPeriods,
        string?[]?[] eras,
        string[] dateFormats,
        string[] timeFormats,
        string[] dateTimeFormats,
        Dictionary<string, string> availableFormats,
        string?[] appendItems,
        string?[] fieldNames,
        char preferredHour,
        string[] allowedHours,
        DayPeriodRule[] dayPeriodRules,
        string gmtFormat,
        string gmtZeroFormat,
        string hourFormat)
    {
        _months = months;
        _days = days;
        _quarters = quarters;
        _dayPeriods = dayPeriods;
        _eras = eras;
        DateFormats = dateFormats;
        TimeFormats = timeFormats;
        DateTimeFormats = dateTimeFormats;
        AvailableFormats = availableFormats;
        AppendItems = appendItems;
        FieldNames = fieldNames;
        PreferredHour = preferredHour;
        AllowedHours = allowedHours;
        DayPeriodRules = dayPeriodRules;
        GmtFormat = gmtFormat;
        GmtZeroFormat = gmtZeroFormat;
        HourFormat = hourFormat;
    }

    /// <summary>Date style patterns: full, long, medium, short.</summary>
    public string[] DateFormats { get; }

    /// <summary>Time style patterns: full, long, medium, short.</summary>
    public string[] TimeFormats { get; }

    /// <summary>Date and time combinations, {1} the date and {0} the time: full, long, medium, short.</summary>
    public string[] DateTimeFormats { get; }

    /// <summary>Patterns by skeleton ("yMMMd" → "MMM d, y").</summary>
    public IReadOnlyDictionary<string, string> AvailableFormats { get; }

    /// <summary>Patterns that add a missing field, by ICU field number; {0} the pattern, {1} the field, {2} its name.</summary>
    public string?[] AppendItems { get; }

    /// <summary>Field display names by ICU field number.</summary>
    public string?[] FieldNames { get; }

    /// <summary>The preferred hour symbol for "j": 'h', 'H', 'K' or 'k'.</summary>
    public char PreferredHour { get; }

    /// <summary>The allowed hour formats; the first is the one of "C".</summary>
    public string[] AllowedHours { get; }

    /// <summary>The day period rules of the language.</summary>
    public DayPeriodRule[] DayPeriodRules { get; }

    /// <summary>The localized GMT format, "GMT{0}".</summary>
    public string GmtFormat { get; }

    /// <summary>The localized GMT format at offset zero, "GMT".</summary>
    public string GmtZeroFormat { get; }

    /// <summary>The offset format, "+HH:mm;-HH:mm".</summary>
    public string HourFormat { get; }

    /// <summary>The name of a month (1–12), or null.</summary>
    public string? GetMonth(int month, CalendarNameWidth width, bool standAlone)
    {
        return Get(_months, (standAlone ? 3 : 0) + Clamp(width, 2), month - 1);
    }

    /// <summary>The name of a weekday (0 is Sunday), or null.</summary>
    public string? GetDay(int dayOfWeek, CalendarNameWidth width, bool standAlone)
    {
        return Get(_days, (standAlone ? 4 : 0) + (int)width, dayOfWeek);
    }

    /// <summary>The name of a quarter (1–4), or null.</summary>
    public string? GetQuarter(int quarter, CalendarNameWidth width, bool standAlone)
    {
        return Get(_quarters, (standAlone ? 3 : 0) + Clamp(width, 2), quarter - 1);
    }

    /// <summary>The name of a day period, or null when the locale has none.</summary>
    public string? GetDayPeriod(DayPeriod period, CalendarNameWidth width)
    {
        return Get(_dayPeriods, Clamp(width, 2), (int)period);
    }

    /// <summary>The name of an era (0 is BC, 1 is AD), or null.</summary>
    public string? GetEra(int era, CalendarNameWidth width)
    {
        return Get(_eras, Clamp(width, 2), era);
    }

    private static int Clamp(CalendarNameWidth width, int max)
    {
        var index = (int)width;
        return index > max ? max : index;
    }

    private static string? Get(string?[]?[] table, int row, int index)
    {
        if ((uint)row >= (uint)table.Length)
        {
            return null;
        }

        var names = table[row];
        return names != null && (uint)index < (uint)names.Length ? names[index] : null;
    }
}
