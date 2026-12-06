using System;
using System.Collections.Generic;
using System.Linq;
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
    /// CLDR unit category prefixes for identifying full unit IDs.
    /// </summary>
    private static readonly string[] CldrUnitPrefixes =
    {
        "length-", "temperature-", "mass-", "volume-", "duration-",
        "digital-", "speed-", "area-", "pressure-", "energy-",
        "acceleration-", "angle-", "concentr-", "consumption-",
        "electric-", "frequency-", "force-", "graphics-", "light-",
        "power-", "torque-"
    };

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
        // Get the plural category using locale's plural rules
        var count = PluralHelper.GetPluralCategory(ref ctx, pluralOperands);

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
        if (shortName.Contains("-") && CldrUnitPrefixes.Any(shortName.StartsWith))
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
