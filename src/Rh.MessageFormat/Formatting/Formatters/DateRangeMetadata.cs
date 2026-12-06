using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using Rh.MessageFormat.Abstractions.Interfaces;
using Rh.MessageFormat.Ast;
using Rh.MessageFormat.Ast.Elements;
using Rh.MessageFormat.Formatting.Skeletons;
using static Rh.MessageFormat.Constants;
using SysDateTime = System.DateTime;

namespace Rh.MessageFormat.Formatting.Formatters;

/// <summary>
/// Helper class for formatting date/time ranges.
/// Supports locale-aware interval formatting using CLDR patterns.
/// </summary>
internal static class DateRangeMetadata
{
    /// <summary>
    /// Common interval separators in CLDR patterns.
    /// Static readonly to avoid allocation on every call.
    /// Ordered by length (longest first) for proper matching.
    /// </summary>
    private static readonly string[] IntervalSeparators =
    {
        DateRange.EnDashSeparator,
        DateRange.HyphenSeparator,
        DateRange.ToSeparator,
        DateRange.EnDashNoSpace,
        DateRange.HyphenNoSpace
    };

    private static readonly string MonthAbbreviatedMarker = $"'{Constants.DateTime.SkeletonMarkers.MonthAbbreviated}'";
    private static readonly string MonthWideMarker = $"'{Constants.DateTime.SkeletonMarkers.MonthWide}'";
    private static readonly string StandaloneMonthAbbreviatedMarker = $"'{Constants.DateTime.SkeletonMarkers.StandaloneMonthAbbreviated}'";
    private static readonly string StandaloneMonthWideMarker = $"'{Constants.DateTime.SkeletonMarkers.StandaloneMonthWide}'";

    /// <summary>
    /// Formats a date range using the specified style or skeleton, as ICU's DateIntervalFormat does:
    /// the interval pattern is picked by the greatest field that differs among the fields the skeleton
    /// shows, and a range whose dates differ only in fields the skeleton does not show is one date.
    /// </summary>
    /// <param name="ctx">The formatter context.</param>
    /// <param name="start">The start date/time.</param>
    /// <param name="end">The end date/time.</param>
    /// <param name="style">The style (short, medium, long, full) or null for default.</param>
    /// <param name="skeleton">The skeleton pattern or null for style-based formatting.</param>
    /// <returns>The formatted date range string.</returns>
    public static string Format(ref FormatterContext ctx, SysDateTime start, SysDateTime end, string? style, string? skeleton)
    {
        if (!string.IsNullOrEmpty(skeleton))
        {
            skeleton = ResolveHourCycle(skeleton!, ctx.Culture);
        }

        var fields = string.IsNullOrEmpty(skeleton) ? GetStyleFields(style) : GetSkeletonFields(skeleton!);
        var greatestDiff = DetermineGreatestDifference(start, end, fields);

        // No field the output shows differs: one date, as in ICU
        if (greatestDiff == NoDifference)
        {
            return FormatSingleDate(ref ctx, start, style, skeleton);
        }

        // Try to get a locale-specific interval pattern
        if (TryGetIntervalPattern(ref ctx, skeleton ?? style, greatestDiff, out var pattern))
        {
            return FormatWithPattern(ref ctx, start, end, pattern);
        }

        // Fall back to "{0} – {1}"; a time-only skeleton shows the dates when the days differ
        var withDate = !string.IsNullOrEmpty(skeleton) && (fields & DateFields.AnyDate) == 0 &&
                       greatestDiff is 'y' or 'M' or 'd';
        return FormatFallback(ref ctx, start, end, style, skeleton, withDate);
    }

    /// <summary>Returned by <see cref="DetermineGreatestDifference"/> when no shown field differs.</summary>
    internal const char NoDifference = '\0';

    /// <summary>
    /// The calendar fields a skeleton or style shows.
    /// </summary>
    [Flags]
    internal enum DateFields
    {
        None = 0,
        Year = 1,
        Quarter = 2,
        Month = 4,
        Day = 8,
        Hour12 = 16,
        Hour24 = 32,
        Minute = 64,
        Second = 128,
        DayPeriod = 256,
        FlexibleDayPeriod = 512,
        AnyDate = Year | Quarter | Month | Day,
        AnyHour = Hour12 | Hour24
    }

    /// <summary>
    /// Replaces the locale hour cycle letters: <c>j</c> becomes <c>h</c> or <c>H</c> by the locale,
    /// <c>J</c> becomes <c>H</c> and <c>C</c> becomes <c>h</c> or <c>H</c>.
    /// </summary>
    private static string ResolveHourCycle(string skeleton, CultureInfo culture)
    {
        if (skeleton.IndexOfAny(HourCycleLetters) < 0)
        {
            return skeleton;
        }

        var hour = Is12HourCulture(culture) ? 'h' : 'H';
        var chars = skeleton.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = chars[i] switch
            {
                'j' or 'C' => hour,
                'J' => 'H',
                var c => c
            };
        }

        return new string(chars);
    }

    private static readonly char[] HourCycleLetters = { 'j', 'J', 'C' };

    private static bool Is12HourCulture(CultureInfo culture)
    {
        var pattern = culture.DateTimeFormat.ShortTimePattern;
        return pattern.IndexOf('h') >= 0 && pattern.IndexOf('H') < 0;
    }

    internal static DateFields GetSkeletonFields(string skeleton)
    {
        var fields = DateFields.None;
        foreach (var c in skeleton)
        {
            fields |= c switch
            {
                'G' or 'y' or 'Y' or 'u' or 'U' or 'r' => DateFields.Year,
                'Q' or 'q' => DateFields.Quarter,
                'M' or 'L' or 'w' => DateFields.Month,
                'd' or 'D' or 'F' or 'g' or 'E' or 'e' or 'c' or 'W' => DateFields.Day,
                'h' or 'K' => DateFields.Hour12,
                'H' or 'k' => DateFields.Hour24,
                'm' => DateFields.Minute,
                's' or 'S' or 'A' => DateFields.Second,
                'a' or 'b' => DateFields.DayPeriod,
                'B' => DateFields.FlexibleDayPeriod,
                _ => DateFields.None
            };
        }

        return fields;
    }

    /// <summary>
    /// The fields of the .NET formats the styles use: short and long show the date,
    /// medium (the default) the date and minutes, full the date and seconds.
    /// </summary>
    private static DateFields GetStyleFields(string? style)
    {
        const DateFields date = DateFields.Year | DateFields.Month | DateFields.Day;
        return style switch
        {
            Styles.Short or Styles.Long => date,
            Styles.Full => date | DateFields.Hour24 | DateFields.Minute | DateFields.Second,
            _ => date | DateFields.Hour24 | DateFields.Minute
        };
    }

    /// <summary>
    /// Determines the greatest difference field between two dates that the given fields show,
    /// as an interval pattern key: 'y', 'M', 'd', 'a' or 'B' (12-hour, the half of the day differs),
    /// 'h' (12-hour), 'H' (24-hour), 'm', 's'; <see cref="NoDifference"/> when no shown field differs.
    /// </summary>
    internal static char DetermineGreatestDifference(SysDateTime start, SysDateTime end, DateFields fields)
    {
        var hasTime = (fields & (DateFields.AnyHour | DateFields.Minute | DateFields.Second)) != 0;
        var hasDate = (fields & DateFields.AnyDate) != 0;

        // A time-only skeleton shows a difference of dates through the fallback with dates
        if (start.Year != end.Year)
        {
            return 'y';
        }

        if (start.Month != end.Month)
        {
            if ((fields & (DateFields.Month | DateFields.Day)) != 0 || hasTime || !hasDate)
            {
                return 'M';
            }

            // Quarters: months of the same quarter are one quarter
            return (fields & DateFields.Quarter) != 0 && (start.Month - 1) / 3 != (end.Month - 1) / 3
                ? 'M'
                : NoDifference;
        }

        if (start.Day != end.Day)
        {
            return (fields & DateFields.Day) != 0 || hasTime || !hasDate ? 'd' : NoDifference;
        }

        if (!hasTime)
        {
            return NoDifference;
        }

        if (start.Hour != end.Hour && (fields & DateFields.AnyHour) != 0)
        {
            if ((fields & DateFields.Hour12) != 0)
            {
                if (start.Hour < 12 != end.Hour < 12)
                {
                    // Flexible day periods ("in the morning") are approximated by AM/PM
                    return (fields & DateFields.FlexibleDayPeriod) != 0 ? 'B' : 'a';
                }

                return 'h';
            }

            return 'H';
        }

        if (start.Hour != end.Hour || start.Minute != end.Minute)
        {
            return (fields & DateFields.Minute) != 0 ? 'm' : NoDifference;
        }

        if (start.Second != end.Second)
        {
            return (fields & DateFields.Second) != 0 ? 's' : NoDifference;
        }

        return NoDifference;
    }

    /// <summary>
    /// Formats a single date (when start and end are identical).
    /// </summary>
    private static string FormatSingleDate(ref FormatterContext ctx, SysDateTime date, string? style, string? skeleton, bool withDate = false)
    {
        if (!string.IsNullOrEmpty(skeleton))
        {
            var single = FormatSingleSkeleton(ref ctx, date, skeleton!);
            if (!withDate)
            {
                return single;
            }

            // A time-only skeleton across days: "{1}, {0}" with the short numeric date, as in ICU
            var datePart = FormatSingleSkeleton(ref ctx, date, DateRange.ShortDateSkeleton);
            var combination = DatePatternMetadata.GetDateTimePattern(ref ctx, Styles.Short);
            return UnquoteLiteral(combination).Replace(PatternPlaceholders.Second, datePart).Replace(PatternPlaceholders.First, single);
        }

        return style switch
        {
            Styles.Short => date.ToString(DateRange.NetFormats.ShortDate, ctx.Culture),
            Styles.Long => date.ToString(DateRange.NetFormats.LongDate, ctx.Culture),
            Styles.Full => date.ToString(DateRange.NetFormats.FullDateTime, ctx.Culture),
            _ => date.ToString(DateRange.NetFormats.GeneralShortTime, ctx.Culture) // Medium or default
        };
    }

    /// <summary>
    /// Formats one date with a skeleton. The pattern is the CLDR one of the skeleton's widest interval
    /// (the end date's half of "MMM d, y – MMM d, y"); without interval data the skeleton is converted.
    /// </summary>
    private static string FormatSingleSkeleton(ref FormatterContext ctx, SysDateTime date, string skeleton)
    {
        if (TryGetSinglePattern(ref ctx, skeleton, out var pattern))
        {
            return FormatDatePart(ref ctx, date, pattern.AsSpan());
        }

        var format = DateTimeSkeletonParser.ToFormatString(skeleton, ctx.Culture);

        // A single-character .NET format is a standard format ("h" throws): mark it as custom
        if (format.Length == 1)
        {
            format = DateRange.SingleSpecifierPrefix + format;
        }

        var formatted = date.ToString(format, ctx.Culture);
        return SkeletonPostProcessor.Process(formatted, date, ref ctx);
    }

    private static bool TryGetSinglePattern(ref FormatterContext ctx, string skeleton, out string pattern)
    {
        foreach (var key in DateRange.KeysWidestFirst)
        {
            if (TryGetIntervalPattern(ref ctx, skeleton, key, out var interval))
            {
                var split = FindFirstRepeatedField(interval);
                if (split > 0)
                {
                    pattern = interval.Substring(split);
                    return true;
                }
            }
        }

        pattern = string.Empty;
        return false;
    }

    /// <summary>Removes the ICU quotes of a combination pattern ("{1} 'at' {0}").</summary>
    private static string UnquoteLiteral(string pattern)
    {
        if (pattern.IndexOf('\'') < 0)
        {
            return pattern;
        }

        var sb = new System.Text.StringBuilder(pattern.Length);
        for (var i = 0; i < pattern.Length; i++)
        {
            if (pattern[i] != '\'')
            {
                sb.Append(pattern[i]);
            }
            else if (i + 1 < pattern.Length && pattern[i + 1] == '\'')
            {
                sb.Append('\'');
                i++;
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Tries to get an interval pattern from CLDR data.
    /// Uses shared LocaleHelper for optimized locale fallback.
    /// </summary>
    private static bool TryGetIntervalPattern(ref FormatterContext ctx, string? skeletonOrStyle, char greatestDiff, out string pattern)
    {
        pattern = string.Empty;

        if (string.IsNullOrEmpty(skeletonOrStyle))
        {
            return false;
        }

        var provider = ctx.CldrDataProvider;
        var locale = ctx.Locale;

        // Try exact locale
        if (TryGetIntervalPatternForLocale(provider, locale, skeletonOrStyle!, greatestDiff, out pattern))
        {
            return true;
        }

        // Try base locale
        var baseLocale = LocaleHelper.GetBaseLocale(locale);
        if (baseLocale != null && TryGetIntervalPatternForLocale(provider, baseLocale, skeletonOrStyle!, greatestDiff, out pattern))
        {
            return true;
        }

        // Try fallback locale
        var fallbackLocale = ctx.FallbackLocale;
        if (!string.IsNullOrEmpty(fallbackLocale) &&
            !string.Equals(locale, fallbackLocale, StringComparison.OrdinalIgnoreCase) &&
            TryGetIntervalPatternForLocale(provider, fallbackLocale!, skeletonOrStyle!, greatestDiff, out pattern))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Looks an interval pattern up for a single locale: first in the locale data itself, then in the
    /// optional Rh.MessageFormat.CldrData.DateRange package registered with the provider.
    /// </summary>
    private static bool TryGetIntervalPatternForLocale(ICldrDataProvider provider, string locale, string skeleton, char greatestDiff, out string pattern)
    {
        if (provider.TryGetLocaleData(locale, out var localeData) && localeData != null &&
            localeData.TryGetIntervalPattern(skeleton, greatestDiff, out pattern))
        {
            return true;
        }

        if (provider.TryGetDateRangeData(locale, out var intervalData) && intervalData.HasValue)
        {
            var skeletons = intervalData.Value.Skeletons;
            if (skeletons != null &&
                skeletons.TryGetValue(skeleton, out var patterns) &&
                patterns.TryGetPattern(greatestDiff, out pattern))
            {
                return true;
            }
        }

        pattern = string.Empty;
        return false;
    }

    /// <summary>
    /// Formats a date range using a CLDR interval pattern.
    /// CLDR interval patterns contain both start and end format in a single string,
    /// separated by a special character sequence.
    /// </summary>
    private static string FormatWithPattern(ref FormatterContext ctx, SysDateTime start, SysDateTime end, string pattern)
    {
        // CLDR interval patterns are in the format "MMM d – d, y": as in ICU, the start date's part
        // ends right before the first field that repeats, whatever the separator ("–", "—", " - ", ...)
        var splitIndex = FindFirstRepeatedField(pattern);
        if (splitIndex > 0)
        {
            return string.Concat(
                FormatDatePart(ref ctx, start, pattern.AsSpan(0, splitIndex)),
                FormatDatePart(ref ctx, end, pattern.AsSpan(splitIndex)));
        }

        // Otherwise look for common separators like " – ", " - ", " to "
        var separatorIndex = FindIntervalSeparator(pattern, out var separatorLength);
        if (separatorIndex < 0)
        {
            // No separator found, use fallback
            return FormatSimpleFallback(ref ctx, start, end);
        }

        // Use span-based approach to avoid multiple Substring allocations
        var patternSpan = pattern.AsSpan();
        var startPart = patternSpan.Slice(0, separatorIndex);
        var separatorPart = patternSpan.Slice(separatorIndex, separatorLength);
        var endPart = patternSpan.Slice(separatorIndex + separatorLength);

        // Format each part
        var startFormatted = FormatDatePart(ref ctx, start, startPart);
        var endFormatted = FormatDatePart(ref ctx, end, endPart);

        // Use string.Concat with spans to minimize allocations
        return string.Concat(startFormatted, separatorPart, endFormatted);
    }

    /// <summary>
    /// Finds where the end date's part of an interval pattern starts: the first pattern field
    /// (run of the same letter outside quotes) whose field already appeared, e.g. 7 in "d MMM – d MMM y".
    /// Returns -1 when no field repeats.
    /// </summary>
    private static int FindFirstRepeatedField(string pattern)
    {
        Span<bool> seen = stackalloc bool[128];
        var i = 0;
        while (i < pattern.Length)
        {
            var c = pattern[i];

            // Skip quoted literals
            if (c == '\'')
            {
                var close = pattern.IndexOf('\'', i + 1);
                i = close < 0 ? pattern.Length : close + 1;
                continue;
            }

            if (c < 128 && char.IsLetter(c))
            {
                // Stand-alone month (L) is the same field as month (M)
                var field = c == 'L' ? 'M' : c;
                if (seen[field])
                {
                    return i;
                }

                seen[field] = true;
                while (i < pattern.Length && pattern[i] == c)
                {
                    i++;
                }
                continue;
            }

            i++;
        }

        return -1;
    }

    /// <summary>
    /// Finds the separator index in an interval pattern.
    /// Uses static array to avoid allocation.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int FindIntervalSeparator(string pattern, out int length)
    {
        // Check for longer separators first (they're at the beginning of the array)
        foreach (var sep in IntervalSeparators)
        {
            var idx = pattern.IndexOf(sep, StringComparison.Ordinal);
            if (idx > 0)
            {
                length = sep.Length;
                return idx;
            }
        }

        length = 0;
        return -1;
    }

    /// <summary>
    /// Formats a date with part of a CLDR pattern.
    /// </summary>
    private static string FormatDatePart(ref FormatterContext ctx, SysDateTime date, ReadOnlySpan<char> partPattern)
    {
        // CLDR month names are Gregorian: other calendars keep the culture's own month names
        var culture = ctx.Culture;
        var cldrMonthNames = culture.DateTimeFormat.Calendar is GregorianCalendar;
        var netFormat = ConvertToNetFormat(partPattern, date, culture, cldrMonthNames);
        var formatted = date.ToString(netFormat, culture);
        return SkeletonPostProcessor.Process(formatted, date, ref ctx);
    }

    /// <summary>
    /// Converts a CLDR (ICU) pattern to a .NET custom format string. Quoted text and every other
    /// literal are escaped, so .NET does not read them as specifiers ('/', ':', letters in quotes).
    /// Fields .NET has no specifier for (K, k, narrow weekdays, time zones) are written as literals.
    /// </summary>
    internal static string ConvertToNetFormat(ReadOnlySpan<char> icuPattern, SysDateTime date, CultureInfo culture, bool cldrMonthNames)
    {
        if (icuPattern.IsEmpty)
        {
            return string.Empty;
        }

        var sb = new System.Text.StringBuilder(icuPattern.Length * 2);
        var i = 0;
        while (i < icuPattern.Length)
        {
            var c = icuPattern[i];

            if (c == '\'')
            {
                // '' is a quote; 'text' is literal text, in which '' is a quote
                if (i + 1 < icuPattern.Length && icuPattern[i + 1] == '\'')
                {
                    AppendLiteral(sb, Parser.Chars.Quote);
                    i += 2;
                    continue;
                }

                i++;
                while (i < icuPattern.Length)
                {
                    if (icuPattern[i] == '\'')
                    {
                        if (i + 1 < icuPattern.Length && icuPattern[i + 1] == '\'')
                        {
                            AppendLiteral(sb, '\'');
                            i += 2;
                            continue;
                        }

                        i++;
                        break;
                    }

                    AppendLiteral(sb, icuPattern[i]);
                    i++;
                }

                continue;
            }

            if (c is >= 'a' and <= 'z' or >= 'A' and <= 'Z')
            {
                var count = 1;
                while (i + count < icuPattern.Length && icuPattern[i + count] == c)
                {
                    count++;
                }

                AppendField(sb, c, count, date, culture, cldrMonthNames);
                i += count;
                continue;
            }

            AppendLiteral(sb, c);
            i++;
        }

        // A single-character .NET format string is a standard format ("d" = short date),
        // so mark a lone custom specifier with '%' (e.g. "%d" = day of month)
        if (sb.Length == 1)
        {
            sb.Insert(0, DateRange.SingleSpecifierPrefix);
        }

        return sb.ToString();
    }

    private static void AppendLiteral(System.Text.StringBuilder sb, char c)
    {
        sb.Append(DateRange.FormatEscape).Append(c);
    }

    private static void AppendLiteral(System.Text.StringBuilder sb, string text)
    {
        foreach (var c in text)
        {
            AppendLiteral(sb, c);
        }
    }

    private static void AppendPadded(System.Text.StringBuilder sb, int value, int width)
    {
        AppendLiteral(sb, value.ToString(width > 1 ? DateRange.PaddedInteger + width.ToString(CultureInfo.InvariantCulture) : DateRange.PaddedInteger, CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Appends the .NET form of one ICU pattern field.
    /// </summary>
    private static void AppendField(System.Text.StringBuilder sb, char c, int count, SysDateTime date, CultureInfo culture, bool cldrMonthNames)
    {
        var dtf = culture.DateTimeFormat;
        switch (c)
        {
            case 'G':
                // With ICU globalization .NET's era name is the CLDR abbreviated era ("AD") and its
                // abbreviated era name the narrow one ("A"); there is no wide one ("Anno Domini")
                var era = dtf.Calendar.GetEra(date);
                AppendLiteral(sb, count == 5 ? dtf.GetAbbreviatedEraName(era) : dtf.GetEraName(era));
                return;

            case 'y':
                sb.Append(count == 2 ? Constants.DateTime.Formats.YearShort : Constants.DateTime.Formats.YearFull);
                return;

            case 'M':
            case 'L':
                if (!cldrMonthNames || count <= 2 || count >= 5)
                {
                    sb.Append(count switch
                    {
                        1 => Constants.DateTime.Formats.MonthNumeric,
                        2 => Constants.DateTime.Formats.MonthPadded,
                        3 => Constants.DateTime.Formats.MonthAbbr,
                        4 => Constants.DateTime.Formats.MonthFull,
                        _ => Constants.DateTime.Formats.MonthNarrow
                    });
                    return;
                }

                // Month names come from CLDR through post-processing markers (quoted as .NET literals)
                sb.Append(c == 'M'
                    ? (count == 3 ? MonthAbbreviatedMarker : MonthWideMarker)
                    : (count == 3 ? StandaloneMonthAbbreviatedMarker : StandaloneMonthWideMarker));
                return;

            case 'd':
                sb.Append(count == 1 ? Constants.DateTime.Formats.DayNumeric : Constants.DateTime.Formats.DayPadded);
                return;

            case 'D':
                AppendPadded(sb, date.DayOfYear, count);
                return;

            case 'E':
            case 'e':
            case 'c':
                if (c != 'E' && count <= 2)
                {
                    // Local day of week number: 1 is the culture's first day of the week
                    var local = ((int)date.DayOfWeek - (int)dtf.FirstDayOfWeek + 7) % 7 + 1;
                    AppendPadded(sb, local, count);
                    return;
                }

                switch (count)
                {
                    case 4:
                        sb.Append(Constants.DateTime.Formats.DayOfWeekFull);
                        return;
                    case 5:
                        // Narrow weekday: .NET has none; the first letter of the abbreviation ("S", "M")
                        var name = dtf.GetAbbreviatedDayName(date.DayOfWeek);
                        AppendLiteral(sb, name.Length > 0 ? culture.TextInfo.ToUpper(name.Substring(0, 1)) : name);
                        return;
                    case 6:
                        AppendLiteral(sb, dtf.GetShortestDayName(date.DayOfWeek));
                        return;
                    default:
                        sb.Append(Constants.DateTime.Formats.DayOfWeekAbbr);
                        return;
                }

            case 'h':
                sb.Append(count == 1 ? Constants.DateTime.Formats.Hour12Numeric : Constants.DateTime.Formats.Hour12Padded);
                return;

            case 'H':
                sb.Append(count == 1 ? Constants.DateTime.Formats.Hour24Numeric : Constants.DateTime.Formats.Hour24Padded);
                return;

            case 'K':
                // 0-11
                AppendPadded(sb, date.Hour % 12, count);
                return;

            case 'k':
                // 1-24
                AppendPadded(sb, date.Hour == 0 ? 24 : date.Hour, count);
                return;

            case 'm':
                sb.Append(count == 1 ? Constants.DateTime.Formats.MinuteNumeric : Constants.DateTime.Formats.MinutePadded);
                return;

            case 's':
                sb.Append(count == 1 ? Constants.DateTime.Formats.SecondNumeric : Constants.DateTime.Formats.SecondPadded);
                return;

            case 'S':
                sb.Append('f', Math.Min(count, 7));
                return;

            case 'a':
            case 'b':
            case 'B':
                // Flexible day periods ("in the morning") have no data here: AM/PM
                sb.Append(Constants.DateTime.Formats.AmPm);
                return;

            case 'z':
            case 'v':
            case 'O':
                AppendLiteral(sb, FormatGmtOffset(GetUtcOffset(date), longFormat: count >= 4));
                return;

            case 'Z':
                var offset = GetUtcOffset(date);
                AppendLiteral(sb, count switch
                {
                    4 => FormatGmtOffset(offset, longFormat: true),
                    5 => offset == TimeSpan.Zero ? DateRange.UtcDesignator : FormatIsoOffset(offset, colon: true),
                    _ => FormatIsoOffset(offset, colon: false)
                });
                return;

            case 'X':
            case 'x':
                var isoOffset = GetUtcOffset(date);
                AppendLiteral(sb, c == 'X' && isoOffset == TimeSpan.Zero
                    ? DateRange.UtcDesignator
                    : FormatIsoOffset(isoOffset, colon: count >= 3));
                return;

            case 'Q':
            case 'q':
                var quarter = (date.Month - 1) / 3 + 1;
                if (count <= 2)
                {
                    AppendPadded(sb, quarter, count);
                    return;
                }

                sb.Append('\'').Append(c == 'Q'
                    ? (count == 3 ? Constants.DateTime.SkeletonMarkers.QuarterAbbreviated
                        : count == 4 ? Constants.DateTime.SkeletonMarkers.QuarterWide
                        : Constants.DateTime.SkeletonMarkers.QuarterNarrow)
                    : (count == 3 ? Constants.DateTime.SkeletonMarkers.StandaloneQuarterAbbreviated
                        : count == 4 ? Constants.DateTime.SkeletonMarkers.StandaloneQuarterWide
                        : Constants.DateTime.SkeletonMarkers.StandaloneQuarterNarrow)).Append('\'');
                return;

            default:
                // A field this library does not format: keep the letters as text
                for (var n = 0; n < count; n++)
                {
                    AppendLiteral(sb, c);
                }
                return;
        }
    }

    private static TimeSpan GetUtcOffset(SysDateTime date)
    {
        return date.Kind == DateTimeKind.Utc ? TimeSpan.Zero : TimeZoneInfo.Local.GetUtcOffset(date);
    }

    /// <summary>The localized GMT format of ICU: "GMT", "GMT+2", "GMT+5:30"; long: "GMT+02:00".</summary>
    private static string FormatGmtOffset(TimeSpan offset, bool longFormat)
    {
        if (offset == TimeSpan.Zero)
        {
            return DateRange.Gmt;
        }

        var sign = GetSign(offset);
        var abs = offset.Duration();
        if (longFormat)
        {
            return $"{DateRange.Gmt}{sign}{FormatTwoDigits(abs.Hours)}{Constants.DateTime.Separators.Colon}{FormatTwoDigits(abs.Minutes)}";
        }

        var hours = abs.Hours.ToString(CultureInfo.InvariantCulture);
        return abs.Minutes == 0
            ? $"{DateRange.Gmt}{sign}{hours}"
            : $"{DateRange.Gmt}{sign}{hours}{Constants.DateTime.Separators.Colon}{FormatTwoDigits(abs.Minutes)}";
    }

    /// <summary>ISO 8601 offset: "+0200" or "+02:00".</summary>
    private static string FormatIsoOffset(TimeSpan offset, bool colon)
    {
        var sign = GetSign(offset);
        var abs = offset.Duration();
        var hours = FormatTwoDigits(abs.Hours);
        var minutes = FormatTwoDigits(abs.Minutes);
        return colon
            ? $"{sign}{hours}{Constants.DateTime.Separators.Colon}{minutes}"
            : $"{sign}{hours}{minutes}";
    }

    private static char GetSign(TimeSpan offset)
    {
        return offset < TimeSpan.Zero ? Constants.Numbers.Symbols.Minus : Constants.Numbers.Symbols.Plus;
    }

    private static string FormatTwoDigits(int value)
    {
        return value.ToString(DateRange.TwoDigits, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Formats a date range using a fallback pattern.
    /// </summary>
    private static string FormatFallback(ref FormatterContext ctx, SysDateTime start, SysDateTime end, string? style, string? skeleton, bool withDate)
    {
        var startStr = FormatSingleDate(ref ctx, start, style, skeleton, withDate);
        var endStr = FormatSingleDate(ref ctx, end, style, skeleton, withDate);

        // Get fallback pattern from CLDR data
        var fallbackPattern = GetFallbackPattern(ref ctx);

        // Optimize common fallback pattern "{0} – {1}"
        if (ReferenceEquals(fallbackPattern, DateRange.DefaultFallbackPattern) ||
            fallbackPattern == DateRange.DefaultFallbackPattern)
        {
            return string.Concat(startStr, DateRange.EnDashSeparator, endStr);
        }

        return UnquoteLiteral(fallbackPattern).Replace(PatternPlaceholders.First, startStr).Replace(PatternPlaceholders.Second, endStr);
    }

    /// <summary>
    /// Formats a date range using a simple fallback pattern.
    /// </summary>
    private static string FormatSimpleFallback(ref FormatterContext ctx, SysDateTime start, SysDateTime end)
    {
        var startStr = start.ToString(DateRange.NetFormats.GeneralShortTime, ctx.Culture);
        var endStr = end.ToString(DateRange.NetFormats.GeneralShortTime, ctx.Culture);
        var fallbackPattern = GetFallbackPattern(ref ctx);

        // Optimize common fallback pattern "{0} – {1}"
        if (ReferenceEquals(fallbackPattern, DateRange.DefaultFallbackPattern) ||
            fallbackPattern == DateRange.DefaultFallbackPattern)
        {
            return string.Concat(startStr, DateRange.EnDashSeparator, endStr);
        }

        return UnquoteLiteral(fallbackPattern).Replace(PatternPlaceholders.First, startStr).Replace(PatternPlaceholders.Second, endStr);
    }

    /// <summary>
    /// Gets the fallback pattern for interval formatting.
    /// </summary>
    private static string GetFallbackPattern(ref FormatterContext ctx)
    {
        var provider = ctx.CldrDataProvider;
        var locale = ctx.Locale;

        if (provider.TryGetLocaleData(locale, out var localeData) && localeData != null)
        {
            var intervalData = localeData.IntervalFormats;
            if (intervalData.HasData && !string.IsNullOrEmpty(intervalData.FallbackPattern))
            {
                return intervalData.FallbackPattern;
            }
        }

        // Optional Rh.MessageFormat.CldrData.DateRange package
        if (provider.TryGetDateRangeData(locale, out var packageData) && packageData.HasValue &&
            !string.IsNullOrEmpty(packageData.Value.FallbackPattern))
        {
            return packageData.Value.FallbackPattern;
        }

        return DateRange.DefaultFallbackPattern;
    }
}
