using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Rh.MessageFormat.Abstractions.Interfaces;
using Rh.MessageFormat.Ast.Elements;
using Rh.MessageFormat.Formatting.Formatters;
using Rh.MessageFormat.Formatting.Numbers;
using Rh.MessageFormat.Pools;
using static Rh.MessageFormat.Constants;

namespace Rh.MessageFormat.Formatting.Skeletons;

/// <summary>
/// Formats numbers according to <see cref="NumberFormatOptions"/>, following ICU number formatting:
/// rounding on the exact decimal value (half-even by default), the locale's CLDR percent, currency,
/// accounting and compact patterns, and the locale's numbering system.
/// </summary>
internal static class NumberSkeletonFormatter
{
    private static readonly NumberPrecision SkeletonDefaultPrecision = new() { Kind = PrecisionKind.Fraction, MinFraction = 0, MaxFraction = 6 };
    private static readonly NumberPrecision IntegerPrecision = new() { Kind = PrecisionKind.Fraction, MinFraction = 0, MaxFraction = 0 };
    private static readonly NumberPrecision CurrencyPrecision = new() { Kind = PrecisionKind.CurrencyStandard };

    private enum SignKind
    {
        None,
        Minus,
        Plus
    }

    /// <summary>
    /// Formats a number according to the given skeleton options.
    /// </summary>
    public static string Format(double value, NumberFormatOptions options, ref FormatterContext ctx)
    {
        var quantity = DecimalQuantity.FromDouble(value);
        var result = Format(quantity, options, ref ctx);
        quantity.Release();
        return result;
    }

    /// <summary>
    /// Formats a number according to the given skeleton options. The quantity is rounded in place.
    /// </summary>
    public static string Format(DecimalQuantity quantity, NumberFormatOptions options, ref FormatterContext ctx)
    {
        return FormatToParts(quantity, options, ref ctx).ToString();
    }

    /// <summary>
    /// Formats a number into its digits, affixes and unit, for number ranges. The quantity is rounded in place.
    /// With <paramref name="approximately"/>, the locale's approximately sign goes where the sign goes ("~5", "~-5").
    /// </summary>
    public static NumberParts FormatToParts(DecimalQuantity quantity, NumberFormatOptions options, ref FormatterContext ctx,
        bool approximately = false)
    {
        var approximatelySign = approximately ? GetApproximatelySign(ref ctx) : null;
        if (options.Scale != null)
        {
            quantity.Multiply(options.Scale);
        }

        if (quantity.IsSpecial)
        {
            return FormatStandard(quantity, options, ref ctx, approximatelySign);
        }

        return options.Notation switch
        {
            NumberNotation.Scientific => FormatScientific(quantity, options, ref ctx, engineering: false, approximatelySign),
            NumberNotation.Engineering => FormatScientific(quantity, options, ref ctx, engineering: true, approximatelySign),
            NumberNotation.CompactShort => FormatCompact(quantity, options, ref ctx, isLong: false, approximatelySign),
            NumberNotation.CompactLong => FormatCompact(quantity, options, ref ctx, isLong: true, approximatelySign),
            _ => FormatStandard(quantity, options, ref ctx, approximatelySign)
        };
    }

    private static string GetApproximatelySign(ref FormatterContext ctx)
    {
        return TryGetLocalePattern(ref ctx, static d => d.ApproximatelySign, out var sign)
            ? sign
            : Constants.Numbers.Symbols.Approximately;
    }

    #region Notations

    private static NumberParts FormatStandard(DecimalQuantity q, NumberFormatOptions o, ref FormatterContext ctx, string? approximatelySign)
    {
        // Ordinals keep their digits together unless the skeleton asks for grouping ("1000th")
        var grouping = o.IsOrdinal && o.Grouping == GroupingStrategy.Auto ? GroupingStrategy.Off : o.Grouping;
        var symbols = new NumberSymbols(ctx.Culture.NumberFormat, IsCurrency(o), grouping);
        var minFraction = ApplyPrecision(q, o, ref ctx);
        ApplyIntegerWidth(q, o);

        var body = TransformDigits(RenderDigits(q, o, minFraction, in symbols), o, ref ctx);
        return Finish(q, body, minFraction, o, ref ctx, in symbols, currencyLayout: null, approximatelySign);
    }

    /// <summary>
    /// Scientific (1.2345E4) and engineering (12.345E3) notation: the mantissa is rounded with the
    /// skeleton's precision (6 fraction digits by default).
    /// </summary>
    private static NumberParts FormatScientific(DecimalQuantity q, NumberFormatOptions o, ref FormatterContext ctx, bool engineering,
        string? approximatelySign)
    {
        var symbols = new NumberSymbols(ctx.Culture.NumberFormat, IsCurrency(o), o.Grouping);

        var exponent = 0;
        if (!q.IsZero)
        {
            exponent = engineering ? FloorDiv(q.Magnitude, 3) * 3 : q.Magnitude;
            q.MultiplyByPowerOfTen(-exponent);
        }

        var minFraction = ApplyPrecision(q, o, ref ctx);

        // Rounding may carry into the next power (9.9999999 -> 10)
        var limit = engineering ? 3 : 1;
        if (!q.IsZero && q.Magnitude >= limit)
        {
            var shift = engineering ? 3 : 1;
            q.MultiplyByPowerOfTen(-shift);
            exponent += shift;
            minFraction = ApplyPrecision(q, o, ref ctx);
        }

        var sb = StringBuilderPool.Get();
        try
        {
            AppendDigits(sb, q, o.MinimumIntegerDigits, o.MaximumIntegerDigits, minFraction, o.DecimalAlways, in symbols);
            sb.Append('E');

            if (exponent < 0)
            {
                sb.Append(symbols.Minus);
            }
            else if (o.ExponentSignDisplay == SignDisplay.Always ||
                     (o.ExponentSignDisplay == SignDisplay.ExceptZero && exponent > 0))
            {
                sb.Append(symbols.Plus);
            }

            var digits = Math.Abs(exponent).ToString(CultureInfo.InvariantCulture);
            sb.Append('0', Math.Max(o.MinExponentDigits - digits.Length, 0));
            sb.Append(digits);

            var body = TransformDigits(sb.ToString(), o, ref ctx);
            return Finish(q, body, minFraction, o, ref ctx, in symbols, currencyLayout: null, approximatelySign, hasExponent: true);
        }
        finally
        {
            StringBuilderPool.Return(sb);
        }
    }

    /// <summary>
    /// Compact notation with the locale's CLDR patterns ("1.2K", "1,2 Mio.", "1.2 thousand", "$1.2K").
    /// Without a precision stem the number keeps two significant digits below 100 and is rounded to an integer above.
    /// </summary>
    private static NumberParts FormatCompact(DecimalQuantity q, NumberFormatOptions o, ref FormatterContext ctx, bool isLong,
        string? approximatelySign)
    {
        var currencySymbolStyle = IsCurrency(o) && o.CurrencyDisplay != CurrencyDisplay.Name;
        var grouping = o.Grouping == GroupingStrategy.Auto ? GroupingStrategy.Min2 : o.Grouping;
        var symbols = new NumberSymbols(ctx.Culture.NumberFormat, IsCurrency(o), grouping);

        string? currencySymbol = null;
        char type;
        if (currencySymbolStyle)
        {
            currencySymbol = GetCurrencySymbol(o, ref ctx);
            type = currencySymbol.Length > 0 && NeedsCurrencySpacing(currencySymbol[currencySymbol.Length - 1]) ? 'a' : 'c';
        }
        else
        {
            type = isLong ? 'l' : 's';
        }

        var magnitude = q.IsZero ? 0 : q.Magnitude;
        var multiplier = GetCompactMultiplier(ref ctx, ref type, magnitude);
        q.MultiplyByPowerOfTen(multiplier);
        var minFraction = ApplyCompactPrecision(q, o, ref ctx);

        // Rounding may carry into the next magnitude (999,999 -> "1M", not "1000K")
        if (!q.IsZero && q.Magnitude != magnitude + multiplier)
        {
            var next = GetCompactMultiplier(ref ctx, ref type, magnitude + 1);
            if (next != multiplier)
            {
                q.MultiplyByPowerOfTen(next - multiplier);
                minFraction = ApplyCompactPrecision(q, o, ref ctx);
                multiplier = next;
            }
        }

        var patternMagnitude = q.IsZero ? 0 : q.Magnitude - multiplier;
        AffixLayout? layout = null;
        if (multiplier != 0)
        {
            var category = ctx.GetPluralForm(q.ToPluralOperands(minFraction));
            if (TryGetCompactPattern(ref ctx, type, Math.Min(patternMagnitude, MaxCompactPower), category, out var pattern))
            {
                layout = GetLayout(pattern);
            }
        }

        var body = TransformDigits(RenderDigits(q, o, minFraction, in symbols), o, ref ctx);

        var compactPrefix = string.Empty;
        var compactSuffix = string.Empty;
        if (layout != null && !currencySymbolStyle)
        {
            // "1.2" -> "1.2K"; the sign is added around it as for a plain number
            GetAffixes(layout, SignKind.None, in symbols, currencySymbol: null, permille: false, approximatelySign: null,
                out compactPrefix, out compactSuffix);
            layout = null;
        }

        return Finish(q, body, minFraction, o, ref ctx, in symbols, currencyLayout: layout, approximatelySign,
            compactPrefix: compactPrefix, compactSuffix: compactSuffix);
    }

    #endregion

    #region Units, percent, currency and sign

    /// <summary>
    /// Adds the sign and the unit, percent or currency around the formatted digits. The compact
    /// affixes of a number without a currency symbol go inside the sign and the percent sign.
    /// </summary>
    private static NumberParts Finish(DecimalQuantity q, string body, int minFraction, NumberFormatOptions o,
        ref FormatterContext ctx, in NumberSymbols symbols, AffixLayout? currencyLayout, string? approximatelySign,
        string compactPrefix = "", string compactSuffix = "", bool hasExponent = false)
    {
        var sign = ResolveSign(q, o.SignDisplay);

        if (HasLongNameOuter(o))
        {
            // The plural form follows the number as displayed ("1.0 meters")
            var category = PluralHelper.GetPluralCategory(ref ctx, q.ToPluralOperands(minFraction));
            return new NumberParts(body, hasExponent, SignPrefix(sign, in symbols, approximatelySign, compactPrefix), compactSuffix,
                GetOuterPattern(o, category, ref ctx), outerShareable: true, category);
        }

        if (IsCurrency(o) && !o.UnitHidden)
        {
            var symbol = GetCurrencySymbol(o, ref ctx);
            var layout = currencyLayout ?? GetCurrencyLayout(ref ctx, IsAccounting(o.SignDisplay));
            GetAffixes(layout, sign, in symbols, symbol, permille: false, approximatelySign, out var currencyPrefix, out var currencySuffix);
            return new NumberParts(body, hasExponent, currencyPrefix, currencySuffix, outer: null, outerShareable: false, pluralCategory: null);
        }

        if (o.IsPercent || o.IsPermille)
        {
            GetAffixes(GetPercentLayout(ref ctx), sign, in symbols, currencySymbol: null, permille: o.IsPermille,
                approximatelySign, out var percentPrefix, out var percentSuffix);
            return new NumberParts(body, hasExponent, string.Concat(percentPrefix, compactPrefix),
                string.Concat(compactSuffix, percentSuffix), outer: null, outerShareable: false, pluralCategory: null);
        }

        var prefix = SignPrefix(sign, in symbols, approximatelySign, compactPrefix);
        if (o.IsOrdinal)
        {
            var category = ctx.GetOrdinalForm(q.ToPluralOperands(minFraction));
            var suffix = GetOrdinalSuffix(category, ref ctx);
            return new NumberParts(body, hasExponent, prefix, compactSuffix,
                string.Concat(PatternPlaceholders.First, suffix), outerShareable: false, pluralCategory: null);
        }

        return new NumberParts(body, hasExponent, prefix, compactSuffix, outer: null, outerShareable: false, pluralCategory: null);
    }

    /// <summary>
    /// True when the number is written inside a unit or currency long name pattern ("{0} km", "{0} US dollars").
    /// </summary>
    private static bool HasLongNameOuter(NumberFormatOptions o)
    {
        if (o.UnitHidden)
        {
            return false;
        }

        return !string.IsNullOrEmpty(o.Unit) || !string.IsNullOrEmpty(o.PerUnit) ||
               (IsCurrency(o) && o.CurrencyDisplay == CurrencyDisplay.Name);
    }

    /// <summary>
    /// The unit or currency long name pattern of the given plural category, with "{0}" for the number,
    /// or null when the options have none. Number ranges use it for the plural form of the whole range.
    /// </summary>
    internal static string? GetOuterPattern(NumberFormatOptions o, string category, ref FormatterContext ctx)
    {
        if (!HasLongNameOuter(o))
        {
            return null;
        }

        return !string.IsNullOrEmpty(o.Unit) || !string.IsNullOrEmpty(o.PerUnit)
            ? FormatUnit(PatternPlaceholders.First, category, o, ref ctx)
            : FormatCurrencyLongName(PatternPlaceholders.First, category, o.CurrencyCode!, ref ctx);
    }

    private static string SignPrefix(SignKind sign, in NumberSymbols symbols, string? approximatelySign, string compactPrefix)
    {
        var signText = sign switch
        {
            SignKind.Minus => symbols.Minus,
            SignKind.Plus => symbols.Plus,
            _ => string.Empty
        };

        return approximatelySign == null && signText.Length == 0
            ? compactPrefix
            : string.Concat(approximatelySign, signText, compactPrefix);
    }

    /// <summary>
    /// The sign to show, decided on the rounded number: <c>sign-except-zero</c> shows no sign for a number
    /// that rounds to zero, and <c>sign-always</c> shows "+0".
    /// </summary>
    private static SignKind ResolveSign(DecimalQuantity q, SignDisplay display)
    {
        var negative = q.IsNegative && !q.IsNaN;
        var zero = q.IsZero || q.IsNaN;

        return display switch
        {
            SignDisplay.Always or SignDisplay.AccountingAlways => negative ? SignKind.Minus : SignKind.Plus,
            SignDisplay.Never => SignKind.None,
            SignDisplay.ExceptZero or SignDisplay.AccountingExceptZero => zero ? SignKind.None : negative ? SignKind.Minus : SignKind.Plus,
            SignDisplay.Negative or SignDisplay.AccountingNegative => negative && !zero ? SignKind.Minus : SignKind.None,
            _ => negative ? SignKind.Minus : SignKind.None
        };
    }

    private static bool IsAccounting(SignDisplay display)
    {
        return display is SignDisplay.Accounting or SignDisplay.AccountingAlways
            or SignDisplay.AccountingExceptZero or SignDisplay.AccountingNegative;
    }

    private static bool IsCurrency(NumberFormatOptions o) => !string.IsNullOrEmpty(o.CurrencyCode);

    private static string FormatUnit(string number, string category, NumberFormatOptions o, ref FormatterContext ctx)
    {
        var width = o.UnitDisplay switch
        {
            UnitDisplay.Long => Styles.Long,
            UnitDisplay.Narrow => Styles.Narrow,
            _ => Styles.Short
        };

        var unit = o.Unit == null ? null : o.ResolvedUnit ??= UnitMetadata.ResolveUnitId(ref ctx, o.Unit);
        if (!string.IsNullOrEmpty(o.PerUnit))
        {
            var perUnit = o.ResolvedPerUnit ??= UnitMetadata.ResolveUnitId(ref ctx, o.PerUnit!);
            return UnitMetadata.FormatPerUnitForCategory(ref ctx, number, unit, perUnit, width, category);
        }

        var unitString = UnitMetadata.GetUnitStringForCategory(ref ctx, unit!, width, category);

        if (!string.IsNullOrEmpty(unitString) && unitString.Contains(List.Placeholders.First))
        {
            return unitString.Replace(List.Placeholders.First, number);
        }

        return $"{number} {(string.IsNullOrEmpty(unitString) ? o.Unit : unitString)}";
    }

    /// <summary>
    /// Formats a currency with its long name (<c>unit-width-full-name</c>) using the locale's
    /// CLDR <c>unitPattern-count-*</c>, e.g. "{0} {1}" -> "1.00 US dollars".
    /// The plural form is selected from the formatted number, so its visible fraction digits count.
    /// </summary>
    private static string FormatCurrencyLongName(string number, string category, string currencyCode, ref FormatterContext ctx)
    {
        var displayName = CurrencyMetadata.GetDisplayName(ref ctx, currencyCode, category);
        var pattern = CurrencyMetadata.GetUnitPattern(ref ctx, category);

        return pattern
            .Replace(List.Placeholders.First, number)
            .Replace(List.Placeholders.Second, displayName);
    }

    private static string GetCurrencySymbol(NumberFormatOptions o, ref FormatterContext ctx)
    {
        var code = o.CurrencyCode!;
        return o.CurrencyDisplay switch
        {
            CurrencyDisplay.Code => code,
            CurrencyDisplay.NarrowSymbol => CurrencyMetadata.GetNarrowSymbol(ref ctx, code),
            _ => CurrencyMetadata.GetSymbol(ref ctx, code)
        };
    }

    private static string GetOrdinalSuffix(string ordinalCategory, ref FormatterContext ctx)
    {
        if (TryGetOrdinalSuffix(ctx.CldrDataProvider, ctx.Locale, ordinalCategory, out var suffix) ||
            (ctx.FallbackLocale != null && TryGetOrdinalSuffix(ctx.CldrDataProvider, ctx.FallbackLocale, ordinalCategory, out suffix)))
        {
            return suffix;
        }

        // Final fallback: English ordinal suffixes
        return ordinalCategory switch
        {
            Plurals.One => Constants.Numbers.EnglishOrdinalSuffixes.One,
            Plurals.Two => Constants.Numbers.EnglishOrdinalSuffixes.Two,
            Plurals.Few => Constants.Numbers.EnglishOrdinalSuffixes.Few,
            _ => Constants.Numbers.EnglishOrdinalSuffixes.Other
        };
    }

    private static bool TryGetOrdinalSuffix(ICldrDataProvider provider, string locale, string category, out string suffix)
    {
        if (provider.TryGetLocaleData(locale, out var data) && data != null)
        {
            if (data.TryGetOrdinalSuffix(category, out suffix) && suffix != null)
            {
                return true;
            }

            if (category != Plurals.Other && data.TryGetOrdinalSuffix(Plurals.Other, out suffix) && suffix != null)
            {
                return true;
            }
        }

        suffix = string.Empty;
        return false;
    }

    #endregion

    #region Rounding

    /// <summary>
    /// Rounds the quantity with the skeleton's precision and returns the minimum number of fraction digits to show.
    /// Without a precision stem, currencies use their CLDR digits, ordinals round to an integer and other
    /// numbers keep up to 6 fraction digits.
    /// </summary>
    private static int ApplyPrecision(DecimalQuantity q, NumberFormatOptions o, ref FormatterContext ctx)
    {
        var precision = o.Precision.Kind != PrecisionKind.Default ? o.Precision
            : IsCurrency(o) ? CurrencyPrecision
            : o.IsOrdinal ? IntegerPrecision
            : SkeletonDefaultPrecision;

        return ApplyPrecision(q, precision, o.RoundingMode, o.CurrencyCode, ref ctx);
    }

    internal static int ApplyPrecision(DecimalQuantity q, NumberPrecision p, RoundingMode mode, string? currencyCode, ref FormatterContext ctx)
    {
        if (q.IsSpecial)
        {
            return 0;
        }

        int minFraction;
        switch (p.Kind)
        {
            case PrecisionKind.Unlimited:
                minFraction = p.MinFraction;
                break;

            case PrecisionKind.Significant:
                minFraction = RoundSignificant(q, p.MinSignificant, p.MaxSignificant, mode);
                break;

            case PrecisionKind.FractionSignificant:
            {
                var fractionMagnitude = p.MaxFraction >= 0 ? -p.MaxFraction : int.MinValue;
                var significantMagnitude = q.IsZero ? int.MinValue : q.Magnitude - p.MaxSignificant + 1;
                var magnitude = p.Relaxed
                    ? Math.Min(fractionMagnitude, significantMagnitude)
                    : Math.Max(fractionMagnitude, significantMagnitude);
                if (magnitude != int.MinValue)
                {
                    q.RoundToMagnitude(magnitude, mode);
                }
                minFraction = p.MinFraction;
                break;
            }

            case PrecisionKind.Increment:
                q.RoundToIncrement(p.Increment!, mode);
                minFraction = p.MinFraction;
                break;

            case PrecisionKind.CurrencyStandard:
            case PrecisionKind.CurrencyCash:
                minFraction = RoundCurrency(q, currencyCode, p.Kind == PrecisionKind.CurrencyCash, mode, ref ctx);
                break;

            default:
                if (p.MaxFraction >= 0)
                {
                    q.RoundToMagnitude(-p.MaxFraction, mode);
                }
                minFraction = p.MinFraction;
                break;
        }

        if (p.HideIfWhole && q.IsInteger)
        {
            minFraction = 0;
        }

        return minFraction;
    }

    private static int RoundSignificant(DecimalQuantity q, int minSignificant, int maxSignificant, RoundingMode mode)
    {
        if (!q.IsZero && maxSignificant > 0)
        {
            q.RoundToMagnitude(q.Magnitude - maxSignificant + 1, mode);
        }

        // Zero counts as one integer digit: 0 with @@@ is "0.00"
        var magnitude = q.IsZero ? 0 : q.Magnitude;
        return Math.Max(0, minSignificant - magnitude - 1);
    }

    /// <summary>
    /// Rounds to the currency's CLDR digits (USD 2, JPY 0), or for cash to its cash digits and
    /// rounding increment (CHF 0.05).
    /// </summary>
    private static int RoundCurrency(DecimalQuantity q, string? currencyCode, bool cash, RoundingMode mode, ref FormatterContext ctx)
    {
        var provider = ctx.CldrDataProvider;
        var digits = ctx.Culture.NumberFormat.CurrencyDecimalDigits;
        var increment = 0;

        if (!string.IsNullOrEmpty(currencyCode))
        {
            if (cash && provider.TryGetCurrencyCashRounding(currencyCode!, out var cashDigits, out var cashIncrement))
            {
                digits = cashDigits;
                increment = cashIncrement;
            }
            else if (provider.TryGetCurrencyFractionDigits(currencyCode!, out var cldrDigits))
            {
                digits = cldrDigits;
            }
        }

        if (increment > 1)
        {
            var step = DecimalQuantity.FromLong(increment);
            step.MultiplyByPowerOfTen(-digits);
            q.RoundToIncrement(step, mode);
            step.Release();
        }
        else
        {
            q.RoundToMagnitude(-digits, mode);
        }

        return digits;
    }

    private static int ApplyCompactPrecision(DecimalQuantity q, NumberFormatOptions o, ref FormatterContext ctx)
    {
        if (o.Precision.Kind != PrecisionKind.Default)
        {
            return ApplyPrecision(q, o.Precision, o.RoundingMode, o.CurrencyCode, ref ctx);
        }

        // ICU: round to an integer, but keep at least two significant digits
        if (!q.IsZero)
        {
            q.RoundToMagnitude(Math.Min(0, q.Magnitude - 1), o.RoundingMode);
        }

        return 0;
    }

    private static void ApplyIntegerWidth(DecimalQuantity q, NumberFormatOptions o)
    {
        if (o.MaximumIntegerDigits >= 0)
        {
            q.TruncateAtOrAbove(o.MaximumIntegerDigits);
        }
    }

    private static int FloorDiv(int value, int divisor)
    {
        var quotient = value / divisor;
        return value % divisor != 0 && value < 0 ? quotient - 1 : quotient;
    }

    #endregion

    #region Digits

    /// <summary>
    /// Separators of the culture used to write the digits.
    /// </summary>
    private readonly struct NumberSymbols
    {
        public readonly string Decimal;
        public readonly string Group;
        public readonly string Minus;
        public readonly string Plus;
        public readonly string Percent;
        public readonly string Permille;
        public readonly string NaN;
        public readonly int PrimaryGroup;
        public readonly int SecondaryGroup;
        public readonly GroupingStrategy Grouping;

        public NumberSymbols(NumberFormatInfo nfi, bool currency, GroupingStrategy grouping)
        {
            Decimal = currency ? nfi.CurrencyDecimalSeparator : nfi.NumberDecimalSeparator;
            Group = currency ? nfi.CurrencyGroupSeparator : nfi.NumberGroupSeparator;
            Minus = nfi.NegativeSign;
            Plus = nfi.PositiveSign;
            Percent = nfi.PercentSymbol;
            Permille = nfi.PerMilleSymbol;
            NaN = nfi.NaNSymbol;
            Grouping = grouping;

            if (grouping == GroupingStrategy.Thousands)
            {
                PrimaryGroup = 3;
                SecondaryGroup = 3;
            }
            else
            {
                var sizes = GroupSizes.Of(nfi);
                PrimaryGroup = currency ? sizes.CurrencyPrimary : sizes.NumberPrimary;
                SecondaryGroup = currency ? sizes.CurrencySecondary : sizes.NumberSecondary;
            }
        }
    }

    /// <summary>
    /// The group sizes of a <see cref="NumberFormatInfo"/>, read once: its NumberGroupSizes and CurrencyGroupSizes
    /// properties copy their arrays on every read. The entries go away with the NumberFormatInfo.
    /// </summary>
    private sealed class GroupSizes
    {
        private const int DefaultGroupSize = 3;

        private static readonly ConditionalWeakTable<NumberFormatInfo, GroupSizes> Cache = new();

        public readonly int NumberPrimary;
        public readonly int NumberSecondary;
        public readonly int CurrencyPrimary;
        public readonly int CurrencySecondary;

        private GroupSizes(NumberFormatInfo nfi)
        {
            Read(nfi.NumberGroupSizes, out NumberPrimary, out NumberSecondary);
            Read(nfi.CurrencyGroupSizes, out CurrencyPrimary, out CurrencySecondary);
        }

        public static GroupSizes Of(NumberFormatInfo nfi)
        {
            // A writable NumberFormatInfo can still change its sizes
            if (!nfi.IsReadOnly)
            {
                return new GroupSizes(nfi);
            }

            return Cache.TryGetValue(nfi, out var sizes)
                ? sizes
                : Cache.GetValue(nfi, static n => new GroupSizes(n));
        }

        private static void Read(int[] sizes, out int primary, out int secondary)
        {
            primary = sizes.Length > 0 ? sizes[0] : DefaultGroupSize;
            secondary = sizes.Length > 1 ? sizes[1] : primary;
        }
    }

    private static string RenderDigits(DecimalQuantity q, NumberFormatOptions o, int minFraction, in NumberSymbols symbols)
    {
        if (q.IsNaN)
        {
            return symbols.NaN;
        }

        if (q.IsInfinity)
        {
            return Constants.Numbers.Special.InfinitySign;
        }

        var sb = StringBuilderPool.Get();
        try
        {
            AppendDigits(sb, q, o.MinimumIntegerDigits, o.MaximumIntegerDigits, minFraction, o.DecimalAlways, in symbols);
            return sb.ToString();
        }
        finally
        {
            StringBuilderPool.Return(sb);
        }
    }

    private static void AppendDigits(StringBuilder sb, DecimalQuantity q, int minInteger, int maxInteger, int minFraction,
        bool decimalAlways, in NumberSymbols symbols)
    {
        var integerDigits = Math.Max(minInteger, q.IsZero || q.Magnitude < 0 ? 0 : q.Magnitude + 1);
        if (maxInteger >= 0)
        {
            integerDigits = Math.Min(integerDigits, maxInteger);
        }

        var fractionDigits = Math.Max(minFraction, q.IsInteger ? 0 : -q.LowestPower);

        var primary = symbols.PrimaryGroup;
        var secondary = symbols.SecondaryGroup;
        var grouping = primary > 0 && symbols.Group.Length > 0 && symbols.Grouping switch
        {
            GroupingStrategy.Off => false,
            GroupingStrategy.Min2 => integerDigits >= primary + 2,
            _ => integerDigits > primary
        };

        for (var power = integerDigits - 1; power >= 0; power--)
        {
            sb.Append((char)('0' + q.GetDigit(power)));

            if (grouping && power > 0 &&
                (power == primary || (secondary > 0 && power > primary && (power - primary) % secondary == 0)))
            {
                sb.Append(symbols.Group);
            }
        }

        if (fractionDigits > 0 || decimalAlways)
        {
            if (integerDigits == 0 && fractionDigits == 0)
            {
                sb.Append('0');
            }

            sb.Append(symbols.Decimal);
        }

        for (var power = -1; power >= -fractionDigits; power--)
        {
            sb.Append((char)('0' + q.GetDigit(power)));
        }

        if (integerDigits == 0 && fractionDigits == 0 && !decimalAlways)
        {
            sb.Append('0');
        }
    }

    /// <summary>
    /// Writes the digits in the skeleton's numbering system, or the locale's default one (fa: ۱۲۳).
    /// </summary>
    private static string TransformDigits(string digits, NumberFormatOptions o, ref FormatterContext ctx)
    {
        return o.NumberingSystem switch
        {
            null => ctx.TransformDigits(digits),
            NumberingSystems.Latin => digits,
            var system => ctx.TransformDigits(digits, system)
        };
    }

    #endregion

    #region Patterns

    /// <summary>
    /// A CLDR number pattern split into the text around its number part. Quotes are resolved and the
    /// special characters (¤ - + % ‰) are stored as placeholders.
    /// </summary>
    private sealed class AffixLayout
    {
        public string PositivePrefix = string.Empty;
        public string PositiveSuffix = string.Empty;

        /// <summary>Null when the pattern has no explicit negative subpattern.</summary>
        public string? NegativePrefix;
        public string? NegativeSuffix;

        /// <summary>True when the negative subpattern shows a minus sign (and not, say, parentheses).</summary>
        public bool NegativeHasMinus;
    }

    private const char CurrencyPlaceholder = '';
    private const char MinusPlaceholder = '';
    private const char PercentPlaceholder = '';
    private const char PermillePlaceholder = '';
    private const char PlusPlaceholder = '';
    private const char CurrencySign = '¤';

    /// <summary>
    /// Non-breaking space that CLDR currency spacing inserts between a digit and a currency
    /// symbol that ends (or starts) with a letter, e.g. "USD 1.00".
    /// </summary>
    private const char CurrencySpacing = ' ';

    private const int MaxCompactPower = 14;

    private const string DefaultPercentPattern = "#,##0%";

    /// <summary>
    /// Parsed patterns, keyed by the pattern string. The keys come from the locale data, not from
    /// user input, and locales share a few hundred distinct patterns, so the cache stays small.
    /// </summary>
    private static readonly ConcurrentDictionary<string, AffixLayout> Layouts = new(StringComparer.Ordinal);

    private static AffixLayout GetLayout(string pattern)
    {
        return Layouts.GetOrAdd(pattern, static p => ParsePattern(p));
    }

    private static AffixLayout GetPercentLayout(ref FormatterContext ctx)
    {
        return GetLayout(TryGetLocalePattern(ref ctx, static d => d.PercentPattern, out var pattern) ? pattern : DefaultPercentPattern);
    }

    private static AffixLayout GetCurrencyLayout(ref FormatterContext ctx, bool accounting)
    {
        if (accounting && TryGetLocalePattern(ref ctx, static d => d.AccountingCurrencyPattern, out var accountingPattern))
        {
            return GetLayout(accountingPattern);
        }

        if (TryGetLocalePattern(ref ctx, static d => d.CurrencyPattern, out var pattern))
        {
            return GetLayout(pattern);
        }

        return GetLayout(GetCulturePattern(ctx.Culture.NumberFormat, accounting));
    }

    /// <summary>
    /// Gets a CLDR pattern of the exact locale or of its base language.
    /// </summary>
    internal static bool TryGetLocalePattern(ref FormatterContext ctx, Func<ICldrLocaleData, string?> selector, out string pattern)
    {
        var provider = ctx.CldrDataProvider;

        if (provider.TryGetLocaleData(ctx.Locale, out var data) && data != null && selector(data) is { Length: > 0 } exact)
        {
            pattern = exact;
            return true;
        }

        var baseLocale = LocaleHelper.GetBaseLocale(ctx.Locale);
        if (baseLocale != null && provider.TryGetLocaleData(baseLocale, out data) && data != null &&
            selector(data) is { Length: > 0 } inherited)
        {
            pattern = inherited;
            return true;
        }

        pattern = string.Empty;
        return false;
    }

    /// <summary>
    /// Builds a CLDR-style currency pattern from the culture's .NET currency patterns, for locales
    /// without CLDR data.
    /// </summary>
    private static string GetCulturePattern(NumberFormatInfo cultureFormat, bool accounting)
    {
        var template = (NumberFormatInfo)cultureFormat.Clone();
        template.CurrencySymbol = CurrencySign.ToString();
        template.CurrencyDecimalDigits = 0;
        template.NegativeSign = Constants.Numbers.Symbols.Minus.ToString();

        var positive = 1.ToString(Constants.Numbers.Formats.Currency, template).Replace(Constants.Numbers.Patterns.SampleDigit, Constants.Numbers.Patterns.CurrencyNumber);
        var negative = (-1).ToString(Constants.Numbers.Formats.Currency, template).Replace(Constants.Numbers.Patterns.SampleDigit, Constants.Numbers.Patterns.CurrencyNumber);
        return accounting
            ? $"{positive}{Constants.Numbers.Patterns.SubpatternSeparator}{Constants.Numbers.Patterns.AccountingOpen}{positive}{Constants.Numbers.Patterns.AccountingClose}"
            : $"{positive}{Constants.Numbers.Patterns.SubpatternSeparator}{negative}";
    }

    private static AffixLayout ParsePattern(string pattern)
    {
        var layout = new AffixLayout();
        var separator = FindUnquoted(pattern, ';');

        SplitAffixes(separator >= 0 ? pattern.Substring(0, separator) : pattern,
            out layout.PositivePrefix, out layout.PositiveSuffix);

        if (separator >= 0)
        {
            SplitAffixes(pattern.Substring(separator + 1), out var negativePrefix, out var negativeSuffix);
            layout.NegativePrefix = negativePrefix;
            layout.NegativeSuffix = negativeSuffix;
            layout.NegativeHasMinus = negativePrefix.IndexOf(MinusPlaceholder) >= 0 || negativeSuffix.IndexOf(MinusPlaceholder) >= 0;
        }

        return layout;
    }

    /// <summary>
    /// Gets the sign, currency symbol, percent sign and pattern text that go before and after the digits.
    /// Without an explicit negative subpattern the sign precedes the positive prefix ("-$5.00");
    /// a plus sign takes the place of the minus in a negative subpattern ("+5,00 €").
    /// </summary>
    private static void GetAffixes(AffixLayout layout, SignKind sign, in NumberSymbols symbols,
        string? currencySymbol, bool permille, string? approximatelySign, out string prefixText, out string suffixText)
    {
        // As in ICU, the approximately sign goes where the sign goes: "~5", "~-5", "~+5"
        var useNegative = layout.NegativePrefix != null &&
                          (sign == SignKind.Minus ||
                           ((sign == SignKind.Plus || approximatelySign != null) && layout.NegativeHasMinus));
        var prefix = useNegative ? layout.NegativePrefix! : layout.PositivePrefix;
        var suffix = useNegative ? layout.NegativeSuffix! : layout.PositiveSuffix;
        var signText = sign switch
        {
            SignKind.Plus => symbols.Plus,
            SignKind.Minus => symbols.Minus,
            _ => approximatelySign != null ? string.Empty : symbols.Minus
        };
        var signSymbol = approximatelySign == null ? signText : string.Concat(approximatelySign, signText);

        var sb = StringBuilderPool.Get();
        try
        {
            if (!useNegative && (sign != SignKind.None || approximatelySign != null))
            {
                sb.Append(signSymbol);
            }

            AppendAffix(sb, prefix, currencySymbol, signSymbol, in symbols, permille, isPrefix: true);
            prefixText = sb.ToString();

            sb.Clear();
            AppendAffix(sb, suffix, currencySymbol, signSymbol, in symbols, permille, isPrefix: false);
            suffixText = sb.ToString();
        }
        finally
        {
            StringBuilderPool.Return(sb);
        }
    }

    /// <summary>
    /// Appends a resolved affix, substituting its placeholders. Applies CLDR currency spacing where the
    /// symbol touches the number.
    /// </summary>
    private static void AppendAffix(StringBuilder sb, string affix, string? currencySymbol, string signSymbol,
        in NumberSymbols symbols, bool permille, bool isPrefix)
    {
        for (var i = 0; i < affix.Length; i++)
        {
            var c = affix[i];
            switch (c)
            {
                case CurrencyPlaceholder:
                {
                    var symbol = currencySymbol ?? string.Empty;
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
                    break;
                }
                case MinusPlaceholder:
                    sb.Append(signSymbol);
                    break;
                case PlusPlaceholder:
                    sb.Append(symbols.Plus);
                    break;
                case PercentPlaceholder:
                    // Permille uses the percent pattern with the per mille sign
                    sb.Append(permille ? symbols.Permille : symbols.Percent);
                    break;
                case PermillePlaceholder:
                    sb.Append(symbols.Permille);
                    break;
                default:
                    sb.Append(c);
                    break;
            }
        }
    }

    /// <summary>
    /// Splits a CLDR number subpattern into the text before and after its number part (#, 0-9, ',', '.', '@'),
    /// resolving quotes and replacing the special characters with placeholders.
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
                if (first < 0)
                {
                    first = i;
                }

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

    private static string ResolveAffix(string affix)
    {
        if (affix.Length == 0)
        {
            return string.Empty;
        }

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
                continue;
            }

            switch (c)
            {
                case CurrencySign:
                    while (i + 1 < affix.Length && affix[i + 1] == CurrencySign)
                    {
                        i++;
                    }
                    sb.Append(CurrencyPlaceholder);
                    break;
                case '-':
                    sb.Append(MinusPlaceholder);
                    break;
                case '+':
                    sb.Append(PlusPlaceholder);
                    break;
                case '%':
                    sb.Append(PercentPlaceholder);
                    break;
                case '‰':
                    sb.Append(PermillePlaceholder);
                    break;
                default:
                    sb.Append(c);
                    break;
            }
        }

        return sb.ToString();
    }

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

    #endregion

    #region Compact data

    private static readonly string[] Powers = CreatePowers();

    private static string[] CreatePowers()
    {
        var powers = new string[MaxCompactPower + 1];
        var value = 1L;
        for (var i = 0; i <= MaxCompactPower; i++)
        {
            powers[i] = value.ToString(CultureInfo.InvariantCulture);
            value *= 10;
        }
        return powers;
    }

    /// <summary>
    /// The power of ten to multiply by for the compact pattern of a magnitude: -3 for "0K" at 1000,
    /// -3 for "00K" at 10,000, 0 where the locale has no compact form ("0").
    /// A missing <c>alphaNextToNumber</c> currency pattern falls back to the plain currency one.
    /// </summary>
    private static int GetCompactMultiplier(ref FormatterContext ctx, ref char type, int magnitude)
    {
        if (magnitude < 3)
        {
            return 0;
        }

        var power = Math.Min(magnitude, MaxCompactPower);
        if (!TryGetCompactPattern(ref ctx, type, power, Plurals.Other, out var pattern))
        {
            if (type != 'a' || !TryGetCompactPattern(ref ctx, 'c', power, Plurals.Other, out pattern))
            {
                return 0;
            }

            type = 'c';
        }

        var zeros = CountZeros(pattern);
        if (zeros == 0 || pattern == Constants.Numbers.Patterns.NoCompactForm)
        {
            return 0;
        }

        return -(power - zeros + 1);
    }

    private static int CountZeros(string pattern)
    {
        var zeros = 0;
        var inQuote = false;
        foreach (var c in pattern)
        {
            if (c == '\'')
            {
                inQuote = !inQuote;
            }
            else if (c == '0' && !inQuote)
            {
                zeros++;
            }
        }
        return zeros;
    }

    /// <summary>
    /// Gets the compact pattern for a type ('s' short, 'l' long, 'c' currency, 'a' currency next to a letter
    /// symbol), power of ten and plural category: from the locale, its base language, then English (as ICU
    /// falls back to root). The plural category falls back to "other".
    /// </summary>
    private static bool TryGetCompactPattern(ref FormatterContext ctx, char type, int power, string category, out string pattern)
    {
        var provider = ctx.CldrDataProvider;
        var exactKey = GetCompactKey(type, power, category);
        var otherKey = category == Plurals.Other ? exactKey : GetCompactKey(type, power, Plurals.Other);

        var baseLocale = LocaleHelper.GetBaseLocale(ctx.Locale);
        for (var i = 0; i < 3; i++)
        {
            var locale = i switch { 0 => ctx.Locale, 1 => baseLocale, _ => Locales.English };
            if (locale != null && provider.TryGetLocaleData(locale, out var data) && data != null &&
                (data.TryGetCompactPattern(exactKey, out pattern) || data.TryGetCompactPattern(otherKey, out pattern)))
            {
                return true;
            }
        }

        // No CLDR data for the locale or English: built-in English patterns, as ICU falls back to root
        if (power >= 3)
        {
            var zeros = new string(Constants.Numbers.Symbols.RequiredDigit, power % 3 + 1);
            var group = Math.Min(power / 3, Constants.Numbers.CompactSuffixes.Short.Length - 1);
            pattern = type switch
            {
                'l' => zeros + Constants.Numbers.CompactSuffixes.Long[group],
                'c' => string.Concat(CurrencySign.ToString(), zeros, Constants.Numbers.CompactSuffixes.Short[group]),
                'a' => string.Concat(CurrencySign.ToString(), Constants.Numbers.Symbols.NoBreakSpace.ToString(), zeros, Constants.Numbers.CompactSuffixes.Short[group]),
                _ => zeros + Constants.Numbers.CompactSuffixes.Short[group]
            };
            return true;
        }

        pattern = string.Empty;
        return false;
    }

    /// <summary>The CLDR key of a compact pattern: "s:1000:one".</summary>
    private static string GetCompactKey(char type, int power, string category)
    {
        var separator = Constants.Numbers.Patterns.CompactKeySeparator.ToString();
        return string.Concat(type.ToString(), separator, Powers[power], separator, category);
    }

    #endregion
}
