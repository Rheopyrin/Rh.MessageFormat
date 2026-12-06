using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Rh.MessageFormat.Abstractions.Interfaces;
using Rh.MessageFormat.Abstractions.Models;
using Rh.MessageFormat.Ast;
using Rh.MessageFormat.Ast.Elements;
using Rh.MessageFormat.Exceptions;
using Rh.MessageFormat.Formatting.Formatters;
using Rh.MessageFormat.Pools;
using static Rh.MessageFormat.Constants;
using static Rh.MessageFormat.Constants.Numbers;

namespace Rh.MessageFormat.Formatting.Skeletons;

/// <summary>
/// Formats numbers according to NumberFormatOptions.
/// </summary>
internal static class NumberSkeletonFormatter
{
    /// <summary>
    /// Formats a number according to the given skeleton options.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string Format(double value, NumberFormatOptions options, ref FormatterContext ctx)
    {
        // Apply scale
        var scaledValue = value * options.Scale;

        // Apply percent/permille
        if (options.IsPercent)
        {
            scaledValue *= Multipliers.Percent;
        }
        else if (options.IsPermille)
        {
            scaledValue *= Multipliers.Permille;
        }

        // Handle notation
        return options.Notation switch
        {
            NumberNotation.Scientific => FormatScientific(scaledValue, options, ctx.Culture),
            NumberNotation.Engineering => FormatEngineering(scaledValue, options, ctx.Culture),
            NumberNotation.CompactShort => FormatCompact(scaledValue, options, ref ctx, isLong: false),
            NumberNotation.CompactLong => FormatCompact(scaledValue, options, ref ctx, isLong: true),
            _ => FormatStandard(scaledValue, options, ref ctx)
        };
    }

    private static string FormatStandard(double value, NumberFormatOptions options, ref FormatterContext ctx)
    {
        // Currency formatting lays out its own number format
        if (!string.IsNullOrEmpty(options.CurrencyCode))
        {
            return ApplySignDisplay(FormatCurrency(value, options, ref ctx), value, options, ctx.Culture.NumberFormat);
        }

        var nfi = (NumberFormatInfo)ctx.Culture.NumberFormat.Clone();

        // Apply precision settings
        if (options.MinimumFractionDigits.HasValue)
        {
            nfi.NumberDecimalDigits = options.MinimumFractionDigits.Value;
        }

        // Apply grouping
        if (!options.UseGrouping)
        {
            nfi.NumberGroupSeparator = Common.Empty;
        }

        string formatted;

        // Unit formatting
        if (!string.IsNullOrEmpty(options.Unit))
        {
            formatted = FormatUnit(value, options, nfi, ref ctx);
        }
        // Percent formatting (already scaled)
        else if (options.IsPercent)
        {
            formatted = FormatPercent(value, options, nfi);
        }
        // Permille formatting (already scaled)
        else if (options.IsPermille)
        {
            formatted = FormatPermille(value, options, nfi);
        }
        // Ordinal formatting
        else if (options.IsOrdinal)
        {
            formatted = FormatOrdinal(value, options, nfi, ref ctx);
        }
        // Regular number formatting
        else
        {
            formatted = FormatNumber(value, options, nfi);
        }

        // Apply sign display
        return ApplySignDisplay(formatted, value, options, nfi);
    }

    private static string FormatNumber(double value, NumberFormatOptions options, NumberFormatInfo nfi)
    {
        var format = BuildFormatString(options);
        return value.ToString(format, nfi);
    }

    private static string FormatPercent(double value, NumberFormatOptions options, NumberFormatInfo nfi)
    {
        // Value is already multiplied by 100
        var format = BuildFormatString(options);
        return value.ToString(format, nfi) + Symbols.PercentSymbol;
    }

    private static string FormatPermille(double value, NumberFormatOptions options, NumberFormatInfo nfi)
    {
        // Value is already multiplied by 1000
        var format = BuildFormatString(options);
        return value.ToString(format, nfi) + Symbols.Permille;
    }

    private static string FormatOrdinal(double value, NumberFormatOptions options, NumberFormatInfo nfi, ref FormatterContext ctx)
    {
        // Format the number part (typically as integer)
        var intValue = (long)Math.Round(value);
        var formattedNumber = intValue.ToString(nfi);

        // Get ordinal category from locale rules based on rounded value
        var ordinalCategory = ctx.GetOrdinalForm(Math.Abs(intValue));

        // Get locale-specific ordinal suffix from CLDR data
        var suffix = GetOrdinalSuffix(ordinalCategory, ref ctx);

        return formattedNumber + suffix;
    }

    private static string GetOrdinalSuffix(string ordinalCategory, ref FormatterContext ctx)
    {
        // Try to get ordinal suffix from CLDR data
        if (ctx.CldrDataProvider.TryGetLocaleData(ctx.Locale, out var localeData) && localeData != null)
        {
            if (localeData.TryGetOrdinalSuffix(ordinalCategory, out var suffix) && suffix != null)
            {
                return suffix;
            }
            // If category not found, try "other" as fallback
            if (ordinalCategory != "other" && localeData.TryGetOrdinalSuffix("other", out suffix) && suffix != null)
            {
                return suffix;
            }
        }

        // If no CLDR data available, fall back to locale data from fallback locale
        if (ctx.FallbackLocale != null && ctx.CldrDataProvider.TryGetLocaleData(ctx.FallbackLocale, out var fallbackData) && fallbackData != null)
        {
            if (fallbackData.TryGetOrdinalSuffix(ordinalCategory, out var suffix) && suffix != null)
            {
                return suffix;
            }
            if (ordinalCategory != "other" && fallbackData.TryGetOrdinalSuffix("other", out suffix) && suffix != null)
            {
                return suffix;
            }
        }

        // Final fallback: English ordinal suffixes
        return ordinalCategory switch
        {
            "one" => "st",
            "two" => "nd",
            "few" => "rd",
            _ => "th"
        };
    }

    private static string FormatCurrency(double value, NumberFormatOptions options, ref FormatterContext ctx)
    {
        try
        {
            var currencyCode = options.CurrencyCode!;
            var cultureFormat = ctx.Culture.NumberFormat;

            // Fraction digits: the skeleton's precision when given, otherwise the currency's own
            // digits from CLDR (USD 2, JPY 0, KWD 3), otherwise the culture's currency digits
            var currencyDigits = ctx.CldrDataProvider.TryGetCurrencyFractionDigits(currencyCode, out var cldrDigits)
                ? cldrDigits
                : cultureFormat.CurrencyDecimalDigits;
            var minFraction = options.MinimumFractionDigits ?? currencyDigits;
            var maxFraction = Math.Max(options.MaximumFractionDigits ?? minFraction, minFraction);
            var minInteger = options.MinimumIntegerDigits ?? 1;

            // Format the absolute number with the culture's currency separators
            // (the format string has no grouping when grouping is off)
            var nfi = GetCurrencyNumberFormat(cultureFormat);

            var format = BuildFormatString(minInteger, options.UseGrouping, minFraction, maxFraction);
            var absValue = Math.Abs(value);
            var formattedNumber = absValue.ToString(format, nfi);
            var isNegative = ShowsNegativeCurrencyForm(value, options.SignDisplay);

            if (options.CurrencyDisplay == CurrencyDisplay.Name)
            {
                return FormatCurrencyLongName(absValue, formattedNumber, isNegative, format, currencyCode, nfi, ref ctx);
            }

            var symbol = options.CurrencyDisplay switch
            {
                CurrencyDisplay.Code => currencyCode.ToUpperInvariant(),
                CurrencyDisplay.NarrowSymbol => CurrencyMetadata.GetNarrowSymbol(ref ctx, currencyCode),
                _ => CurrencyMetadata.GetSymbol(ref ctx, currencyCode)
            };

            var layout = GetCurrencyPatternLayout(ref ctx);
            return layout != null
                ? ApplyCldrCurrencyPattern(layout, formattedNumber, symbol, isNegative, cultureFormat.NegativeSign)
                : ApplyCurrencyPattern(formattedNumber, symbol, isNegative, cultureFormat);
        }
        catch (Exception ex)
        {
            throw new MessageFormatterException($"Failed to format currency '{options.CurrencyCode}'", ex);
        }
    }

    /// <summary>
    /// Whether to lay out the negative form of the currency pattern. That form carries the minus sign
    /// itself, possibly mid-pattern (de-CH "CHF-12.50"), so sign options that hide the minus select the
    /// positive form; <see cref="ApplySignDisplay"/> then adds "+" or parentheses.
    /// Negative zero keeps its sign, as in ICU ("-$0.00").
    /// </summary>
    private static bool ShowsNegativeCurrencyForm(double value, SignDisplay signDisplay)
    {
        if (!double.IsNegative(value) || double.IsNaN(value))
            return false;

        return signDisplay switch
        {
            SignDisplay.Never or SignDisplay.Accounting or SignDisplay.AccountingAlways or SignDisplay.AccountingExceptZero => false,
            SignDisplay.ExceptZero => value != 0,
            _ => true
        };
    }

    /// <summary>
    /// Formats a currency with its long name (<c>unit-width-full-name</c>) using the locale's
    /// CLDR <c>unitPattern-count-*</c>, e.g. "{0} {1}" -> "1.00 US dollars".
    /// The plural form is selected from the formatted number, so its visible fraction digits count.
    /// </summary>
    private static string FormatCurrencyLongName(double absValue, string formattedNumber, bool isNegative, string format,
        string currencyCode, NumberFormatInfo nfi, ref FormatterContext ctx)
    {
        var category = PluralHelper.GetPluralCategory(ref ctx, GetPluralOperands(absValue, format));
        var displayName = CurrencyMetadata.GetDisplayName(ref ctx, currencyCode, category);
        var pattern = CurrencyMetadata.GetUnitPattern(ref ctx, category);

        var number = isNegative ? nfi.NegativeSign + formattedNumber : formattedNumber;

        return pattern
            .Replace(List.Placeholders.First, number)
            .Replace(List.Placeholders.Second, displayName);
    }

    /// <summary>
    /// Placeholder for the currency symbol while laying out the culture's currency pattern.
    /// A private-use character that cannot occur in formatted output.
    /// </summary>
    private const char CurrencySymbolPlaceholder = '\uE000';

    /// <summary>
    /// Non-breaking space that CLDR currency spacing inserts between a digit and a currency
    /// symbol that ends (or starts) with a letter, e.g. "USD 1.00".
    /// </summary>
    private const char CurrencySpacing = '\u00A0';

    /// <summary>
    /// Gets the locale's standard CLDR currency pattern (e.g. "¤#,##0.00" or "#,##0.00\u00A0¤"),
    /// from the exact locale or its base language.
    /// </summary>
    private static bool TryGetCldrCurrencyPattern(ref FormatterContext ctx, out string pattern)
    {
        var provider = ctx.CldrDataProvider;
        var locale = ctx.Locale;

        if (provider.TryGetLocaleData(locale, out var localeData) && localeData?.CurrencyPattern is { Length: > 0 } exact)
        {
            pattern = exact;
            return true;
        }

        var baseLocale = LocaleHelper.GetBaseLocale(locale);
        if (baseLocale != null &&
            provider.TryGetLocaleData(baseLocale, out localeData) && localeData?.CurrencyPattern is { Length: > 0 } inherited)
        {
            pattern = inherited;
            return true;
        }

        pattern = string.Empty;
        return false;
    }

    /// <summary>
    /// Number formats with the culture's currency separators, keyed by the culture's (read-only) format.
    /// </summary>
    private static readonly ConditionalWeakTable<NumberFormatInfo, NumberFormatInfo> CurrencyNumberFormats = new();

    /// <summary>
    /// Gets a number format that formats plain numbers ("#,##0.00") with the culture's currency
    /// decimal separator, group separator and group sizes.
    /// </summary>
    private static NumberFormatInfo GetCurrencyNumberFormat(NumberFormatInfo cultureFormat)
    {
        // A writable format may still change, so it cannot be cached
        return cultureFormat.IsReadOnly
            ? CurrencyNumberFormats.GetValue(cultureFormat, CreateCurrencyNumberFormat)
            : CreateCurrencyNumberFormat(cultureFormat);
    }

    private static NumberFormatInfo CreateCurrencyNumberFormat(NumberFormatInfo cultureFormat)
    {
        var nfi = (NumberFormatInfo)cultureFormat.Clone();
        nfi.NumberDecimalSeparator = cultureFormat.CurrencyDecimalSeparator;
        nfi.NumberGroupSeparator = cultureFormat.CurrencyGroupSeparator;
        nfi.NumberGroupSizes = cultureFormat.CurrencyGroupSizes;
        return NumberFormatInfo.ReadOnly(nfi);
    }

    /// <summary>
    /// A CLDR currency pattern split into the text around its number part. Quotes are resolved,
    /// a ¤ run is stored as <see cref="CurrencySymbolPlaceholder"/> and an unquoted '-' as
    /// <see cref="MinusSignPlaceholder"/>.
    /// </summary>
    private sealed class CurrencyPatternLayout
    {
        public string PositivePrefix = string.Empty;
        public string PositiveSuffix = string.Empty;

        /// <summary>Null when the pattern has no explicit negative subpattern.</summary>
        public string? NegativePrefix;
        public string? NegativeSuffix;
    }

    /// <summary>
    /// Parsed CLDR currency patterns by pattern; locales share a handful of distinct patterns.
    /// </summary>
    private static readonly ConcurrentDictionary<string, CurrencyPatternLayout> CurrencyPatternLayouts = new(StringComparer.Ordinal);

    /// <summary>
    /// Parsed CLDR currency pattern by data provider and locale (the value is null when the locale has
    /// none), so a format call needs a single lookup. Bounded by the locales an application formats with.
    /// </summary>
    private static readonly ConditionalWeakTable<ICldrDataProvider, ConcurrentDictionary<string, CurrencyPatternLayout?>> CurrencyPatternLayoutsByLocale = new();

    private const char MinusSignPlaceholder = '\uE001';

    /// <summary>
    /// Gets the parsed CLDR currency pattern of the context's locale, or null when it has none.
    /// </summary>
    private static CurrencyPatternLayout? GetCurrencyPatternLayout(ref FormatterContext ctx)
    {
        var byLocale = CurrencyPatternLayoutsByLocale.GetValue(ctx.CldrDataProvider,
            static _ => new ConcurrentDictionary<string, CurrencyPatternLayout?>(StringComparer.Ordinal));

        if (byLocale.TryGetValue(ctx.Locale, out var layout))
            return layout;

        layout = TryGetCldrCurrencyPattern(ref ctx, out var pattern)
            ? CurrencyPatternLayouts.GetOrAdd(pattern, static p => ParseCurrencyPattern(p))
            : null;

        return byLocale.GetOrAdd(ctx.Locale, layout);
    }

    private static CurrencyPatternLayout ParseCurrencyPattern(string pattern)
    {
        var layout = new CurrencyPatternLayout();
        var separator = FindUnquoted(pattern, ';');

        SplitAffixes(separator >= 0 ? pattern.Substring(0, separator) : pattern,
            out layout.PositivePrefix, out layout.PositiveSuffix);

        if (separator >= 0)
        {
            SplitAffixes(pattern.Substring(separator + 1), out var negativePrefix, out var negativeSuffix);
            layout.NegativePrefix = negativePrefix;
            layout.NegativeSuffix = negativeSuffix;
        }

        return layout;
    }

    /// <summary>
    /// Places the symbol and sign around the formatted absolute number following a CLDR currency
    /// pattern: the text before and after the number part of the pattern, with ¤ replaced by the symbol.
    /// Without an explicit negative subpattern, the minus sign precedes the positive prefix.
    /// </summary>
    private static string ApplyCldrCurrencyPattern(CurrencyPatternLayout layout, string formattedNumber, string symbol, bool isNegative, string negativeSign)
    {
        var hasNegativePattern = layout.NegativePrefix != null;
        var prefix = isNegative && hasNegativePattern ? layout.NegativePrefix! : layout.PositivePrefix;
        var suffix = isNegative && hasNegativePattern ? layout.NegativeSuffix! : layout.PositiveSuffix;

        var sb = StringBuilderPool.Get();
        try
        {
            if (isNegative && !hasNegativePattern)
            {
                sb.Append(negativeSign);
            }

            AppendAffix(sb, prefix, symbol, negativeSign, isPrefix: true);
            sb.Append(formattedNumber);
            AppendAffix(sb, suffix, symbol, negativeSign, isPrefix: false);

            return sb.ToString();
        }
        finally
        {
            StringBuilderPool.Return(sb);
        }
    }

    /// <summary>
    /// Splits a CLDR number subpattern into the text before and after its number part (#, 0-9, ',', '.', '@'),
    /// resolving quotes and replacing ¤ runs and '-' with placeholders.
    /// </summary>
    private static void SplitAffixes(string subpattern, out string prefix, out string suffix)
    {
        int first = -1, last = -1;
        var inQuote = false;
        for (var i = 0; i < subpattern.Length; i++)
        {
            var c = subpattern[i];
            if (c == '\'')
            {
                inQuote = !inQuote;
                continue;
            }

            if (!inQuote && (c == '#' || c == ',' || c == '.' || c == '@' || (c >= '0' && c <= '9')))
            {
                if (first < 0) first = i;
                last = i;
            }
        }

        if (first < 0)
        {
            prefix = ResolveAffix(subpattern);
            suffix = string.Empty;
            return;
        }

        prefix = ResolveAffix(subpattern.Substring(0, first));
        suffix = ResolveAffix(subpattern.Substring(last + 1));
    }

    /// <summary>
    /// Resolves a pattern affix: quotes delimit literal text ('' is an apostrophe), a ¤ run becomes
    /// <see cref="CurrencySymbolPlaceholder"/> and '-' becomes <see cref="MinusSignPlaceholder"/>.
    /// </summary>
    private static string ResolveAffix(string affix)
    {
        if (affix.Length == 0)
            return string.Empty;

        var sb = new StringBuilder(affix.Length);
        var inQuote = false;
        for (var i = 0; i < affix.Length; i++)
        {
            var c = affix[i];

            if (c == '\'')
            {
                if (i + 1 < affix.Length && affix[i + 1] == '\'')
                {
                    sb.Append('\'');
                    i++;
                }
                else
                {
                    inQuote = !inQuote;
                }
                continue;
            }

            if (inQuote)
            {
                sb.Append(c);
            }
            else if (c == CurrencySign)
            {
                while (i + 1 < affix.Length && affix[i + 1] == CurrencySign)
                {
                    i++;
                }
                sb.Append(CurrencySymbolPlaceholder);
            }
            else
            {
                sb.Append(c == '-' ? MinusSignPlaceholder : c);
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Appends a resolved affix, substituting the symbol and minus sign. Applies CLDR currency
    /// spacing where the symbol touches the number.
    /// </summary>
    private static void AppendAffix(StringBuilder sb, string affix, string symbol, string negativeSign, bool isPrefix)
    {
        for (var i = 0; i < affix.Length; i++)
        {
            var c = affix[i];

            if (c == CurrencySymbolPlaceholder)
            {
                var touchesNumber = isPrefix ? i == affix.Length - 1 : i == 0;

                if (!isPrefix && touchesNumber && symbol.Length > 0 && NeedsCurrencySpacing(symbol[0]))
                {
                    sb.Append(CurrencySpacing);
                }

                sb.Append(symbol);

                if (isPrefix && touchesNumber && symbol.Length > 0 && NeedsCurrencySpacing(symbol[symbol.Length - 1]))
                {
                    sb.Append(CurrencySpacing);
                }
            }
            else if (c == MinusSignPlaceholder)
            {
                sb.Append(negativeSign);
            }
            else
            {
                sb.Append(c);
            }
        }
    }

    private const char CurrencySign = '\u00A4';

    private static int FindUnquoted(string pattern, char target)
    {
        var inQuote = false;
        for (var i = 0; i < pattern.Length; i++)
        {
            if (pattern[i] == '\'')
            {
                inQuote = !inQuote;
            }
            else if (!inQuote && pattern[i] == target)
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>
    /// Places the symbol and sign around the formatted absolute number following the culture's
    /// currency patterns (e.g. "$n" for en, "n $" for ru), and applies CLDR currency spacing.
    /// </summary>
    private static string ApplyCurrencyPattern(string formattedNumber, string symbol, bool isNegative, NumberFormatInfo cultureFormat)
    {
        // Let .NET lay out the culture's positive/negative currency pattern around a one-digit
        // template, then substitute the real number and symbol into it.
        var templateFormat = (NumberFormatInfo)cultureFormat.Clone();
        templateFormat.CurrencySymbol = CurrencySymbolPlaceholder.ToString();
        templateFormat.CurrencyDecimalDigits = 0;
        var template = (isNegative ? -1 : 1).ToString(Formats.Currency, templateFormat);

        var sb = StringBuilderPool.Get();
        try
        {
            for (var i = 0; i < template.Length; i++)
            {
                var c = template[i];
                if (c == '1')
                {
                    sb.Append(formattedNumber);
                }
                else if (c == CurrencySymbolPlaceholder)
                {
                    // CLDR currency spacing: separate a letter-like symbol edge from an adjacent digit
                    if (i > 0 && template[i - 1] == '1' && symbol.Length > 0 && NeedsCurrencySpacing(symbol[0]))
                    {
                        sb.Append(CurrencySpacing);
                    }

                    sb.Append(symbol);

                    if (i + 1 < template.Length && template[i + 1] == '1' && symbol.Length > 0 && NeedsCurrencySpacing(symbol[symbol.Length - 1]))
                    {
                        sb.Append(CurrencySpacing);
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }

            return sb.ToString();
        }
        finally
        {
            StringBuilderPool.Return(sb);
        }
    }

    /// <summary>
    /// CLDR currency spacing applies when the symbol's edge character is neither a symbol (S*)
    /// nor a separator (Z*), i.e. <c>[[:^S:]&amp;[:^Z:]]</c>.
    /// </summary>
    private static bool NeedsCurrencySpacing(char c)
    {
        switch (char.GetUnicodeCategory(c))
        {
            case UnicodeCategory.MathSymbol:
            case UnicodeCategory.CurrencySymbol:
            case UnicodeCategory.ModifierSymbol:
            case UnicodeCategory.OtherSymbol:
            case UnicodeCategory.SpaceSeparator:
            case UnicodeCategory.LineSeparator:
            case UnicodeCategory.ParagraphSeparator:
                return false;
            default:
                return true;
        }
    }

    /// <summary>
    /// Invariant number format without grouping, used to derive plural operands from a formatted number.
    /// </summary>
    private static readonly NumberFormatInfo PluralOperandFormat = CreatePluralOperandFormat();

    private static NumberFormatInfo CreatePluralOperandFormat()
    {
        var nfi = (NumberFormatInfo)NumberFormatInfo.InvariantInfo.Clone();
        nfi.NumberGroupSeparator = Common.Empty;
        return nfi;
    }

    /// <summary>
    /// Builds CLDR plural operands from the number as it is displayed with the given format,
    /// so that the visible fraction digits (v, f, t, w) match the output, e.g. 1 formatted
    /// as "1.00" has v = 2 and is "other" in English.
    /// </summary>
    private static PluralContext GetPluralOperands(double absValue, string format)
    {
        // Fast path: a whole number shown without fraction digits has the integer's operands
        var dot = format.IndexOf(Symbols.FractionStart);
        var showsFractionDigits = dot >= 0 && format.IndexOf(Symbols.RequiredDigit, dot) >= 0;
        if (!showsFractionDigits && absValue <= int.MaxValue && absValue == Math.Floor(absValue))
        {
            return new PluralContext((int)absValue);
        }

        // The fraction operand is a long: beyond 18 fraction digits (past double precision anyway)
        // use the shortest round-trip form
        if (dot >= 0 && format.Length - dot - 1 > 18)
        {
            return new PluralContext(absValue);
        }

        return new PluralContext(absValue.ToString(format, PluralOperandFormat));
    }

    private static string FormatUnit(double value, NumberFormatOptions options, NumberFormatInfo nfi, ref FormatterContext ctx)
    {
        var format = BuildFormatString(options);
        var formattedNumber = value.ToString(format, nfi);
        var unit = options.Unit!;

        // Get unit display string based on display option and the plural form of the formatted number
        var pluralOperands = GetPluralOperands(Math.Abs(value), format);
        var unitString = GetUnitString(unit, options.UnitDisplay, pluralOperands, ref ctx);

        // CLDR patterns contain {0} placeholder for the number
        if (!string.IsNullOrEmpty(unitString) && unitString.Contains(List.Placeholders.First))
        {
            return unitString.Replace(List.Placeholders.First, formattedNumber);
        }

        // Fallback for patterns without placeholder or when unit not found
        return $"{formattedNumber} {unitString ?? unit}";
    }

    private static string GetUnitString(string unit, UnitDisplay display, PluralContext pluralOperands, ref FormatterContext ctx)
    {
        // Get unit display string from generated CLDR metadata
        // The metadata handles:
        // - Stripping ICU category prefixes (e.g., "length-meter" -> "meter")
        // - Resolving aliases (e.g., "metre" -> "meter")
        // - Locale fallback (exact -> base language -> English)
        var width = display switch
        {
            UnitDisplay.Long => Styles.Long,
            UnitDisplay.Narrow => Styles.Narrow,
            _ => Styles.Short
        };

        return UnitMetadata.GetUnitString(ref ctx, unit, width, pluralOperands);
    }

    private static string FormatScientific(double value, NumberFormatOptions options, CultureInfo culture)
    {
        var minFraction = options.MinimumFractionDigits ?? 2;
        var format = "0." + new string(Symbols.RequiredDigit, minFraction) + "E+0";
        return value.ToString(format, culture);
    }

    private static string FormatEngineering(double value, NumberFormatOptions options, CultureInfo culture)
    {
        if (value == 0) return "0";

        var exponent = (int)Math.Floor(Math.Log10(Math.Abs(value)));
        var engExponent = (exponent / 3) * 3;
        var mantissa = value / Math.Pow(10, engExponent);

        var minFraction = options.MinimumFractionDigits ?? 2;
        var format = "0." + new string(Symbols.RequiredDigit, minFraction);

        return mantissa.ToString(format, culture) + "E" + (engExponent >= 0 ? "+" : Common.Empty) + engExponent;
    }

    private static string FormatCompact(double value, NumberFormatOptions options, ref FormatterContext ctx, bool isLong)
    {
        if (Math.Abs(value) < Multipliers.CompactThreshold)
        {
            return FormatStandard(value, options, ref ctx);
        }

        var absValue = Math.Abs(value);
        var exponent = (int)Math.Floor(Math.Log10(absValue) / 3) * 3;
        var suffixIndex = exponent / 3;

        var suffixes = isLong ? CompactSuffixes.Long : CompactSuffixes.Short;
        if (suffixIndex >= suffixes.Length)
        {
            suffixIndex = suffixes.Length - 1;
            exponent = suffixIndex * 3;
        }

        var scaledValue = value / Math.Pow(10, exponent);

        // Format with appropriate precision
        var minFraction = options.MinimumFractionDigits ?? 0;
        var maxFraction = options.MaximumFractionDigits ?? 1;

        var nfi = (NumberFormatInfo)ctx.Culture.NumberFormat.Clone();
        nfi.NumberDecimalDigits = maxFraction;

        if (!options.UseGrouping)
        {
            nfi.NumberGroupSeparator = Common.Empty;
        }

        var formatted = scaledValue.ToString($"N{maxFraction}", nfi);

        // Remove trailing zeros if minFraction is 0
        if (minFraction == 0 && formatted.Contains(nfi.NumberDecimalSeparator))
        {
            formatted = formatted.TrimEnd(Symbols.RequiredDigit).TrimEnd(nfi.NumberDecimalSeparator.ToCharArray());
        }

        var result = formatted + suffixes[suffixIndex];

        // Handle currency for compact notation
        if (!string.IsNullOrEmpty(options.CurrencyCode))
        {
            result = FormatCompactWithCurrency(result, options, ref ctx);
        }

        return result;
    }

    private static string FormatCompactWithCurrency(string compactNumber, NumberFormatOptions options, ref FormatterContext ctx)
    {
        var currencyCode = options.CurrencyCode!;

        // Get the currency symbol based on display option
        string symbol;
        switch (options.CurrencyDisplay)
        {
            case CurrencyDisplay.Code:
                symbol = currencyCode.ToUpperInvariant();
                return $"{symbol} {compactNumber}";
            case CurrencyDisplay.Name:
                // For compact notation with name display, just prepend the code
                symbol = currencyCode.ToUpperInvariant();
                return $"{symbol} {compactNumber}";
            case CurrencyDisplay.NarrowSymbol:
                symbol = CurrencyMetadata.GetNarrowSymbol(ref ctx, currencyCode);
                break;
            default:
                symbol = CurrencyMetadata.GetSymbol(ref ctx, currencyCode);
                break;
        }

        // Apply the symbol based on the culture's currency pattern
        var nfi = ctx.Culture.NumberFormat;

        // Determine if number is negative
        var isNegative = compactNumber.StartsWith("-") || compactNumber.StartsWith(nfi.NegativeSign);
        if (isNegative)
        {
            // Remove the negative sign from the compact number, we'll add it back
            compactNumber = compactNumber.TrimStart('-').TrimStart(nfi.NegativeSign.ToCharArray());
        }

        // Format based on positive pattern (simplified)
        // Most common patterns are: $n (symbol prefix) or n$ (symbol suffix)
        // For simplicity, we'll use symbol prefix which is most common
        var result = $"{symbol}{compactNumber}";

        if (isNegative)
        {
            result = "-" + result;
        }

        return result;
    }

    private static string BuildFormatString(NumberFormatOptions options)
    {
        var minInt = options.MinimumIntegerDigits ?? 1;

        if (options.MinimumFractionDigits.HasValue || options.MaximumFractionDigits.HasValue)
        {
            var minFrac = options.MinimumFractionDigits ?? 0;
            var maxFrac = options.MaximumFractionDigits ?? minFrac;
            return BuildFormatString(minInt, options.UseGrouping, minFrac, maxFrac);
        }

        // Default: up to 3 decimal places (only when no minimum integer digits are requested)
        return BuildFormatString(minInt, options.UseGrouping, 0, minInt <= 1 ? 3 : 0);
    }

    /// <summary>
    /// Format strings for the common case of one minimum integer digit and fixed fraction digits,
    /// indexed by [grouping ? 1 : 0, fraction digits]: "0", "0.0", ..., "#,##0", "#,##0.0", ...
    /// </summary>
    private static readonly string[,] FixedFractionFormats = CreateFixedFractionFormats();

    private static string[,] CreateFixedFractionFormats()
    {
        var formats = new string[2, 5];
        for (var digits = 0; digits < 5; digits++)
        {
            var fraction = digits > 0 ? "." + new string(Symbols.RequiredDigit, digits) : string.Empty;
            formats[0, digits] = Symbols.RequiredDigit + fraction;
            formats[1, digits] = Formats.Grouped + fraction;
        }
        return formats;
    }

    private static string BuildFormatString(int minInt, bool useGrouping, int minFrac, int maxFrac)
    {
        if (minInt == 1 && minFrac == maxFrac && minFrac >= 0 && minFrac < 5)
        {
            return FixedFractionFormats[useGrouping ? 1 : 0, minFrac];
        }

        var sb = StringBuilderPool.Get();
        try
        {
            // Integer part
            if (useGrouping && minInt <= 1)
            {
                sb.Append(Formats.Grouped);
            }
            else if (useGrouping)
            {
                // With grouping and minimum digits, use format like #,000 for minInt=3
                sb.Append("#,");
                sb.Append(Symbols.RequiredDigit, minInt);
            }
            else
            {
                sb.Append(Symbols.RequiredDigit, minInt);
            }

            // Fraction part
            if (maxFrac > 0)
            {
                sb.Append(Symbols.FractionStart);
                sb.Append(Symbols.RequiredDigit, minFrac);
                sb.Append(Symbols.OptionalDigit, Math.Max(maxFrac - minFrac, 0));
            }

            return sb.ToString();
        }
        finally
        {
            StringBuilderPool.Return(sb);
        }
    }

    private static string ApplySignDisplay(string formatted, double value, NumberFormatOptions options, NumberFormatInfo nfi)
    {
        switch (options.SignDisplay)
        {
            case SignDisplay.Always:
                if (value > 0 && !formatted.StartsWith("+"))
                {
                    return "+" + formatted;
                }
                break;

            case SignDisplay.ExceptZero:
                if (value > 0)
                {
                    return "+" + formatted;
                }
                if (value == 0)
                {
                    // Remove negative sign if present
                    formatted = formatted.TrimStart(Common.DashChar);
                }
                break;

            case SignDisplay.Never:
                if (formatted.StartsWith("-") || formatted.StartsWith(nfi.NegativeSign))
                {
                    return formatted.TrimStart(Common.DashChar).TrimStart(nfi.NegativeSign.ToCharArray());
                }
                break;

            case SignDisplay.Accounting:
            case SignDisplay.AccountingAlways:
            case SignDisplay.AccountingExceptZero:
                if (value < 0)
                {
                    formatted = formatted.TrimStart(Common.DashChar).TrimStart(nfi.NegativeSign.ToCharArray());
                    return "(" + formatted + ")";
                }
                if (options.SignDisplay == SignDisplay.AccountingAlways && value > 0)
                {
                    return "+" + formatted;
                }
                if (options.SignDisplay == SignDisplay.AccountingExceptZero && value > 0)
                {
                    return "+" + formatted;
                }
                break;
        }

        return formatted;
    }
}