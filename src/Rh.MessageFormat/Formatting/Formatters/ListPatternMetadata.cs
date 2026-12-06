using System;
using Rh.MessageFormat.Abstractions.Interfaces;
using Rh.MessageFormat.Abstractions.Models;
using Rh.MessageFormat.Ast;
using Rh.MessageFormat.Ast.Elements;
using static Rh.MessageFormat.Constants;
using static Rh.MessageFormat.Constants.List;

namespace Rh.MessageFormat.Formatting.Formatters;

/// <summary>
/// Provides list pattern data for various locales using CldrData.
/// </summary>
internal static class ListPatternMetadata
{
    /// <summary>
    /// Gets the CLDR list patterns (start, middle, end, two) for the context's locale, style and width,
    /// or English patterns when the locale has none.
    /// </summary>
    /// <param name="ctx">The formatter context containing locale and CLDR provider.</param>
    /// <param name="style">The list style: "conjunction", "disjunction", or "unit".</param>
    /// <param name="width">The display width: "long", "short", or "narrow".</param>
    public static ListPatternData GetPatterns(ref FormatterContext ctx, string style, string width)
    {
        var patternType = GetPatternType(style, width);

        if (TryGetListPattern(ref ctx, patternType, out var pattern))
        {
            return pattern;
        }

        // Fallback to English defaults based on style
        return style switch
        {
            StyleTypes.Disjunction => EnglishDisjunction,
            StyleTypes.Unit => EnglishUnit,
            _ => EnglishConjunction
        };
    }

    private static readonly ListPatternData EnglishConjunction =
        new(StyleTypes.Standard, FallbackPatterns.Middle, FallbackPatterns.Middle, FallbackPatterns.ConjunctionEnd, FallbackPatterns.ConjunctionTwo);

    private static readonly ListPatternData EnglishDisjunction =
        new(StyleTypes.Or, FallbackPatterns.Middle, FallbackPatterns.Middle, FallbackPatterns.DisjunctionEnd, FallbackPatterns.DisjunctionTwo);

    private static readonly ListPatternData EnglishUnit =
        new(StyleTypes.Unit, FallbackPatterns.Middle, FallbackPatterns.Middle, FallbackPatterns.Middle, FallbackPatterns.Middle);

    private static string GetPatternType(string style, string width)
    {
        // Map style and width to CLDR pattern type name
        var baseType = style switch
        {
            StyleTypes.Disjunction => StyleTypes.Or,
            StyleTypes.Unit => StyleTypes.Unit,
            _ => StyleTypes.Standard // conjunction
        };

        return width switch
        {
            WidthTypes.Short => $"{baseType}-{WidthTypes.Short}",
            WidthTypes.Narrow => $"{baseType}-{WidthTypes.Narrow}",
            _ => baseType // long
        };
    }

    private static bool TryGetListPattern(ref FormatterContext ctx, string patternType, out ListPatternData pattern)
    {
        var provider = ctx.CldrDataProvider;
        var locale = ctx.Locale;
        var fallbackLocale = ctx.FallbackLocale;

        // Try exact locale
        if (TryGetListPatternForLocale(provider, locale, patternType, out pattern))
        {
            return true;
        }

        // Try base locale
        var baseLocale = LocaleHelper.GetBaseLocale(locale);
        if (baseLocale != null && TryGetListPatternForLocale(provider, baseLocale, patternType, out pattern))
        {
            return true;
        }

        // Try fallback locale
        if (fallbackLocale != null &&
            !string.Equals(locale, fallbackLocale, StringComparison.OrdinalIgnoreCase) &&
            TryGetListPatternForLocale(provider, fallbackLocale, patternType, out pattern))
        {
            return true;
        }

        pattern = default;
        return false;
    }

    /// <summary>
    /// Looks a list pattern up for a single locale: first in the locale data itself, then in the
    /// optional Rh.MessageFormat.CldrData.Lists package registered with the provider.
    /// </summary>
    private static bool TryGetListPatternForLocale(ICldrDataProvider provider, string locale, string patternType, out ListPatternData pattern)
    {
        if (provider.TryGetLocaleData(locale, out var localeData) && localeData != null &&
            localeData.TryGetListPattern(patternType, out pattern))
        {
            return true;
        }

        if (provider.TryGetListData(locale, patternType, out var listData) && listData.HasValue)
        {
            pattern = listData.Value;
            return true;
        }

        pattern = default;
        return false;
    }
}
