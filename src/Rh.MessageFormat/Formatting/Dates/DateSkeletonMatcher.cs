using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using Rh.MessageFormat.Abstractions.Models;

namespace Rh.MessageFormat.Formatting.Dates;

/// <summary>
/// Finds the pattern of a date skeleton as ICU's DateTimePatternGenerator does: "yMMMd" is "MMM d, y" in en and
/// "d. MMM y" in de, "jm" is "h:mm a" in en-US and "HH:mm" in de. The best <c>availableFormats</c> entry is
/// adjusted to the requested field widths; a skeleton with date and time fields joins the two patterns with the
/// locale's date-time format; a field no entry has is added with the locale's append items.
/// One matcher per <see cref="CalendarData"/>; patterns are cached by skeleton.
/// </summary>
internal sealed class DateSkeletonMatcher
{
    // Skeletons come from message patterns: keep at most this many per locale
    private const int MaxCachedSkeletons = 256;

    private const int FieldCount = CalendarData.FieldCount;
    private const int DateMask = (1 << 10) - 1;
    private const int TimeMask = ((1 << FieldCount) - 1) & ~DateMask;
    private const int ExtraFieldDistance = 0x10000;
    private const int MissingFieldDistance = 0x1000;

    private const int EraField = 0;
    private const int YearField = 1;
    private const int MonthField = 3;
    private const int WeekdayField = 6;
    private const int DayPeriodField = 10;
    private const int HourField = 11;
    private const int MinuteField = 12;
    private const int SecondField = 13;
    private const int FractionalSecondField = 14;
    private const int FractionMask = 1 << FractionalSecondField;
    private const int SecondAndFractionMask = (1 << SecondField) | FractionMask;

    private const string DefaultAppendItem = "{0} ├{2}: {1}┤";

    /// <summary>Single-field patterns ICU adds to every locale ("G", "y", "Q", …).</summary>
    private const string CanonicalItems = "GyQMwWEDFdaHmsSv";

    private static readonly ConditionalWeakTable<CalendarData, DateSkeletonMatcher> Matchers = new();

    private readonly CalendarData _calendar;
    private readonly List<Entry> _entries = new();
    private readonly ConcurrentDictionary<string, string> _patterns = new(StringComparer.Ordinal);
    private readonly string?[] _dateTimeStyles = new string?[4];
    private int _patternCount;

    private DateSkeletonMatcher(CalendarData calendar)
    {
        _calendar = calendar;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        // availableFormats first, then the style patterns and single fields where no entry has the skeleton
        foreach (var pair in calendar.AvailableFormats)
        {
            Add(Skeleton.Parse(pair.Key, fromPattern: false), pair.Value, seen);
        }

        foreach (var pattern in calendar.DateFormats)
        {
            Add(Skeleton.Parse(pattern, fromPattern: true), pattern, seen);
        }

        foreach (var pattern in calendar.TimeFormats)
        {
            Add(Skeleton.Parse(pattern, fromPattern: true), pattern, seen);
        }

        foreach (var c in CanonicalItems)
        {
            Add(Skeleton.Parse(c.ToString(), fromPattern: false), c.ToString(), seen);
        }
    }

    /// <summary>The matcher of a locale's calendar data.</summary>
    public static DateSkeletonMatcher For(CalendarData calendar)
    {
        if (Matchers.TryGetValue(calendar, out var matcher))
        {
            return matcher;
        }

        return Matchers.GetValue(calendar, static data => new DateSkeletonMatcher(data));
    }

    /// <summary>The pattern of a skeleton such as "yMMMd", "jm" or "MMMMEEEEd".</summary>
    public string GetPattern(string skeleton)
    {
        if (_patterns.TryGetValue(skeleton, out var pattern))
        {
            return pattern;
        }

        pattern = FindPattern(skeleton);
        if (Volatile.Read(ref _patternCount) < MaxCachedSkeletons && _patterns.TryAdd(skeleton, pattern))
        {
            Interlocked.Increment(ref _patternCount);
        }

        return pattern;
    }

    /// <summary>
    /// The date and time pattern of a style (0 full … 3 short): the style's date and time patterns joined
    /// with its date-time format.
    /// </summary>
    public string GetDateTimeStylePattern(int style)
    {
        return _dateTimeStyles[style] ??= Combine(_calendar.DateTimeFormats[style], _calendar.DateFormats[style],
            _calendar.TimeFormats[style]);
    }

    private void Add(Skeleton skeleton, string pattern, HashSet<string> seen)
    {
        if (skeleton.IsEmpty || !seen.Add(skeleton.Key))
        {
            return;
        }

        _entries.Add(new Entry(skeleton, pattern));
    }

    private string FindPattern(string skeleton)
    {
        var mapped = MapHourMetaCharacters(skeleton, out var usesCapJ);
        var requested = Skeleton.Parse(mapped, fromPattern: false);
        if (requested.IsEmpty)
        {
            return string.Empty;
        }

        var best = FindBest(requested, -1, out var missing, out var extra);
        if (best != null && missing == 0 && extra == 0)
        {
            return Adjust(best.Pattern, requested, best.Skeleton, usesCapJ, fixFraction: false);
        }

        var needed = requested.FieldMask;
        var datePattern = FindAppending(requested, needed & DateMask, usesCapJ);
        var timePattern = FindAppending(requested, needed & TimeMask, usesCapJ);
        if (datePattern.Length == 0)
        {
            return timePattern;
        }

        if (timePattern.Length == 0)
        {
            return datePattern;
        }

        return Combine(_calendar.DateTimeFormats[DateTimeStyle(requested)], datePattern, timePattern);
    }

    /// <summary>The date-time format ICU joins with: full with a wide month and a weekday, long, medium, short.</summary>
    private static int DateTimeStyle(Skeleton requested)
    {
        var monthLength = requested.BaseLengths[MonthField];
        if (monthLength == 4)
        {
            return requested.Types[WeekdayField] != 0 ? 0 : 1;
        }

        return monthLength == 3 ? 2 : 3;
    }

    private static string Combine(string dateTimeFormat, string datePattern, string timePattern)
    {
        if (string.IsNullOrEmpty(dateTimeFormat))
        {
            return datePattern + " " + timePattern;
        }

        return dateTimeFormat.Replace("{1}", datePattern).Replace("{0}", timePattern);
    }

    /// <summary>
    /// "j" is the locale's preferred hour ("h" with a day period in en-US, "H" in de), "C" its first allowed one
    /// ("hB" is "h" with "B"), "J" the preferred hour without a day period.
    /// </summary>
    private string MapHourMetaCharacters(string skeleton, out bool usesCapJ)
    {
        usesCapJ = false;
        if (skeleton.IndexOfAny(HourMetaCharacters) < 0)
        {
            return skeleton;
        }

        var sb = new StringBuilder(skeleton.Length + 4);
        for (var i = 0; i < skeleton.Length; i++)
        {
            var c = skeleton[i];
            if (c == 'J')
            {
                sb.Append('H');
                usesCapJ = true;
                continue;
            }

            if (c != 'j' && c != 'C')
            {
                sb.Append(c);
                continue;
            }

            var extra = 0;
            while (i + 1 < skeleton.Length && skeleton[i + 1] == c)
            {
                extra++;
                i++;
            }

            var hourLength = 1 + (extra & 1);
            var dayPeriodLength = extra < 2 ? 1 : 3 + (extra >> 1);
            var hourChar = _calendar.PreferredHour;
            var dayPeriodChar = 'a';
            if (c == 'C' && _calendar.AllowedHours.Length > 0 && _calendar.AllowedHours[0].Length > 0)
            {
                var allowed = _calendar.AllowedHours[0];
                hourChar = allowed[0];
                if (allowed.Length > 1)
                {
                    dayPeriodChar = allowed[1];
                }
            }

            if (hourChar == 'H' || hourChar == 'k')
            {
                dayPeriodLength = 0;
            }

            sb.Append(dayPeriodChar, dayPeriodLength);
            sb.Append(hourChar, hourLength);
        }

        return sb.ToString();
    }

    private static readonly char[] HourMetaCharacters = { 'j', 'J', 'C' };

    /// <summary>The entry closest to the requested fields in <paramref name="includeMask"/>.</summary>
    private Entry? FindBest(Skeleton requested, int includeMask, out int missing, out int extra)
    {
        Entry? best = null;
        var bestDistance = int.MaxValue;
        missing = 0;
        extra = 0;

        foreach (var entry in _entries)
        {
            var distance = Distance(requested, entry.Skeleton, includeMask, out var entryMissing, out var entryExtra);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = entry;
                missing = entryMissing;
                extra = entryExtra;
                if (distance == 0)
                {
                    break;
                }
            }
        }

        return best;
    }

    private static int Distance(Skeleton requested, Skeleton other, int includeMask, out int missing, out int extra)
    {
        var result = 0;
        missing = 0;
        extra = 0;
        for (var i = 0; i < FieldCount; i++)
        {
            var mine = (includeMask & (1 << i)) == 0 ? 0 : requested.Types[i];
            var theirs = other.Types[i];
            if (mine == theirs)
            {
                continue;
            }

            if (mine == 0)
            {
                result += ExtraFieldDistance;
                extra |= 1 << i;
            }
            else if (theirs == 0)
            {
                result += MissingFieldDistance;
                missing |= 1 << i;
            }
            else
            {
                result += Math.Abs(mine - theirs);
            }
        }

        return result;
    }

    /// <summary>
    /// The pattern of the requested fields in <paramref name="fields"/>; fields no entry has are added one by one
    /// with the locale's append items ("{0} ({2}: {1})").
    /// </summary>
    private string FindAppending(Skeleton requested, int fields, bool usesCapJ)
    {
        if (fields == 0)
        {
            return string.Empty;
        }

        var best = FindBest(requested, fields, out var missing, out _);
        if (best == null)
        {
            return string.Empty;
        }

        var result = Adjust(best.Pattern, requested, best.Skeleton, usesCapJ, fixFraction: false);
        var specified = best.Skeleton;
        while (missing != 0)
        {
            // Fractional seconds missing next to found seconds: "ss.SSS"
            if ((missing & SecondAndFractionMask) == FractionMask && (fields & SecondAndFractionMask) == SecondAndFractionMask)
            {
                result = Adjust(result, requested, specified, usesCapJ, fixFraction: true);
                missing &= ~FractionMask;
                continue;
            }

            var starting = missing;
            var next = FindBest(requested, missing, out missing, out _);
            if (next == null || missing == starting)
            {
                break;
            }

            var part = Adjust(next.Pattern, requested, next.Skeleton, usesCapJ, fixFraction: false);
            var top = TopBit(starting & ~missing);
            var item = _calendar.AppendItems.Length > top ? _calendar.AppendItems[top] : null;
            var name = _calendar.FieldNames.Length > top ? _calendar.FieldNames[top] : null;
            result = (item ?? DefaultAppendItem)
                .Replace("{0}", result)
                .Replace("{1}", part)
                .Replace("{2}", "'" + name + "'");
            specified = next.Skeleton;
        }

        return result;
    }

    private static int TopBit(int mask)
    {
        var top = 0;
        while ((mask >>= 1) != 0)
        {
            top++;
        }

        return top;
    }

    /// <summary>
    /// Adjusts the fields of a found pattern to the request, as ICU's adjustFieldTypes: a field takes the requested
    /// width unless the entry's skeleton already had it or the entry writes a number where text was asked (or the
    /// reverse); hours, minutes and seconds keep the pattern's width; month, weekday and hour keep the pattern's
    /// letter ("LLL" stays stand-alone).
    /// </summary>
    private string Adjust(string pattern, Skeleton requested, Skeleton? specified, bool usesCapJ, bool fixFraction)
    {
        var sb = new StringBuilder(pattern.Length + 8);
        var i = 0;
        while (i < pattern.Length)
        {
            var c = pattern[i];
            if (c == '\'')
            {
                var end = SkipQuoted(pattern, i);
                sb.Append(pattern, i, end - i);
                i = end;
                continue;
            }

            if (!IcuDateFormatter.IsPatternLetter(c))
            {
                sb.Append(c);
                i++;
                continue;
            }

            var length = 1;
            while (i + length < pattern.Length && pattern[i + length] == c)
            {
                length++;
            }

            i += length;
            var row = FieldRow.Find(c, length);
            if (row == null || requested.Types[row.Field] == 0)
            {
                sb.Append(c, length);
                continue;
            }

            var field = row.Field;
            var requestedChar = requested.Chars[field];
            var requestedLength = requested.Lengths[field];
            if (requestedChar == 'E' && requestedLength < 3)
            {
                requestedLength = 3;
            }

            var adjustedLength = requestedLength;
            if (field == HourField || field == MinuteField || field == SecondField)
            {
                adjustedLength = length;
            }
            else if (specified != null && requestedChar != 'c' && requestedChar != 'e')
            {
                var specifiedLength = specified.Lengths[field];
                var patternNumeric = row.Type > 0;
                var specifiedNumeric = specified.Types[field] > 0;
                if (specifiedLength == requestedLength || patternNumeric != specifiedNumeric)
                {
                    adjustedLength = length;
                }
            }

            var adjustedChar = field != HourField && field != MonthField && field != WeekdayField &&
                               (field != YearField || requestedChar == 'Y')
                ? requestedChar
                : c;
            if (adjustedChar == 'E' && adjustedLength < 3)
            {
                adjustedChar = 'e';
            }

            if (field == HourField)
            {
                adjustedChar = AdjustHourChar(adjustedChar, requestedChar, usesCapJ);
            }

            sb.Append(adjustedChar, adjustedLength);
            if (fixFraction && field == SecondField)
            {
                sb.Append('.');
                sb.Append('S', Math.Max(1, requested.Lengths[FractionalSecondField]));
            }
        }

        return sb.ToString();
    }

    /// <summary>The hour letter of the locale's hour cycle: "h" is "K" where the locale counts 0–11, and so on.</summary>
    private char AdjustHourChar(char patternChar, char requestedChar, bool usesCapJ)
    {
        var preferred = _calendar.PreferredHour;
        if (usesCapJ || requestedChar == preferred)
        {
            return preferred;
        }

        return (requestedChar, preferred) switch
        {
            ('h', 'K') => 'K',
            ('H', 'k') => 'k',
            ('k', 'H') => 'H',
            ('K', 'h') => 'h',
            _ => patternChar
        };
    }

    private static int SkipQuoted(string pattern, int start)
    {
        var i = start + 1;
        if (i < pattern.Length && pattern[i] == '\'')
        {
            return i + 1;
        }

        while (i < pattern.Length)
        {
            if (pattern[i] == '\'')
            {
                if (i + 1 < pattern.Length && pattern[i + 1] == '\'')
                {
                    i += 2;
                    continue;
                }

                return i + 1;
            }

            i++;
        }

        return i;
    }

    private sealed class Entry
    {
        public Entry(Skeleton skeleton, string pattern)
        {
            Skeleton = skeleton;
            Pattern = pattern;
        }

        public Skeleton Skeleton { get; }

        public string Pattern { get; }
    }

    /// <summary>
    /// The fields of a skeleton: for each ICU field its letter, length and type (numeric types grow with the
    /// length; text types are negative), as ICU's DateTimeMatcher keeps them.
    /// </summary>
    private sealed class Skeleton
    {
        public readonly char[] Chars = new char[FieldCount];
        public readonly int[] Lengths = new int[FieldCount];
        public readonly int[] BaseLengths = new int[FieldCount];
        public readonly int[] Types = new int[FieldCount];

        public bool IsEmpty => FieldMask == 0;

        public int FieldMask { get; private set; }

        /// <summary>The fields as a canonical string, to find duplicate entries.</summary>
        public string Key { get; private set; } = string.Empty;

        public static Skeleton Parse(string text, bool fromPattern)
        {
            var skeleton = new Skeleton();
            var i = 0;
            while (i < text.Length)
            {
                var c = text[i];
                if (fromPattern && c == '\'')
                {
                    i = SkipQuoted(text, i);
                    continue;
                }

                if (!IcuDateFormatter.IsPatternLetter(c))
                {
                    i++;
                    continue;
                }

                var length = 1;
                while (i + length < text.Length && text[i + length] == c)
                {
                    length++;
                }

                i += length;
                var row = FieldRow.Find(c, length);
                if (row != null)
                {
                    skeleton.Set(row.Field, c, length, row);
                }
            }

            skeleton.ApplyDayPeriodRule();
            skeleton.BuildKey();
            return skeleton;
        }

        private void Set(int field, char c, int length, FieldRow row)
        {
            Chars[field] = c;
            Lengths[field] = length;
            BaseLengths[field] = row.MinLength;
            Types[field] = row.Type > 0 ? row.Type + length : row.Type;
            FieldMask |= 1 << field;
        }

        /// <summary>A 12-hour clock gets the default day period "a"; a 24-hour clock drops its day period.</summary>
        private void ApplyDayPeriodRule()
        {
            if (Types[HourField] == 0)
            {
                return;
            }

            var hour = Chars[HourField];
            if (hour == 'h' || hour == 'K')
            {
                if (Types[DayPeriodField] == 0)
                {
                    Set(DayPeriodField, 'a', 1, FieldRow.Find('a', 1)!);
                }

                return;
            }

            if (Types[DayPeriodField] != 0)
            {
                Chars[DayPeriodField] = default;
                Lengths[DayPeriodField] = 0;
                BaseLengths[DayPeriodField] = 0;
                Types[DayPeriodField] = 0;
                FieldMask &= ~(1 << DayPeriodField);
            }
        }

        private void BuildKey()
        {
            var sb = new StringBuilder();
            for (var field = EraField; field < FieldCount; field++)
            {
                if (Types[field] != 0)
                {
                    sb.Append(Chars[field], Lengths[field]);
                }
            }

            Key = sb.ToString();
        }
    }

    /// <summary>A row of ICU's field table: a letter from a length gives a field and a type.</summary>
    private sealed class FieldRow
    {
        private const int Numeric = 0x100;
        private const int Delta = 0x10;
        private const int Narrow = -0x101;
        private const int Shorter = -0x102;
        private const int Short = -0x103;
        private const int Long = -0x104;

        private static readonly FieldRow[] Rows =
        {
            new('G', 0, Short, 1), new('G', 0, Long, 4), new('G', 0, Narrow, 5),
            new('y', 1, Numeric, 1), new('Y', 1, Numeric + Delta, 1), new('u', 1, Numeric + 2 * Delta, 1),
            new('r', 1, Numeric + 3 * Delta, 1), new('U', 1, Short, 1), new('U', 1, Long, 4), new('U', 1, Narrow, 5),
            new('Q', 2, Numeric, 1), new('Q', 2, Short, 3), new('Q', 2, Long, 4), new('Q', 2, Narrow, 5),
            new('q', 2, Numeric + Delta, 1), new('q', 2, Short - Delta, 3), new('q', 2, Long - Delta, 4),
            new('q', 2, Narrow - Delta, 5),
            new('M', 3, Numeric, 1), new('M', 3, Short, 3), new('M', 3, Long, 4), new('M', 3, Narrow, 5),
            new('L', 3, Numeric + Delta, 1), new('L', 3, Short - Delta, 3), new('L', 3, Long - Delta, 4),
            new('L', 3, Narrow - Delta, 5), new('l', 3, Numeric + Delta, 1),
            new('w', 4, Numeric, 1), new('W', 5, Numeric, 1),
            new('E', 6, Short, 1), new('E', 6, Long, 4), new('E', 6, Narrow, 5), new('E', 6, Shorter, 6),
            new('c', 6, Numeric + 2 * Delta, 1), new('c', 6, Short - 2 * Delta, 3), new('c', 6, Long - 2 * Delta, 4),
            new('c', 6, Narrow - 2 * Delta, 5), new('c', 6, Shorter - 2 * Delta, 6),
            new('e', 6, Numeric + Delta, 1), new('e', 6, Short - Delta, 3), new('e', 6, Long - Delta, 4),
            new('e', 6, Narrow - Delta, 5), new('e', 6, Shorter - Delta, 6),
            new('d', 9, Numeric, 1), new('g', 9, Numeric + Delta, 1),
            new('D', 7, Numeric, 1), new('F', 8, Numeric, 1),
            new('a', 10, Short, 1), new('a', 10, Long, 4), new('a', 10, Narrow, 5),
            new('b', 10, Short - Delta, 1), new('b', 10, Long - Delta, 4), new('b', 10, Narrow - Delta, 5),
            new('B', 10, Short - 3 * Delta, 1), new('B', 10, Long - 3 * Delta, 4), new('B', 10, Narrow - 3 * Delta, 5),
            new('H', 11, Numeric + 10 * Delta, 1), new('k', 11, Numeric + 11 * Delta, 1),
            new('h', 11, Numeric, 1), new('K', 11, Numeric + Delta, 1),
            new('m', 12, Numeric, 1), new('s', 13, Numeric, 1), new('A', 13, Numeric + Delta, 1),
            new('S', 14, Numeric, 1),
            new('v', 15, Short - 2 * Delta, 1), new('v', 15, Long - 2 * Delta, 4),
            new('z', 15, Short, 1), new('z', 15, Long, 4),
            new('Z', 15, Narrow - Delta, 1), new('Z', 15, Long - Delta, 4), new('Z', 15, Short - Delta, 5),
            new('O', 15, Short - Delta, 1), new('O', 15, Long - Delta, 4),
            new('V', 15, Short - Delta, 1), new('V', 15, Long - Delta, 2), new('V', 15, Long - 1 - Delta, 3),
            new('V', 15, Long - 2 - Delta, 4),
            new('X', 15, Narrow - Delta, 1), new('X', 15, Short - Delta, 2), new('X', 15, Long - Delta, 4),
            new('x', 15, Narrow - Delta, 1), new('x', 15, Short - Delta, 2), new('x', 15, Long - Delta, 4)
        };

        private FieldRow(char letter, int field, int type, int minLength)
        {
            Letter = letter;
            Field = field;
            Type = type;
            MinLength = minLength;
        }

        public char Letter { get; }

        public int Field { get; }

        public int Type { get; }

        public int MinLength { get; }

        /// <summary>The last row of the letter whose minimum length the length reaches, as ICU's getCanonicalIndex.</summary>
        public static FieldRow? Find(char letter, int length)
        {
            FieldRow? best = null;
            foreach (var row in Rows)
            {
                if (row.Letter != letter)
                {
                    if (best != null)
                    {
                        break;
                    }

                    continue;
                }

                if (best == null || row.MinLength <= length)
                {
                    best = row;
                }
            }

            return best;
        }
    }
}
