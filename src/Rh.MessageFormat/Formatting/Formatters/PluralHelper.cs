using System;
using Rh.MessageFormat.Abstractions.Models;
using Rh.MessageFormat.Ast;
using Rh.MessageFormat.Ast.Elements;
using static Rh.MessageFormat.Constants;

namespace Rh.MessageFormat.Formatting.Formatters;

/// <summary>
/// Helper methods for plural category determination.
/// </summary>
internal static class PluralHelper
{
    /// <summary>
    /// Gets the plural category for a value using the locale's plural rules.
    /// </summary>
    public static string GetPluralCategory(ref FormatterContext ctx, double value)
    {
        return GetPluralCategory(ref ctx, new PluralContext(Math.Abs(value)));
    }

    /// <summary>
    /// Gets the plural category for prepared plural operands using the locale's plural rules.
    /// Use this overload when the operands must reflect the formatted number, e.g. "1.00",
    /// whose visible fraction digits (v = 2) select a different category than the raw value 1.
    /// </summary>
    public static string GetPluralCategory(ref FormatterContext ctx, PluralContext context)
    {
        var provider = ctx.CldrDataProvider;
        var locale = ctx.Locale;

        // Try exact locale
        if (provider.TryGetLocaleData(locale, out var localeData) && localeData != null)
        {
            return localeData.GetPluralCategory(context);
        }

        // Try base locale
        var baseLocale = LocaleHelper.GetBaseLocale(locale);
        if (baseLocale != null && provider.TryGetLocaleData(baseLocale, out localeData) && localeData != null)
        {
            return localeData.GetPluralCategory(context);
        }

        // Simple fallback
        return context.V == 0 && IsOne(context.N) ? Plurals.One : Plurals.Other;
    }

    /// <summary>
    /// Checks if a floating-point value represents exactly 1 (for plural "one" category fallback).
    /// Uses epsilon comparison to handle floating-point precision issues.
    /// </summary>
    public static bool IsOne(double value)
    {
        var absVal = Math.Abs(value);
        return absVal >= 0.9999999 && absVal <= 1.0000001 && Math.Abs(value - Math.Round(value)) < 0.0000001;
    }
}
