using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Rh.MessageFormat.Formatting.Duration;
using Rh.MessageFormat.Formatting.Formatters;
using Rh.MessageFormat.Formatting.Numbers;
using Rh.MessageFormat.Pools;
using static Rh.MessageFormat.Constants;
using static Rh.MessageFormat.Constants.List;

namespace Rh.MessageFormat.Ast.Elements;

/// <summary>
/// Duration display style.
/// </summary>
internal enum DurationStyle
{
    /// <summary>
    /// Long format: "1 hour, 30 minutes"
    /// </summary>
    Long,

    /// <summary>
    /// Short format: "1 hr, 30 min"
    /// </summary>
    Short,

    /// <summary>
    /// Narrow format: "1h 30m"
    /// </summary>
    Narrow,

    /// <summary>
    /// Timer format: "1:30:00"
    /// </summary>
    Timer
}

/// <summary>
/// Represents a duration format element: {d, duration} or {d, duration, style}
/// Formats TimeSpan, double (seconds), or ISO 8601 duration strings to localized human-readable strings.
/// The long, short and narrow styles use the locale's CLDR duration units and unit list pattern, as ICU's
/// MeasureFormat does ("1 hour, 30 minutes", "1 Stunde, 30 Minuten"); a negative duration shows its sign on
/// the first unit.
/// </summary>
internal sealed class DurationElement : MessageElement
{
    private static readonly string[] UnitOrder =
    {
        DurationUnitFormat.Units.YEAR, DurationUnitFormat.Units.MONTH, DurationUnitFormat.Units.DAY,
        DurationUnitFormat.Units.HOUR, DurationUnitFormat.Units.MINUTE, DurationUnitFormat.Units.SECOND
    };

    // The keys of the CLDR duration units, in UnitOrder
    private static readonly string[] UnitKeys =
    {
        Units.DurationPrefix + DurationUnitFormat.Units.YEAR, Units.DurationPrefix + DurationUnitFormat.Units.MONTH,
        Units.DurationPrefix + DurationUnitFormat.Units.DAY, Units.DurationPrefix + DurationUnitFormat.Units.HOUR,
        Units.DurationPrefix + DurationUnitFormat.Units.MINUTE, Units.DurationPrefix + DurationUnitFormat.Units.SECOND
    };

    private const string DefaultTemplate = Constants.Duration.DefaultTemplate;
    private const int SecondIndex = 5;
    private const int SecondsPerMinute = 60;
    private const int SecondsPerHour = 3600;
    private const int TimerDigits = Constants.Duration.UnitFormat.TimerDigits;

    // The formatted units of one call, reused on the thread; formatting a unit never formats another duration
    [ThreadStatic] private static List<string>? _items;

    private readonly string _variable;
    private readonly DurationStyle _style;
    private readonly string? _customFormat;

    // The template split into literals (Unit == null) and unit placeholders
    private readonly (string? Unit, string Text)[] _segments;

    public DurationElement(string variable, DurationStyle style, SourceSpan location)
        : base(location)
    {
        _variable = variable;
        _style = style;
        _customFormat = null;
        _segments = ParseTemplate(DefaultTemplate);
    }

    public DurationElement(string variable, string customFormat, SourceSpan location)
        : base(location)
    {
        _variable = variable;
        _style = DurationStyle.Long;
        _customFormat = customFormat;
        _segments = ParseTemplate(customFormat);
    }

    public string Variable => _variable;

    public DurationStyle Style => _style;

    public string? CustomFormat => _customFormat;

    public override ElementType Type => ElementType.Duration;

    public override void Format(ref FormatterContext ctx, StringBuilder output)
    {
        var seconds = ConvertToSeconds(ctx.GetValue(_variable));

        if (_style == DurationStyle.Timer)
        {
            AppendTimer(seconds, ref ctx, output);
            return;
        }

        var width = _style switch
        {
            DurationStyle.Short => Styles.Short,
            DurationStyle.Narrow => Styles.Narrow,
            _ => Styles.Long
        };

        var negative = seconds < 0;
        Span<long> buckets = stackalloc long[UnitOrder.Length];
        buckets.Clear();
        SplitInBuckets(Math.Abs(seconds), buckets);

        if (_customFormat == null)
        {
            AppendList(buckets, negative, width, ref ctx, output);
        }
        else
        {
            output.Append(FormatTemplate(buckets, negative, width, ref ctx));
        }
    }

    /// <summary>
    /// The timer style, "h:mm:ss" as in ICU: hours are not padded, a negative duration has the sign in front.
    /// </summary>
    private static void AppendTimer(double seconds, ref FormatterContext ctx, StringBuilder output)
    {
        var start = output.Length;
        if (seconds < 0)
        {
            output.Append(ctx.Culture.NumberFormat.NegativeSign);
            seconds = -seconds;
        }

        var total = (long)seconds;
        AppendPadded(output, total / SecondsPerHour, 1);
        output.Append(Constants.Duration.TimerSeparator);
        AppendPadded(output, total % SecondsPerHour / SecondsPerMinute, TimerDigits);
        output.Append(Constants.Duration.TimerSeparator);
        AppendPadded(output, total % SecondsPerMinute, TimerDigits);
        ctx.TransformDigits(output, start);
    }

    private static void AppendPadded(StringBuilder output, long value, int minDigits)
    {
        Span<char> digits = stackalloc char[20];
        value.TryFormat(digits, out var length, provider: CultureInfo.InvariantCulture);
        output.Append(Constants.Numbers.Symbols.RequiredDigit, Math.Max(0, minDigits - length));
        output.Append(digits.Slice(0, length));
    }

    /// <summary>
    /// The non-zero units joined with the locale's unit list pattern; "0 seconds" for a zero duration.
    /// </summary>
    private void AppendList(scoped ReadOnlySpan<long> buckets, bool negative, string width, ref FormatterContext ctx,
        StringBuilder output)
    {
        var items = _items ??= new List<string>(UnitOrder.Length);
        items.Clear();
        try
        {
            for (var i = 0; i < UnitOrder.Length; i++)
            {
                if (buckets[i] != 0 && HasUnit(UnitOrder[i]))
                {
                    items.Add(FormatUnit(i, buckets[i], negative && items.Count == 0, width, ref ctx));
                }
            }

            if (items.Count == 0)
            {
                output.Append(FormatUnit(LowestUnit(), 0, false, width, ref ctx));
                return;
            }

            var listWidth = width switch
            {
                Styles.Short => WidthTypes.Short,
                Styles.Narrow => WidthTypes.Narrow,
                _ => WidthTypes.Long
            };

            var patterns = ListPatternMetadata.GetPatterns(ref ctx, StyleTypes.Unit, listWidth);
            ListElement.AppendJoined(output, patterns, items);
        }
        finally
        {
            items.Clear();
        }
    }

    /// <summary>
    /// A custom template ("{hours}:{minutes}"): zero units are left out and the whitespace around them collapses.
    /// </summary>
    private string FormatTemplate(scoped ReadOnlySpan<long> buckets, bool negative, string width, ref FormatterContext ctx)
    {
        var parts = new List<(bool IsLiteral, string Text)>(_segments.Length);
        var signShown = false;

        foreach (var (unit, text) in _segments)
        {
            if (unit == null)
            {
                parts.Add((true, text));
                continue;
            }

            var index = Array.IndexOf(UnitOrder, unit);
            var value = buckets[index];
            if (value != 0)
            {
                parts.Add((false, FormatUnit(index, value, negative && !signShown, width, ref ctx)));
                signShown = true;
            }
        }

        var sb = StringBuilderPool.Get();
        try
        {
            var previousBlank = true;
            var pendingBlank = string.Empty;
            var anyValue = false;

            foreach (var (isLiteral, text) in parts)
            {
                if (isLiteral && string.IsNullOrWhiteSpace(text))
                {
                    if (!previousBlank)
                    {
                        pendingBlank = text;
                        previousBlank = true;
                    }
                    continue;
                }

                sb.Append(pendingBlank);
                pendingBlank = string.Empty;
                sb.Append(text);
                previousBlank = false;
                anyValue |= !isLiteral;
            }

            if (!anyValue)
            {
                return FormatUnit(LowestUnit(), 0, false, width, ref ctx);
            }

            return sb.ToString();
        }
        finally
        {
            StringBuilderPool.Return(sb);
        }
    }

    /// <summary>
    /// Formats one unit with the locale's CLDR pattern ("{0} hours"), or English names without CLDR data.
    /// </summary>
    private static string FormatUnit(int unitIndex, long value, bool negative, string width, ref FormatterContext ctx)
    {
        var unit = UnitOrder[unitIndex];
        var quantity = DecimalQuantity.FromLong(negative ? -value : value);
        var operands = quantity.ToPluralOperands(0);
        var number = NumberElement.FormatInteger(quantity, ref ctx);
        quantity.Release();

        if (UnitMetadata.TryGetUnitPattern(ref ctx, UnitKeys[unitIndex], width, operands, out var pattern))
        {
            return pattern.Replace(Placeholders.First, number);
        }

        return GetEnglishPattern(unit, value == 1, width).Replace(Placeholders.First, number);
    }

    private static string GetEnglishPattern(string unit, bool one, string width)
    {
        return width switch
        {
            Styles.Narrow => unit switch
            {
                DurationUnitFormat.Units.YEAR => Constants.Duration.FallbackPatterns.NarrowYear,
                DurationUnitFormat.Units.MONTH => Constants.Duration.FallbackPatterns.NarrowMonth,
                DurationUnitFormat.Units.DAY => Constants.Duration.FallbackPatterns.NarrowDay,
                DurationUnitFormat.Units.HOUR => Constants.Duration.FallbackPatterns.NarrowHour,
                DurationUnitFormat.Units.MINUTE => Constants.Duration.FallbackPatterns.NarrowMinute,
                _ => Constants.Duration.FallbackPatterns.NarrowSecond
            },
            Styles.Short => unit switch
            {
                DurationUnitFormat.Units.YEAR => one ? Constants.Duration.FallbackPatterns.ShortYear : Constants.Duration.FallbackPatterns.ShortYears,
                DurationUnitFormat.Units.MONTH => one ? Constants.Duration.FallbackPatterns.ShortMonth : Constants.Duration.FallbackPatterns.ShortMonths,
                DurationUnitFormat.Units.DAY => one ? Constants.Duration.FallbackPatterns.ShortDay : Constants.Duration.FallbackPatterns.ShortDays,
                DurationUnitFormat.Units.HOUR => Constants.Duration.FallbackPatterns.ShortHour,
                DurationUnitFormat.Units.MINUTE => Constants.Duration.FallbackPatterns.ShortMinute,
                _ => Constants.Duration.FallbackPatterns.ShortSecond
            },
            _ => one
                ? Constants.Duration.FallbackPatterns.LongPrefix + unit
                : string.Concat(Constants.Duration.FallbackPatterns.LongPrefix, unit, Constants.Duration.FallbackPatterns.PluralSuffix)
        };
    }

    private bool HasUnit(string unit)
    {
        foreach (var (segmentUnit, _) in _segments)
        {
            if (segmentUnit == unit)
            {
                return true;
            }
        }
        return false;
    }

    private int LowestUnit()
    {
        for (var i = UnitOrder.Length - 1; i >= 0; i--)
        {
            if (HasUnit(UnitOrder[i]))
            {
                return i;
            }
        }
        return SecondIndex;
    }

    /// <summary>
    /// Splits a non-negative number of seconds into the units the template uses, largest first.
    /// Units the template leaves out carry into the next smaller one.
    /// </summary>
    private void SplitInBuckets(double seconds, Span<long> buckets)
    {
        for (var i = 0; i < UnitOrder.Length; i++)
        {
            if (!HasUnit(UnitOrder[i]))
            {
                continue;
            }

            var unitSeconds = DurationUnitFormat.SecondsIn.Get(UnitOrder[i]);
            buckets[i] = (long)(seconds / unitSeconds);
            seconds %= unitSeconds;
        }
    }

    private static (string? Unit, string Text)[] ParseTemplate(string template)
    {
        var segments = new List<(string?, string)>();
        var literal = new StringBuilder();
        var pos = 0;

        while (pos < template.Length)
        {
            if (template[pos] == '{')
            {
                var close = template.IndexOf('}', pos + 1);
                if (close > pos)
                {
                    var unit = NormalizeUnit(template.Substring(pos + 1, close - pos - 1));
                    if (unit != null)
                    {
                        if (literal.Length > 0)
                        {
                            segments.Add((null, literal.ToString()));
                            literal.Clear();
                        }
                        segments.Add((unit, string.Empty));
                        pos = close + 1;
                        continue;
                    }
                }
            }

            literal.Append(template[pos]);
            pos++;
        }

        if (literal.Length > 0)
        {
            segments.Add((null, literal.ToString()));
        }

        return segments.ToArray();
    }

    private static string? NormalizeUnit(string name)
    {
        return name.ToLowerInvariant() switch
        {
            DurationUnitFormat.Units.SECOND or Constants.Duration.PluralNames.Seconds => DurationUnitFormat.Units.SECOND,
            DurationUnitFormat.Units.MINUTE or Constants.Duration.PluralNames.Minutes => DurationUnitFormat.Units.MINUTE,
            DurationUnitFormat.Units.HOUR or Constants.Duration.PluralNames.Hours => DurationUnitFormat.Units.HOUR,
            DurationUnitFormat.Units.DAY or Constants.Duration.PluralNames.Days => DurationUnitFormat.Units.DAY,
            DurationUnitFormat.Units.MONTH or Constants.Duration.PluralNames.Months => DurationUnitFormat.Units.MONTH,
            DurationUnitFormat.Units.YEAR or Constants.Duration.PluralNames.Years => DurationUnitFormat.Units.YEAR,
            _ => null
        };
    }

    private static double ConvertToSeconds(object? value)
    {
        return value switch
        {
            null => 0,
            TimeSpan ts => ts.TotalSeconds,
            double d => d,
            float f => f,
            decimal m => (double)m,
            int i => i,
            long l => l,
            short s => s,
            byte b => b,
            sbyte sb => sb,
            uint ui => ui,
            ulong ul => ul,
            ushort us => us,
            string str => ParseDurationString(str),
            IFormattable formattable => double.TryParse(formattable.ToString(null, CultureInfo.InvariantCulture),
                NumberStyles.Float, CultureInfo.InvariantCulture, out var result) ? result : 0,
            _ => double.TryParse(value.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0
        };
    }

    private static double ParseDurationString(string str)
    {
        // Try parsing as ISO 8601 duration (e.g., "PT1H30M")
        if (ISODurationFormatter.TryParseToSeconds(str, out var seconds))
        {
            return seconds;
        }

        // Try parsing as plain number of seconds, independent of the current culture
        if (double.TryParse(str, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
        {
            return result;
        }

        return 0;
    }
}
