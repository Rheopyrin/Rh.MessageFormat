using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using Rh.MessageFormat.Abstractions.Interfaces;
using Rh.MessageFormat.Abstractions.Models;
using Rh.MessageFormat.Ast.Elements;
using Rh.MessageFormat.Formatting.Skeletons;
using Rh.MessageFormat.Formatting.Spellout;

namespace Rh.MessageFormat.Formatting.Formatters;

/// <summary>
/// Gives RBNF rules the formatter's locale: digits written with the locale's CLDR number symbols
/// ("=#,##0=" is "2.000.000" in de) and the locale's plural rules. Created once per
/// <see cref="MessageFormatter"/> and passed to every formatting context.
/// </summary>
internal sealed class RbnfFormatHost : IRbnfFormatHost
{
    private static readonly IReadOnlyDictionary<string, object?> NoArgs = new Dictionary<string, object?>();
    private static readonly ConcurrentDictionary<string, NumberFormatOptions> Patterns = new(StringComparer.Ordinal);

    private readonly CultureInfo _culture;
    private readonly string _locale;
    private readonly string? _fallbackLocale;
    private readonly ICldrDataProvider _provider;
    private readonly PluralRuleDelegate _pluralizer;
    private readonly OrdinalRuleDelegate _ordinalizer;
    private readonly string? _localeDigits;

    public RbnfFormatHost(CultureInfo culture, string locale, string? fallbackLocale, ICldrDataProvider provider,
        PluralRuleDelegate pluralizer, OrdinalRuleDelegate ordinalizer, string? localeDigits)
    {
        _culture = culture;
        _locale = locale;
        _fallbackLocale = fallbackLocale;
        _provider = provider;
        _pluralizer = pluralizer;
        _ordinalizer = ordinalizer;
        _localeDigits = localeDigits;
    }

    public string FormatNumber(double value, string pattern)
    {
        var options = Patterns.GetOrAdd(pattern, ParsePattern);
        var ctx = new FormatterContext(NoArgs, _culture, _locale, _fallbackLocale, _provider, _pluralizer, _ordinalizer, this,
            _localeDigits);
        return NumberSkeletonFormatter.Format(value, options, ref ctx);
    }

    public string SelectPlural(double value, bool ordinal)
    {
        var operands = new PluralContext(value);
        return ordinal ? _ordinalizer(operands) : _pluralizer(operands);
    }

    /// <summary>
    /// Reads a decimal pattern of an RBNF rule: "#,##0.##" groups by three and shows up to two fraction digits,
    /// "#,##,##0" groups as the locale does, "0.0" always shows one fraction digit and "#,##0." the decimal separator.
    /// </summary>
    internal static NumberFormatOptions ParsePattern(string pattern)
    {
        var dot = pattern.IndexOf('.');
        var integerPart = dot < 0 ? pattern : pattern.Substring(0, dot);
        var fractionPart = dot < 0 ? string.Empty : pattern.Substring(dot + 1);

        var minFraction = 0;
        var maxFraction = 0;
        foreach (var c in fractionPart)
        {
            if (c == '0')
            {
                minFraction++;
                maxFraction++;
            }
            else if (c == '#')
            {
                maxFraction++;
            }
        }

        var minInteger = 0;
        foreach (var c in integerPart)
        {
            if (c == '0')
            {
                minInteger++;
            }
        }

        return new NumberFormatOptions
        {
            MinimumIntegerDigits = Math.Max(minInteger, 1),
            Precision = new NumberPrecision { Kind = PrecisionKind.Fraction, MinFraction = minFraction, MaxFraction = maxFraction },
            DecimalAlways = dot >= 0 && fractionPart.Length == 0,
            Grouping = GetGrouping(integerPart)
        };
    }

    private static GroupingStrategy GetGrouping(string integerPart)
    {
        var last = integerPart.LastIndexOf(',');
        if (last < 0)
        {
            return GroupingStrategy.Off;
        }

        var primary = integerPart.Length - last - 1;
        var previous = integerPart.LastIndexOf(',', last - 1 < 0 ? 0 : last - 1);
        var secondary = previous < 0 || previous == last ? primary : last - previous - 1;

        // "#,##0" groups by three; "#,##,##0" as the locale does (hi: 10,00,000)
        return primary == 3 && secondary == 3 ? GroupingStrategy.Thousands : GroupingStrategy.Always;
    }
}
