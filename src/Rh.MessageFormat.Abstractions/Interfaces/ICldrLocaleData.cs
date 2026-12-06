using Rh.MessageFormat.Abstractions.Models;

namespace Rh.MessageFormat.Abstractions.Interfaces;

/// <summary>
/// Provides access to CLDR data for a specific locale.
/// </summary>
public interface ICldrLocaleData
{
    /// <summary>
    /// Gets the plural category for the given number context.
    /// Compiled to C# if/else chains - no runtime parsing.
    /// </summary>
    /// <param name="ctx">The plural context containing number operands.</param>
    /// <returns>The plural category: "zero", "one", "two", "few", "many", or "other".</returns>
    string GetPluralCategory(PluralContext ctx);

    /// <summary>
    /// Gets the ordinal category for the given number context.
    /// Compiled to C# if/else chains - no runtime parsing.
    /// </summary>
    /// <param name="ctx">The plural context containing number operands.</param>
    /// <returns>The ordinal category: "zero", "one", "two", "few", "many", or "other".</returns>
    string GetOrdinalCategory(PluralContext ctx);

    /// <summary>
    /// Tries to get the ordinal suffix for the given category.
    /// </summary>
    /// <param name="category">The ordinal category (one, two, few, other).</param>
    /// <param name="suffix">The suffix if found (st, nd, rd, th for English).</param>
    /// <returns>True if a suffix was found, false otherwise.</returns>
    bool TryGetOrdinalSuffix(string category, out string suffix)
    {
        // Default implementation returns false - locales without ordinal suffixes
        suffix = string.Empty;
        return false;
    }

    /// <summary>
    /// Tries to get currency data for the specified currency code.
    /// </summary>
    /// <param name="code">The ISO 4217 currency code (e.g., "USD", "EUR").</param>
    /// <param name="data">The currency data if found.</param>
    /// <returns>True if the currency was found, false otherwise.</returns>
    bool TryGetCurrency(string code, out CurrencyData data);

    /// <summary>
    /// Gets the locale's standard CLDR currency format pattern, e.g. "¤#,##0.00" (en) or
    /// "#,##0.00\u00A0¤" (ru). ¤ marks the currency symbol. Null when not available.
    /// </summary>
    string? CurrencyPattern => null;

    /// <summary>
    /// Gets the locale's accounting currency pattern (CLDR <c>currencyFormats.accounting</c>),
    /// e.g. "¤#,##0.00;(¤#,##0.00)", or null when the locale data has none.
    /// </summary>
    string? AccountingCurrencyPattern => null;

    /// <summary>
    /// Gets the locale's standard percent pattern (CLDR <c>percentFormats.standard</c>),
    /// e.g. "#,##0%" or "#,##0\u00A0%", or null when the locale data has none.
    /// </summary>
    string? PercentPattern => null;

    /// <summary>
    /// Gets the locale's number range pattern (CLDR <c>miscPatterns.range</c>), e.g. "{0}–{1}",
    /// or null when the locale data has none.
    /// </summary>
    string? NumberRangePattern => null;

    /// <summary>
    /// Gets the plural category of a number range from the categories of its start and end
    /// (CLDR plural ranges), e.g. "one" and "other" give "other" in English.
    /// </summary>
    bool TryGetPluralRange(string start, string end, out string category)
    {
        category = string.Empty;
        return false;
    }

    /// <summary>
    /// Gets the locale's approximately sign (CLDR <c>symbols.approximatelySign</c>), e.g. "~" or "≈",
    /// or null when the locale data has none.
    /// </summary>
    string? ApproximatelySign => null;

    /// <summary>
    /// Gets a compact number pattern. The key is "{type}:{power of ten}:{plural category}", where
    /// type is "s" (decimal short), "l" (decimal long), "c" (currency short) or "a" (currency
    /// short for symbols that end with a letter), e.g. "s:1000:one" -> "0K". A pattern of "0" means
    /// the number is not abbreviated at that magnitude.
    /// </summary>
    bool TryGetCompactPattern(string key, out string pattern)
    {
        pattern = string.Empty;
        return false;
    }

    /// <summary>
    /// Tries to get the CLDR currency unit pattern (<c>unitPattern-count-{category}</c>) used to
    /// combine a formatted number with a long currency name, e.g. "{0} {1}" in English.
    /// {0} is the formatted number and {1} is the currency display name.
    /// </summary>
    /// <param name="category">The plural category of the formatted number (zero, one, two, few, many, other).</param>
    /// <param name="pattern">The pattern if found.</param>
    /// <returns>True if a pattern was found, false otherwise.</returns>
    bool TryGetCurrencyUnitPattern(string category, out string pattern)
    {
        pattern = string.Empty;
        return false;
    }

    /// <summary>
    /// Tries to get unit data for the specified unit identifier.
    /// Moved to optional Rh.MessageFormat.CldrData.Units package.
    /// </summary>
    /// <param name="unitId">The unit identifier (e.g., "length-meter", "duration-hour").</param>
    /// <param name="data">The unit data if found.</param>
    /// <returns>True if the unit was found, false otherwise.</returns>
    bool TryGetUnit(string unitId, out UnitData data)
    {
        data = default;
        return false;
    }

    /// <summary>
    /// Gets the date/time patterns for this locale.
    /// </summary>
    DatePatternData DatePatterns { get; }

    /// <summary>
    /// Gets the quarter format patterns for this locale.
    /// Returns empty data by default for backward compatibility.
    /// </summary>
    QuarterData Quarters => default;

    /// <summary>
    /// Gets the CLDR month names (Gregorian calendar) for this locale.
    /// Returns empty data by default for backward compatibility.
    /// </summary>
    MonthData Months => default;

    /// <summary>
    /// Gets the CLDR Gregorian calendar data of this locale: names, ICU patterns, <c>availableFormats</c>,
    /// hour cycle and day periods. Null when the locale data has none.
    /// </summary>
    CalendarData? Calendar => null;

    /// <summary>
    /// Gets the week configuration for this locale/region.
    /// Returns empty data by default for backward compatibility.
    /// </summary>
    WeekData WeekInfo => default;

    /// <summary>
    /// Gets the default numbering system for this locale (e.g., "latn", "beng", "arab").
    /// Returns "latn" by default for backward compatibility.
    /// </summary>
    string DefaultNumberingSystem => "latn";

    /// <summary>
    /// Tries to get list pattern data for the specified type.
    /// Moved to optional Rh.MessageFormat.CldrData.Lists package.
    /// </summary>
    /// <param name="type">The list type (e.g., "standard", "or", "unit").</param>
    /// <param name="data">The list pattern data if found.</param>
    /// <returns>True if the list pattern was found, false otherwise.</returns>
    bool TryGetListPattern(string type, out ListPatternData data)
    {
        data = default;
        return false;
    }

    /// <summary>
    /// Tries to get relative time data for the specified field and width.
    /// Moved to optional Rh.MessageFormat.CldrData.RelativeTime package.
    /// </summary>
    /// <param name="field">The field (e.g., "year", "month", "day", "hour", "minute", "second").</param>
    /// <param name="width">The width: "long" (default), "short", or "narrow".</param>
    /// <param name="data">The relative time data if found.</param>
    /// <returns>True if the relative time data was found, false otherwise.</returns>
    bool TryGetRelativeTime(string field, string width, out RelativeTimeData data)
    {
        data = default;
        return false;
    }

    /// <summary>
    /// Gets the interval format data for this locale.
    /// Moved to optional Rh.MessageFormat.CldrData.DateRange package.
    /// Returns default data for backward compatibility.
    /// </summary>
    IntervalFormatData IntervalFormats => default;

    /// <summary>
    /// Tries to get an interval pattern for the specified skeleton and greatest difference field.
    /// </summary>
    /// <param name="skeleton">The date/time skeleton (e.g., "yMMMd").</param>
    /// <param name="greatestDiff">The greatest difference field character ('y', 'M', 'd', 'H', 'm').</param>
    /// <param name="pattern">The interval pattern if found.</param>
    /// <returns>True if the pattern was found, false otherwise.</returns>
    bool TryGetIntervalPattern(string skeleton, char greatestDiff, out string pattern)
    {
        var data = IntervalFormats;
        if (data.Skeletons != null &&
            data.Skeletons.TryGetValue(skeleton, out var patterns) &&
            patterns.TryGetPattern(greatestDiff, out pattern))
        {
            return true;
        }
        pattern = string.Empty;
        return false;
    }
}