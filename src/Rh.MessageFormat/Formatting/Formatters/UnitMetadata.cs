using System;
using System.Collections.Generic;
using Rh.MessageFormat.Abstractions.Interfaces;
using Rh.MessageFormat.Abstractions.Models;
using Rh.MessageFormat.Ast;
using Rh.MessageFormat.Ast.Elements;
using static Rh.MessageFormat.Constants;

namespace Rh.MessageFormat.Formatting.Formatters;

/// <summary>
/// Provides unit display name data for various locales using CldrData.
/// </summary>
internal static class UnitMetadata
{
    /// <summary>
    /// Maps short unit names (used in skeletons) to CLDR unit IDs.
    /// E.g., "kilometer" -> "length-kilometer", "celsius" -> "temperature-celsius"
    /// </summary>
    private static readonly Dictionary<string, string> UnitIdMap = new(StringComparer.OrdinalIgnoreCase)
    {
        // Length
        { "kilometer", "length-kilometer" },
        { "meter", "length-meter" },
        { "centimeter", "length-centimeter" },
        { "millimeter", "length-millimeter" },
        { "micrometer", "length-micrometer" },
        { "nanometer", "length-nanometer" },
        { "mile", "length-mile" },
        { "yard", "length-yard" },
        { "foot", "length-foot" },
        { "inch", "length-inch" },

        // Temperature
        { "celsius", "temperature-celsius" },
        { "fahrenheit", "temperature-fahrenheit" },
        { "kelvin", "temperature-kelvin" },

        // Mass/Weight
        { "kilogram", "mass-kilogram" },
        { "gram", "mass-gram" },
        { "milligram", "mass-milligram" },
        { "pound", "mass-pound" },
        { "ounce", "mass-ounce" },
        { "ton", "mass-ton" },
        { "metric-ton", "mass-metric-ton" },

        // Volume
        { "liter", "volume-liter" },
        { "milliliter", "volume-milliliter" },
        { "gallon", "volume-gallon" },
        { "quart", "volume-quart" },
        { "pint", "volume-pint" },
        { "cup", "volume-cup" },
        { "fluid-ounce", "volume-fluid-ounce" },

        // Time
        { "hour", "duration-hour" },
        { "minute", "duration-minute" },
        { "second", "duration-second" },
        { "millisecond", "duration-millisecond" },
        { "day", "duration-day" },
        { "week", "duration-week" },
        { "month", "duration-month" },
        { "year", "duration-year" },

        // Digital
        { "byte", "digital-byte" },
        { "kilobyte", "digital-kilobyte" },
        { "megabyte", "digital-megabyte" },
        { "gigabyte", "digital-gigabyte" },
        { "terabyte", "digital-terabyte" },
        { "petabyte", "digital-petabyte" },
        { "bit", "digital-bit" },
        { "kilobit", "digital-kilobit" },
        { "megabit", "digital-megabit" },
        { "gigabit", "digital-gigabit" },

        // Speed
        { "kilometer-per-hour", "speed-kilometer-per-hour" },
        { "mile-per-hour", "speed-mile-per-hour" },
        { "meter-per-second", "speed-meter-per-second" },

        // Area
        { "square-kilometer", "area-square-kilometer" },
        { "square-meter", "area-square-meter" },
        { "square-centimeter", "area-square-centimeter" },
        { "square-mile", "area-square-mile" },
        { "square-yard", "area-square-yard" },
        { "square-foot", "area-square-foot" },
        { "square-inch", "area-square-inch" },
        { "hectare", "area-hectare" },
        { "acre", "area-acre" },

        // Pressure
        { "hectopascal", "pressure-hectopascal" },
        { "millibar", "pressure-millibar" },
        { "bar", "pressure-bar" },

        // Energy
        { "joule", "energy-joule" },
        { "kilojoule", "energy-kilojoule" },
        { "calorie", "energy-calorie" },
        { "kilocalorie", "energy-kilocalorie" },
    };

    /// <summary>
    /// Gets the unit string for a locale, unit ID, width, and numeric value.
    /// Uses the locale's plural rules to select the correct form.
    /// </summary>
    public static string GetUnitString(ref FormatterContext ctx, string unitId, string width, double value)
    {
        return GetUnitString(ref ctx, unitId, width, new PluralContext(Math.Abs(value)));
    }

    /// <summary>
    /// Gets the unit string for a locale, unit ID, width, and the plural operands of the formatted number.
    /// Uses the locale's plural rules to select the correct form.
    /// </summary>
    public static string GetUnitString(ref FormatterContext ctx, string unitId, string width, PluralContext pluralOperands)
    {
        return GetUnitStringForCategory(ref ctx, unitId, width, PluralHelper.GetPluralCategory(ref ctx, pluralOperands));
    }

    /// <summary>
    /// Gets the unit string for a locale, unit ID, width and plural category ("one", "other").
    /// </summary>
    public static string GetUnitStringForCategory(ref FormatterContext ctx, string unitId, string width, string count)
    {
        // Map short unit name to full CLDR unit ID
        var cldrUnitId = MapToCldrUnitId(unitId);

        if (TryGetUnit(ref ctx, cldrUnitId, out var data))
        {
            if (data.TryGetDisplayName(width, count, out var displayName))
            {
                return displayName;
            }

            // Try "long" width as fallback
            if (width != Styles.Long && data.TryGetDisplayName(Styles.Long, count, out displayName))
            {
                return displayName;
            }
        }

        return unitId; // Fallback to original unit ID
    }

    /// <summary>
    /// Gets the CLDR pattern ("{0} hours") of a unit for the plural form of the operands, or false
    /// when there is no data for the unit.
    /// </summary>
    public static bool TryGetUnitPattern(ref FormatterContext ctx, string unitId, string width, PluralContext pluralOperands, out string pattern)
    {
        var count = PluralHelper.GetPluralCategory(ref ctx, pluralOperands);
        return TryGetPattern(ref ctx, MapToCldrUnitId(unitId), width, count, out pattern);
    }

    /// <summary>
    /// Gets the unit string for a locale, unit ID, width, and plurality.
    /// </summary>
    [Obsolete("Use the overload that accepts a numeric value for proper plural form selection.")]
    public static string GetUnitString(ref FormatterContext ctx, string unitId, string width, bool isPlural)
    {
        var count = isPlural ? Plurals.Other : Plurals.One;

        // Map short unit name to full CLDR unit ID
        var cldrUnitId = MapToCldrUnitId(unitId);

        if (TryGetUnit(ref ctx, cldrUnitId, out var data))
        {
            if (data.TryGetDisplayName(width, count, out var displayName))
            {
                return displayName;
            }

            // Try "long" width as fallback
            if (width != Styles.Long && data.TryGetDisplayName(Styles.Long, count, out displayName))
            {
                return displayName;
            }
        }

        return unitId; // Fallback to original unit ID
    }

    /// <summary>
    /// Maps a short unit name to its CLDR unit ID.
    /// </summary>
    private static string MapToCldrUnitId(string shortName)
    {
        // If already a full CLDR ID (contains hyphen and category prefix), return as-is
        if (HasCategoryPrefix(shortName))
        {
            return shortName;
        }

        // Look up in mapping table
        if (UnitIdMap.TryGetValue(shortName, out var cldrId))
        {
            return cldrId;
        }

        // Return as-is if not found (might already be a valid CLDR ID)
        return shortName;
    }

    private static bool HasCategoryPrefix(string unitId)
    {
        foreach (var prefix in Units.CategoryPrefixes)
        {
            if (unitId.StartsWith(prefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Resolves a skeleton unit ("percent", "watt", "length-meter") to the CLDR unit ID that has data
    /// ("concentr-percent", "power-watt", "length-meter"), trying each CLDR category for short names that
    /// are not in the built-in table. Returns the name unchanged when no data is found.
    /// </summary>
    public static string ResolveUnitId(ref FormatterContext ctx, string unit)
    {
        var mapped = MapToCldrUnitId(unit);
        if (!ReferenceEquals(mapped, unit) || HasCategoryPrefix(unit))
        {
            return mapped;
        }

        foreach (var prefix in Units.CategoryPrefixes)
        {
            var candidate = prefix + unit;
            if (TryGetUnit(ref ctx, candidate, out _))
            {
                return candidate;
            }
        }

        return unit;
    }

    /// <summary>
    /// Formats a number with a compound unit (<c>unit/kilometer per-measure-unit/hour</c>) as ICU does:
    /// a CLDR unit for the pair when there is one ("12 km/h"), else the denominator's per-unit pattern
    /// ("12 km/h" from "{0}/h"), else the locale's "per" pattern ("12 km/fortnight").
    /// The unit IDs must be resolved with <see cref="ResolveUnitId"/>.
    /// </summary>
    public static string FormatPerUnit(ref FormatterContext ctx, string number, string? unitId, string perUnitId, string width,
        PluralContext pluralOperands)
    {
        return FormatPerUnitForCategory(ref ctx, number, unitId, perUnitId, width, PluralHelper.GetPluralCategory(ref ctx, pluralOperands));
    }

    /// <summary>
    /// Formats a number with a unit and a per unit, in the given plural category of the numerator.
    /// </summary>
    public static string FormatPerUnitForCategory(ref FormatterContext ctx, string number, string? unitId, string perUnitId,
        string width, string count)
    {
        // A CLDR unit for the pair ("speed-kilometer-per-hour")
        if (unitId != null)
        {
            var numeratorName = StripCategory(unitId);
            var denominatorName = StripCategory(perUnitId);
            var pair = ResolveUnitId(ref ctx, string.Concat(numeratorName, Units.PerInfix, denominatorName));
            if (HasCategoryPrefix(pair) && TryGetPattern(ref ctx, pair, width, count, out var pairPattern))
            {
                return pairPattern.Replace(List.Placeholders.First, number);
            }
        }

        // The numerator with its own unit ("12 km"), or the bare number
        var numerator = number;
        if (unitId != null && TryGetPattern(ref ctx, unitId, width, count, out var unitPattern))
        {
            numerator = unitPattern.Replace(List.Placeholders.First, number);
        }

        if (TryGetPattern(ref ctx, perUnitId, width, Units.PerKey, out var perPattern))
        {
            return perPattern.Replace(List.Placeholders.First, numerator);
        }

        // "{0}/{1}" with the denominator's singular name ("{0} hr" -> "hr")
        var compound = TryGetPattern(ref ctx, Units.PerKey, width, Units.CompoundKey, out var compoundPattern) ? compoundPattern : Units.DefaultCompoundPattern;
        var denominator = TryGetPattern(ref ctx, perUnitId, width, Plurals.One, out var singular)
            ? singular.Replace(List.Placeholders.First, string.Empty).Trim()
            : StripCategory(perUnitId);

        return compound
            .Replace(List.Placeholders.First, numerator)
            .Replace(List.Placeholders.Second, denominator);
    }

    private static string StripCategory(string unitId)
    {
        foreach (var prefix in Units.CategoryPrefixes)
        {
            if (unitId.StartsWith(prefix, StringComparison.Ordinal))
            {
                return unitId.Substring(prefix.Length);
            }
        }

        return unitId;
    }

    private static bool TryGetPattern(ref FormatterContext ctx, string unitId, string width, string count, out string pattern)
    {
        if (TryGetUnit(ref ctx, unitId, out var data))
        {
            // "per" and "compound" are exact keys: no fallback to the "other" plural form
            var exact = count is Units.PerKey or Units.CompoundKey;
            if (exact
                    ? TryGetExact(data, width, count, out pattern) || (width != Styles.Long && TryGetExact(data, Styles.Long, count, out pattern))
                    : data.TryGetDisplayName(width, count, out pattern) ||
                      (width != Styles.Long && data.TryGetDisplayName(Styles.Long, count, out pattern)))
            {
                return true;
            }
        }

        pattern = string.Empty;
        return false;
    }

    private static bool TryGetExact(UnitData data, string width, string key, out string pattern)
    {
        if (data.DisplayNames != null && data.DisplayNames.TryGetValue(string.Concat(width, Units.KeySeparator.ToString(), key), out var value))
        {
            pattern = value;
            return true;
        }

        pattern = string.Empty;
        return false;
    }

    private static bool TryGetUnit(ref FormatterContext ctx, string unitId, out UnitData data)
    {
        var provider = ctx.CldrDataProvider;
        var locale = ctx.Locale;
        var fallbackLocale = ctx.FallbackLocale;

        // Try exact locale
        if (TryGetUnitForLocale(provider, locale, unitId, out data))
        {
            return true;
        }

        // Try base locale
        var baseLocale = LocaleHelper.GetBaseLocale(locale);
        if (baseLocale != null && TryGetUnitForLocale(provider, baseLocale, unitId, out data))
        {
            return true;
        }

        // Try fallback locale
        if (fallbackLocale != null &&
            !string.Equals(locale, fallbackLocale, StringComparison.OrdinalIgnoreCase) &&
            TryGetUnitForLocale(provider, fallbackLocale, unitId, out data))
        {
            return true;
        }

        data = default;
        return false;
    }

    /// <summary>
    /// Looks a unit up for a single locale: first in the locale data itself, then in the
    /// optional Rh.MessageFormat.CldrData.Units package registered with the provider.
    /// </summary>
    private static bool TryGetUnitForLocale(ICldrDataProvider provider, string locale, string unitId, out UnitData data)
    {
        if (provider.TryGetLocaleData(locale, out var localeData) && localeData != null &&
            localeData.TryGetUnit(unitId, out data))
        {
            return true;
        }

        if (provider.TryGetUnitData(locale, unitId, out var unitData) && unitData.HasValue)
        {
            data = unitData.Value;
            return true;
        }

        data = default;
        return false;
    }
}
