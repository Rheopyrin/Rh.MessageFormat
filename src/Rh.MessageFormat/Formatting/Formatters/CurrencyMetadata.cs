using System;
using Rh.MessageFormat.Abstractions.Models;
using Rh.MessageFormat.Ast;
using Rh.MessageFormat.Ast.Elements;
using static Rh.MessageFormat.Constants;

namespace Rh.MessageFormat.Formatting.Formatters;

/// <summary>
/// Provides currency display data for various locales using CldrData.
/// </summary>
internal static class CurrencyMetadata
{
    /// <summary>
    /// Gets the currency symbol for a locale and currency code.
    /// </summary>
    public static string GetSymbol(ref FormatterContext ctx, string currencyCode)
    {
        if (TryGetCurrency(ref ctx, currencyCode, out var data))
        {
            return data.Symbol;
        }
        return currencyCode; // Fallback to code
    }

    /// <summary>
    /// Gets the narrow currency symbol for a locale and currency code.
    /// </summary>
    public static string GetNarrowSymbol(ref FormatterContext ctx, string currencyCode)
    {
        if (TryGetCurrency(ref ctx, currencyCode, out var data))
        {
            return !string.IsNullOrEmpty(data.NarrowSymbol) ? data.NarrowSymbol : data.Symbol;
        }
        return currencyCode; // Fallback to code
    }

    /// <summary>
    /// Gets the currency display name for a locale and currency code using the correct plural form.
    /// </summary>
    public static string GetDisplayName(ref FormatterContext ctx, string currencyCode, double value)
    {
        return GetDisplayName(ref ctx, currencyCode, PluralHelper.GetPluralCategory(ref ctx, value));
    }

    /// <summary>
    /// Gets the currency display name for a locale and currency code for the given plural category.
    /// </summary>
    public static string GetDisplayName(ref FormatterContext ctx, string currencyCode, string category)
    {
        if (TryGetCurrency(ref ctx, currencyCode, out var data))
        {
            return category switch
            {
                Plurals.Zero when !string.IsNullOrEmpty(data.DisplayNameZero) => data.DisplayNameZero!,
                Plurals.One when !string.IsNullOrEmpty(data.DisplayNameOne) => data.DisplayNameOne,
                Plurals.Two when !string.IsNullOrEmpty(data.DisplayNameTwo) => data.DisplayNameTwo!,
                Plurals.Few when !string.IsNullOrEmpty(data.DisplayNameFew) => data.DisplayNameFew!,
                Plurals.Many when !string.IsNullOrEmpty(data.DisplayNameMany) => data.DisplayNameMany!,
                Plurals.Other when !string.IsNullOrEmpty(data.DisplayNameOther) => data.DisplayNameOther,
                _ => !string.IsNullOrEmpty(data.DisplayNameOther) ? data.DisplayNameOther : data.DisplayName
            };
        }
        return currencyCode; // Fallback to code
    }

    /// <summary>
    /// Gets the CLDR currency unit pattern (<c>unitPattern-count-{category}</c>) that combines
    /// the formatted number ({0}) with the long currency name ({1}), e.g. "{0} {1}".
    /// Falls back to the "other" pattern, then to "{0} {1}".
    /// </summary>
    public static string GetUnitPattern(ref FormatterContext ctx, string category)
    {
        if (TryGetUnitPattern(ref ctx, category, out var pattern))
        {
            return pattern;
        }

        if (category != Plurals.Other && TryGetUnitPattern(ref ctx, Plurals.Other, out pattern))
        {
            return pattern;
        }

        return DefaultUnitPattern;
    }

    private const string DefaultUnitPattern = "{0} {1}";

    private static bool TryGetUnitPattern(ref FormatterContext ctx, string category, out string pattern)
    {
        var provider = ctx.CldrDataProvider;
        var locale = ctx.Locale;
        var fallbackLocale = ctx.FallbackLocale;

        // Try exact locale
        if (provider.TryGetLocaleData(locale, out var localeData) && localeData != null &&
            localeData.TryGetCurrencyUnitPattern(category, out pattern))
        {
            return true;
        }

        // Try base locale
        var baseLocale = LocaleHelper.GetBaseLocale(locale);
        if (baseLocale != null &&
            provider.TryGetLocaleData(baseLocale, out localeData) && localeData != null &&
            localeData.TryGetCurrencyUnitPattern(category, out pattern))
        {
            return true;
        }

        // Try fallback locale
        if (fallbackLocale != null &&
            !string.Equals(locale, fallbackLocale, StringComparison.OrdinalIgnoreCase) &&
            provider.TryGetLocaleData(fallbackLocale, out localeData) && localeData != null &&
            localeData.TryGetCurrencyUnitPattern(category, out pattern))
        {
            return true;
        }

        pattern = string.Empty;
        return false;
    }

    /// <summary>
    /// Gets the currency display name for a locale and currency code.
    /// </summary>
    [Obsolete("Use the overload that accepts a numeric value for proper plural form selection.")]
    public static string GetDisplayName(ref FormatterContext ctx, string currencyCode, bool isPlural = false)
    {
        if (TryGetCurrency(ref ctx, currencyCode, out var data))
        {
            if (isPlural && !string.IsNullOrEmpty(data.DisplayNameOther))
            {
                return data.DisplayNameOther;
            }
            if (!isPlural && !string.IsNullOrEmpty(data.DisplayNameOne))
            {
                return data.DisplayNameOne;
            }
            return data.DisplayName;
        }
        return currencyCode; // Fallback to code
    }


    private static bool TryGetCurrency(ref FormatterContext ctx, string currencyCode, out CurrencyData data)
    {
        var provider = ctx.CldrDataProvider;
        var locale = ctx.Locale;
        var fallbackLocale = ctx.FallbackLocale;

        // Try exact locale
        if (provider.TryGetLocaleData(locale, out var localeData) && localeData != null)
        {
            if (localeData.TryGetCurrency(currencyCode, out data))
            {
                return true;
            }
        }

        // Try base locale
        var dashIndex = locale.IndexOf('-');
        if (dashIndex < 0)
        {
            dashIndex = locale.IndexOf('_');
        }

        if (dashIndex > 0)
        {
            var baseLocale = locale.Substring(0, dashIndex);
            if (provider.TryGetLocaleData(baseLocale, out localeData) && localeData != null)
            {
                if (localeData.TryGetCurrency(currencyCode, out data))
                {
                    return true;
                }
            }
        }

        // Try fallback locale
        if (!string.Equals(locale, fallbackLocale, StringComparison.OrdinalIgnoreCase))
        {
            if (fallbackLocale != null && provider.TryGetLocaleData(fallbackLocale, out localeData) && localeData != null)
            {
                if (localeData.TryGetCurrency(currencyCode, out data))
                {
                    return true;
                }
            }
        }

        data = default;
        return false;
    }
}