namespace Rh.MessageFormat.CldrGenerator.Generators;

/// <summary>
/// Collected CLDR data for a single locale.
/// </summary>
public class LocaleData
{
    public string Locale { get; set; } = string.Empty;

    /// <summary>
    /// If set, this locale should use the class from another locale instead of generating its own.
    /// For example, "en-US" might use class from "en" if data is identical.
    /// </summary>
    public string? UseClassFrom { get; set; }

    /// <summary>
    /// Plural rules as raw CLDR expressions (e.g., "i = 1 and v = 0 @integer 1").
    /// Key is the count (one, two, few, many, other).
    /// </summary>
    public Dictionary<string, string> PluralRules { get; set; } = new();

    /// <summary>
    /// Ordinal rules as raw CLDR expressions.
    /// Key is the count (one, two, few, many, other).
    /// </summary>
    public Dictionary<string, string> OrdinalRules { get; set; } = new();

    /// <summary>
    /// CLDR plural ranges keyed "start:end", e.g. "one:other" -> "other" for en.
    /// </summary>
    public Dictionary<string, string> PluralRanges { get; set; } = new();

    /// <summary>
    /// Ordinal suffixes extracted from RBNF data.
    /// Key is the ordinal category (one, two, few, other), value is the suffix (st, nd, rd, th).
    /// </summary>
    public Dictionary<string, string>? OrdinalSuffixes { get; set; }

    /// <summary>
    /// Currency data for this locale.
    /// </summary>
    public Dictionary<string, LocaleCurrencyData> Currencies { get; set; } = new();

    /// <summary>
    /// Unit data for this locale.
    /// </summary>
    public Dictionary<string, LocaleUnitData> Units { get; set; } = new();

    /// <summary>
    /// Date/time patterns for this locale.
    /// </summary>
    public LocaleDatePatternData? DatePatterns { get; set; }

    /// <summary>
    /// List patterns for this locale.
    /// </summary>
    public Dictionary<string, LocaleListPatternData> ListPatterns { get; set; } = new();

    /// <summary>
    /// Relative time data for this locale.
    /// Key format: "field:width" (e.g., "day:long", "year:short").
    /// </summary>
    public Dictionary<string, LocaleRelativeTimeData> RelativeTimeData { get; set; } = new();

    /// <summary>
    /// Quarter format patterns for this locale.
    /// </summary>
    public LocaleQuarterData? Quarters { get; set; }

    /// <summary>
    /// Month names for this locale (Gregorian calendar).
    /// </summary>
    public LocaleMonthData? Months { get; set; }

    /// <summary>
    /// Week configuration for this locale (first day, min days).
    /// </summary>
    public LocaleWeekData? WeekInfo { get; set; }

    /// <summary>
    /// Gregorian calendar data for ICU date formatting (names, ICU patterns, availableFormats, hour cycle).
    /// </summary>
    public LocaleCalendarData? Calendar { get; set; }

    /// <summary>
    /// Interval format patterns for date ranges.
    /// </summary>
    public LocaleIntervalFormatData? IntervalFormats { get; set; }

    /// <summary>
    /// Default numbering system for this locale (e.g., "latn", "beng", "arab").
    /// </summary>
    public string? DefaultNumberingSystem { get; set; }

    /// <summary>
    /// Currency unit patterns used for long currency names (CLDR <c>unitPattern-count-*</c>
    /// of the locale's currency formats), keyed by plural category, e.g. "other" -> "{0} {1}".
    /// </summary>
    public Dictionary<string, string> CurrencyUnitPatterns { get; set; } = new();

    /// <summary>
    /// The locale's standard currency format pattern (CLDR <c>currencyFormats-numberSystem-*.standard</c>),
    /// e.g. "¤#,##0.00" for en or "#,##0.00\u00A0¤" for ru.
    /// </summary>
    public string? CurrencyPattern { get; set; }

    /// <summary>
    /// The locale's accounting currency pattern (CLDR <c>currencyFormats-numberSystem-*.accounting</c>),
    /// e.g. "¤#,##0.00;(¤#,##0.00)" for en or "#,##0.00\u00A0¤" for de.
    /// </summary>
    public string? AccountingPattern { get; set; }

    /// <summary>
    /// The locale's standard percent pattern (CLDR <c>percentFormats-numberSystem-*.standard</c>),
    /// e.g. "#,##0%" for en, "#,##0\u00A0%" for de or "%#,##0" for tr.
    /// </summary>
    public string? PercentPattern { get; set; }

    /// <summary>
    /// The locale's number range pattern (CLDR <c>miscPatterns-numberSystem-*.range</c>),
    /// e.g. "{0}–{1}" for en, "{0}-{1}" for es or "{0}～{1}" for ja.
    /// </summary>
    public string? NumberRangePattern { get; set; }

    /// <summary>
    /// The locale's approximately sign (CLDR <c>symbols-numberSystem-*.approximatelySign</c>),
    /// e.g. "~" for en, "≈" for de or "約" for ja.
    /// </summary>
    public string? ApproximatelySign { get; set; }

    /// <summary>
    /// Compact number patterns keyed by "{type}:{power of ten}:{plural category}", where type is
    /// "s" (decimal short), "l" (decimal long), "c" (currency short) or "a" (currency short for
    /// symbols that end with a letter, CLDR <c>alt-alphaNextToNumber</c>), e.g. "s:1000:one" -> "0K".
    /// </summary>
    public Dictionary<string, string> CompactPatterns { get; set; } = new();
}

public class LocaleCurrencyData
{
    public string Code { get; set; } = string.Empty;
    public string? Symbol { get; set; }
    public string? NarrowSymbol { get; set; }
    public string? DisplayName { get; set; }
    public string? DisplayNameZero { get; set; }
    public string? DisplayNameOne { get; set; }
    public string? DisplayNameTwo { get; set; }
    public string? DisplayNameFew { get; set; }
    public string? DisplayNameMany { get; set; }
    public string? DisplayNameOther { get; set; }
}

public class LocaleUnitData
{
    public string Id { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    /// <summary>
    /// Patterns keyed by "width:count" (e.g., "long:one", "short:other").
    /// </summary>
    public Dictionary<string, string> Patterns { get; set; } = new();
}

public class LocaleDatePatternData
{
    public LocaleDateFormatStyles? DateFormats { get; set; }
    public LocaleDateFormatStyles? TimeFormats { get; set; }
    public LocaleDateFormatStyles? DateTimeFormats { get; set; }
}

public class LocaleDateFormatStyles
{
    public string? Full { get; set; }
    public string? Long { get; set; }
    public string? Medium { get; set; }
    public string? Short { get; set; }
}

public class LocaleListPatternData
{
    public string Type { get; set; } = string.Empty;
    public string? Start { get; set; }
    public string? Middle { get; set; }
    public string? End { get; set; }
    public string? Two { get; set; }
}

public class LocaleRelativeTimeData
{
    /// <summary>
    /// The field identifier (e.g., "year", "month", "day").
    /// </summary>
    public string Field { get; set; } = string.Empty;

    /// <summary>
    /// The width ("long", "short", "narrow").
    /// </summary>
    public string Width { get; set; } = "long";

    /// <summary>
    /// The display name of the field.
    /// </summary>
    public string? DisplayName { get; set; }

    /// <summary>
    /// Relative type strings keyed by offset ("-1", "0", "1").
    /// </summary>
    public Dictionary<string, string> RelativeTypes { get; set; } = new();

    /// <summary>
    /// Future patterns keyed by plural category ("one", "other", etc.).
    /// </summary>
    public Dictionary<string, string> FuturePatterns { get; set; } = new();

    /// <summary>
    /// Past patterns keyed by plural category ("one", "other", etc.).
    /// </summary>
    public Dictionary<string, string> PastPatterns { get; set; } = new();
}

/// <summary>
/// Quarter format patterns for a locale.
/// </summary>
public class LocaleQuarterData
{
    /// <summary>
    /// Format context patterns (used in dates).
    /// </summary>
    public LocaleQuarterFormats? Format { get; set; }

    /// <summary>
    /// Stand-alone context patterns (used independently).
    /// </summary>
    public LocaleQuarterFormats? StandAlone { get; set; }
}

/// <summary>
/// Month names for a locale (12 entries each, January first), or null when CLDR has none.
/// </summary>
public class LocaleMonthData
{
    public string[]? FormatAbbreviated { get; set; }
    public string[]? FormatWide { get; set; }
    public string[]? StandAloneAbbreviated { get; set; }
    public string[]? StandAloneWide { get; set; }
}

/// <summary>
/// Quarter format strings by style (abbreviated, wide, narrow).
/// </summary>
public class LocaleQuarterFormats
{
    /// <summary>
    /// Abbreviated quarter names (e.g., "Q1", "Q2", "Q3", "Q4").
    /// </summary>
    public string[] Abbreviated { get; set; } = new string[4];

    /// <summary>
    /// Wide quarter names (e.g., "1st quarter", "2nd quarter").
    /// </summary>
    public string[] Wide { get; set; } = new string[4];

    /// <summary>
    /// Narrow quarter names (e.g., "1", "2", "3", "4").
    /// </summary>
    public string[] Narrow { get; set; } = new string[4];
}

/// <summary>
/// Week configuration for a locale.
/// </summary>
public class LocaleWeekData
{
    /// <summary>
    /// First day of the week (0=Sunday, 1=Monday, etc.).
    /// </summary>
    public int FirstDay { get; set; }

    /// <summary>
    /// Minimum days in the first week of the year.
    /// </summary>
    public int MinDays { get; set; } = 1;
}

/// <summary>
/// Interval format patterns for date ranges.
/// </summary>
public class LocaleIntervalFormatData
{
    /// <summary>
    /// Fallback pattern when no skeleton match (e.g., "{0} – {1}").
    /// </summary>
    public string FallbackPattern { get; set; } = "{0} – {1}";

    /// <summary>
    /// Interval patterns by skeleton.
    /// Key: skeleton (e.g., "yMd", "MMMd")
    /// Value: patterns by greatest difference field
    /// </summary>
    public Dictionary<string, Dictionary<char, string>> Skeletons { get; set; } = new();
}

/// <summary>
/// Gregorian calendar data for ICU date formatting. Name tables are rows by context and width, see
/// <c>CalendarData</c>.
/// </summary>
public class LocaleCalendarData
{
    public string[]?[] Months { get; set; } = Array.Empty<string[]?>();
    public string[]?[] Days { get; set; } = Array.Empty<string[]?>();
    public string[]?[] Quarters { get; set; } = Array.Empty<string[]?>();
    public string[]?[] DayPeriods { get; set; } = Array.Empty<string[]?>();
    public string[]?[] Eras { get; set; } = Array.Empty<string[]?>();
    public string[] DateFormats { get; set; } = Array.Empty<string>();
    public string[] TimeFormats { get; set; } = Array.Empty<string>();
    public string[] DateTimeFormats { get; set; } = Array.Empty<string>();
    public Dictionary<string, string> AvailableFormats { get; set; } = new(StringComparer.Ordinal);
    public string?[] AppendItems { get; set; } = Array.Empty<string?>();
    public string?[] FieldNames { get; set; } = Array.Empty<string?>();
    public string PreferredHour { get; set; } = "H";
    public string[] AllowedHours { get; set; } = { "H" };
    public List<LocaleDayPeriodRule> DayPeriodRules { get; set; } = new();
    public string GmtFormat { get; set; } = "GMT{0}";
    public string GmtZeroFormat { get; set; } = "GMT";
    public string HourFormat { get; set; } = "+HH:mm;-HH:mm";
}

/// <summary>A day period rule in minutes of the day; From equal to Before is an "at" rule.</summary>
public class LocaleDayPeriodRule
{
    public int Period { get; set; }
    public int From { get; set; }
    public int Before { get; set; }
}
