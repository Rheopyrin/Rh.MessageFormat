using System;
using Rh.MessageFormat.Exceptions;
using Rh.MessageFormat.Formatting.Numbers;

namespace Rh.MessageFormat.Formatting.Skeletons;

/// <summary>
/// Parses ICU number skeletons (the text after <c>::</c>) into <see cref="NumberFormatOptions"/>.
/// Follows the ICU skeleton syntax, long and concise forms, and rejects unknown tokens.
/// See https://unicode-org.github.io/icu/userguide/format_parse/numbers/skeletons.html
/// </summary>
internal static class NumberSkeletonParser
{
    /// <summary>
    /// Parses a number skeleton string into options.
    /// </summary>
    /// <param name="skeleton">The skeleton string (without :: prefix).</param>
    /// <exception cref="MessageFormatterException">The skeleton has an unknown or invalid token.</exception>
    public static NumberFormatOptions Parse(string skeleton)
    {
        var options = new NumberFormatOptions();

        if (string.IsNullOrWhiteSpace(skeleton))
        {
            return options;
        }

        foreach (var token in skeleton.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            ParseToken(token, options);
        }

        return options;
    }

    private static void ParseToken(string token, NumberFormatOptions options)
    {
        var slash = token.IndexOf('/');
        var stem = slash < 0 ? token : token.Substring(0, slash);
        var optionText = slash < 0 ? null : token.Substring(slash + 1);

        // Precision: .00##, .00+, .##/@@@+, .00/w, @@@, @@#, @@+
        if (stem.Length > 0 && (stem[0] == '.' || stem[0] == '@'))
        {
            ParsePrecision(token, stem, optionText, options);
            return;
        }

        // Concise scientific: E0, EE0, E00, E+!0, EE+?00
        if (stem.Length > 1 && stem[0] == 'E' && optionText == null && TryParseConciseScientific(stem, options))
        {
            return;
        }

        // Concise integer width: 000 (minimum integer digits)
        if (stem.Length > 0 && stem[0] == '0' && optionText == null && IsAll(stem, '0'))
        {
            options.MinimumIntegerDigits = stem.Length;
            options.MaximumIntegerDigits = -1;
            return;
        }

        if (optionText != null)
        {
            ParseStemWithOption(token, stem, optionText, options);
            return;
        }

        switch (token)
        {
            // Units
            case Constants.Numbers.Skeleton.Percent:
            case Constants.Numbers.Skeleton.PercentToken:
                options.IsPercent = true;
                return;
            case Constants.Numbers.Skeleton.PercentX100:
                options.IsPercent = true;
                options.Scale = DecimalQuantity.FromLong(100);
                return;
            case Constants.Numbers.Skeleton.Permille:
                options.IsPermille = true;
                return;
            case Constants.Numbers.Skeleton.BaseUnit:
                return;
            case Constants.Numbers.Skeleton.Ordinal:
                options.IsOrdinal = true;
                return;

            // Notation
            case Constants.Numbers.Skeleton.CompactShort:
            case Constants.Numbers.Skeleton.CompactShortToken:
                options.Notation = NumberNotation.CompactShort;
                return;
            case Constants.Numbers.Skeleton.CompactLong:
            case Constants.Numbers.Skeleton.CompactLongToken:
                options.Notation = NumberNotation.CompactLong;
                return;
            case Constants.Numbers.Skeleton.Scientific:
                options.Notation = NumberNotation.Scientific;
                return;
            case Constants.Numbers.Skeleton.Engineering:
                options.Notation = NumberNotation.Engineering;
                return;
            case Constants.Numbers.Skeleton.NotationSimple:
                options.Notation = NumberNotation.Standard;
                return;

            // Precision
            case Constants.Numbers.Skeleton.PrecisionInteger:
                SetFraction(options, 0, 0);
                return;
            case Constants.Numbers.Skeleton.PrecisionUnlimited:
                options.Precision = new NumberPrecision { Kind = PrecisionKind.Unlimited };
                return;
            case Constants.Numbers.Skeleton.PrecisionCurrencyStandard:
                options.Precision = new NumberPrecision { Kind = PrecisionKind.CurrencyStandard };
                return;
            case Constants.Numbers.Skeleton.PrecisionCurrencyCash:
                options.Precision = new NumberPrecision { Kind = PrecisionKind.CurrencyCash };
                return;

            // Rounding mode
            case Constants.Numbers.Skeleton.RoundingCeiling: options.RoundingMode = RoundingMode.Ceiling; return;
            case Constants.Numbers.Skeleton.RoundingFloor: options.RoundingMode = RoundingMode.Floor; return;
            case Constants.Numbers.Skeleton.RoundingDown: options.RoundingMode = RoundingMode.Down; return;
            case Constants.Numbers.Skeleton.RoundingUp: options.RoundingMode = RoundingMode.Up; return;
            case Constants.Numbers.Skeleton.RoundingHalfEven: options.RoundingMode = RoundingMode.HalfEven; return;
            case Constants.Numbers.Skeleton.RoundingHalfOdd: options.RoundingMode = RoundingMode.HalfOdd; return;
            case Constants.Numbers.Skeleton.RoundingHalfCeiling: options.RoundingMode = RoundingMode.HalfCeiling; return;
            case Constants.Numbers.Skeleton.RoundingHalfFloor: options.RoundingMode = RoundingMode.HalfFloor; return;
            case Constants.Numbers.Skeleton.RoundingHalfDown: options.RoundingMode = RoundingMode.HalfDown; return;
            case Constants.Numbers.Skeleton.RoundingHalfUp: options.RoundingMode = RoundingMode.HalfUp; return;
            case Constants.Numbers.Skeleton.RoundingUnnecessary: options.RoundingMode = RoundingMode.Unnecessary; return;

            // Integer width
            case Constants.Numbers.Skeleton.IntegerWidthTrunc:
                options.MinimumIntegerDigits = 0;
                options.MaximumIntegerDigits = 0;
                return;

            // Grouping
            case Constants.Numbers.Skeleton.GroupOff:
            case Constants.Numbers.Skeleton.GroupOffToken:
                options.Grouping = GroupingStrategy.Off;
                return;
            case Constants.Numbers.Skeleton.GroupMin2:
            case Constants.Numbers.Skeleton.GroupMin2Token:
                options.Grouping = GroupingStrategy.Min2;
                return;
            case Constants.Numbers.Skeleton.GroupAuto:
                options.Grouping = GroupingStrategy.Auto;
                return;
            case Constants.Numbers.Skeleton.GroupOnAligned:
            case Constants.Numbers.Skeleton.GroupAlways:
            case Constants.Numbers.Skeleton.GroupAlwaysToken:
                options.Grouping = GroupingStrategy.Always;
                return;
            case Constants.Numbers.Skeleton.GroupThousands:
            case Constants.Numbers.Skeleton.GroupThousandsToken:
                options.Grouping = GroupingStrategy.Thousands;
                return;

            // Numbering system
            case Constants.Numbers.Skeleton.Latin:
                options.NumberingSystem = Constants.NumberingSystems.Latin;
                return;

            // Sign display
            case Constants.Numbers.Skeleton.SignAuto: options.SignDisplay = SignDisplay.Auto; return;
            case Constants.Numbers.Skeleton.SignAlways:
            case Constants.Numbers.Skeleton.SignAlwaysToken:
                options.SignDisplay = SignDisplay.Always;
                return;
            case Constants.Numbers.Skeleton.SignNever:
            case Constants.Numbers.Skeleton.SignNeverToken:
                options.SignDisplay = SignDisplay.Never;
                return;
            case Constants.Numbers.Skeleton.SignExceptZero:
            case Constants.Numbers.Skeleton.SignExceptZeroToken:
                options.SignDisplay = SignDisplay.ExceptZero;
                return;
            case Constants.Numbers.Skeleton.SignNegative:
            case Constants.Numbers.Skeleton.SignNegativeToken:
                options.SignDisplay = SignDisplay.Negative;
                return;
            case Constants.Numbers.Skeleton.SignAccounting:
            case Constants.Numbers.Skeleton.AccountingToken:
                options.SignDisplay = SignDisplay.Accounting;
                return;
            case Constants.Numbers.Skeleton.SignAccountingAlways:
            case Constants.Numbers.Skeleton.AccountingAlwaysToken:
                options.SignDisplay = SignDisplay.AccountingAlways;
                return;
            case Constants.Numbers.Skeleton.SignAccountingExceptZero:
            case Constants.Numbers.Skeleton.AccountingExceptZeroToken:
                options.SignDisplay = SignDisplay.AccountingExceptZero;
                return;
            case Constants.Numbers.Skeleton.SignAccountingNegative:
            case Constants.Numbers.Skeleton.AccountingNegativeToken:
                options.SignDisplay = SignDisplay.AccountingNegative;
                return;

            // Unit width
            case Constants.Numbers.Skeleton.UnitWidthNarrow:
                options.UnitDisplay = UnitDisplay.Narrow;
                options.CurrencyDisplay = CurrencyDisplay.NarrowSymbol;
                return;
            case Constants.Numbers.Skeleton.UnitWidthShort:
            case Constants.Numbers.Skeleton.UnitWidthFormal:
            case Constants.Numbers.Skeleton.UnitWidthVariant:
            case Constants.Numbers.Skeleton.CurrencySymbol:
                options.UnitDisplay = UnitDisplay.Short;
                options.CurrencyDisplay = CurrencyDisplay.Symbol;
                return;
            case Constants.Numbers.Skeleton.CurrencyNarrowSymbol:
                options.CurrencyDisplay = CurrencyDisplay.NarrowSymbol;
                return;
            case Constants.Numbers.Skeleton.UnitWidthFullName:
                options.UnitDisplay = UnitDisplay.Long;
                options.CurrencyDisplay = CurrencyDisplay.Name;
                return;
            case Constants.Numbers.Skeleton.UnitWidthIsoCode:
                options.CurrencyDisplay = CurrencyDisplay.Code;
                return;
            case Constants.Numbers.Skeleton.UnitWidthHidden:
                options.UnitHidden = true;
                return;

            // Decimal separator
            case Constants.Numbers.Skeleton.DecimalAuto:
                options.DecimalAlways = false;
                return;
            case Constants.Numbers.Skeleton.DecimalAlways:
                options.DecimalAlways = true;
                return;
        }

        throw Invalid(token, "unknown token");
    }

    private static void ParseStemWithOption(string token, string stem, string option, NumberFormatOptions options)
    {
        switch (stem)
        {
            case Constants.Numbers.Skeleton.CurrencyStem:
                if (option.Length != 3 || !IsAsciiLetters(option))
                {
                    throw Invalid(token, "the currency must be a 3-letter ISO 4217 code");
                }
                options.CurrencyCode = option.ToUpperInvariant();
                return;

            case Constants.Numbers.Skeleton.MeasureUnitStem:
            case Constants.Numbers.Skeleton.UnitStem:
                RequireOption(token, option);
                options.Unit = option;
                return;

            case Constants.Numbers.Skeleton.PerMeasureUnitStem:
                RequireOption(token, option);
                options.PerUnit = option;
                return;

            case Constants.Numbers.Skeleton.ScaleStem:
                if (!DecimalQuantity.TryParse(option, out var scale) || scale.IsSpecial)
                {
                    throw Invalid(token, "the scale must be a decimal number");
                }
                options.Scale = scale;
                return;

            case Constants.Numbers.Skeleton.IntegerWidthStem:
                ParseIntegerWidth(token, option, options);
                return;

            case Constants.Numbers.Skeleton.PrecisionIncrement:
                ParseIncrement(token, option, options);
                return;

            case Constants.Numbers.Skeleton.PrecisionCurrencyStandard:
            case Constants.Numbers.Skeleton.PrecisionCurrencyCash:
                if (option != Constants.Numbers.Skeleton.HideIfWhole)
                {
                    throw Invalid(token, "unknown option");
                }
                options.Precision = new NumberPrecision
                {
                    Kind = stem == Constants.Numbers.Skeleton.PrecisionCurrencyCash ? PrecisionKind.CurrencyCash : PrecisionKind.CurrencyStandard,
                    HideIfWhole = true
                };
                return;

            case Constants.Numbers.Skeleton.PrecisionInteger:
                if (option != Constants.Numbers.Skeleton.HideIfWhole)
                {
                    throw Invalid(token, "unknown option");
                }
                SetFraction(options, 0, 0);
                return;

            case Constants.Numbers.Skeleton.NumberingSystemStem:
                if (option.Length == 0 || !IsAsciiLetters(option))
                {
                    throw Invalid(token, "invalid numbering system");
                }
                options.NumberingSystem = option.ToLowerInvariant();
                return;

            case Constants.Numbers.Skeleton.Scientific:
            case Constants.Numbers.Skeleton.Engineering:
                options.Notation = stem == Constants.Numbers.Skeleton.Scientific ? NumberNotation.Scientific : NumberNotation.Engineering;
                foreach (var part in option.Split('/'))
                {
                    ParseScientificOption(token, part, options);
                }
                return;
        }

        throw Invalid(token, "unknown token");
    }

    private static void ParseScientificOption(string token, string part, NumberFormatOptions options)
    {
        if (part.Length > 1 && (part[0] == '+' || part[0] == '*') && IsAll(part.AsSpan(1), 'e'))
        {
            options.MinExponentDigits = part.Length - 1;
            return;
        }

        options.ExponentSignDisplay = part switch
        {
            Constants.Numbers.Skeleton.SignAuto => SignDisplay.Auto,
            Constants.Numbers.Skeleton.SignAlways => SignDisplay.Always,
            Constants.Numbers.Skeleton.SignNever => SignDisplay.Never,
            Constants.Numbers.Skeleton.SignExceptZero => SignDisplay.ExceptZero,
            Constants.Numbers.Skeleton.SignNegative => SignDisplay.Negative,
            _ => throw Invalid(token, "unknown scientific option")
        };
    }

    private static bool TryParseConciseScientific(string stem, NumberFormatOptions options)
    {
        var pos = 1;
        var engineering = false;
        if (pos < stem.Length && stem[pos] == 'E')
        {
            engineering = true;
            pos++;
        }

        var exponentSign = SignDisplay.Auto;
        if (pos + 1 < stem.Length && stem[pos] == '+')
        {
            exponentSign = stem[pos + 1] switch
            {
                '!' => SignDisplay.Always,
                '?' => SignDisplay.ExceptZero,
                _ => (SignDisplay)(-1)
            };
            if (exponentSign == (SignDisplay)(-1))
            {
                return false;
            }

            pos += 2;
        }

        if (pos >= stem.Length || !IsAll(stem.AsSpan(pos), '0'))
        {
            return false;
        }

        options.Notation = engineering ? NumberNotation.Engineering : NumberNotation.Scientific;
        options.ExponentSignDisplay = exponentSign;
        options.MinExponentDigits = stem.Length - pos;
        return true;
    }

    /// <summary>
    /// Fraction precision (<c>.00##</c>, <c>.00+</c>, <c>.</c>) or significant digits (<c>@@#</c>, <c>@@+</c>),
    /// with the <c>/w</c> and <c>/@@@+</c> options.
    /// </summary>
    private static void ParsePrecision(string token, string stem, string? optionText, NumberFormatOptions options)
    {
        var precision = new NumberPrecision();

        if (stem[0] == '.')
        {
            ParseDigitRun(token, stem.AsSpan(1), '0', out var min, out var max);
            precision.Kind = PrecisionKind.Fraction;
            precision.MinFraction = min;
            precision.MaxFraction = max;
        }
        else
        {
            ParseDigitRun(token, stem.AsSpan(), '@', out var min, out var max);
            if (min == 0)
            {
                throw Invalid(token, "significant digits need at least one '@'");
            }
            precision.Kind = PrecisionKind.Significant;
            precision.MinSignificant = min;
            precision.MaxSignificant = max;
        }

        if (optionText != null)
        {
            foreach (var option in optionText.Split('/'))
            {
                if (option == Constants.Numbers.Skeleton.HideIfWhole)
                {
                    precision.HideIfWhole = true;
                }
                else if (precision.Kind == PrecisionKind.Fraction && option.Length > 0 && option[0] == '@')
                {
                    ParseFractionSignificant(token, option, precision);
                }
                else
                {
                    throw Invalid(token, "unknown precision option");
                }
            }
        }

        options.Precision = precision;
    }

    /// <summary>
    /// <c>@@@+</c> or <c>@@@r</c>: keep at least that many significant digits (relaxed);
    /// <c>@##</c> or <c>@@@s</c>: keep at most that many (strict).
    /// </summary>
    private static void ParseFractionSignificant(string token, string option, NumberPrecision precision)
    {
        var body = option;
        bool? relaxed = null;
        var last = option[option.Length - 1];
        if (last == 'r' || last == 's')
        {
            relaxed = last == 'r';
            body = option.Substring(0, option.Length - 1);
        }

        ParseDigitRun(token, body.AsSpan(), '@', out var min, out var max);

        precision.Kind = PrecisionKind.FractionSignificant;
        if (relaxed.HasValue)
        {
            if (max < 0)
            {
                throw Invalid(token, "invalid significant digits option");
            }
            precision.Relaxed = relaxed.Value;
            precision.MinSignificant = min;
            precision.MaxSignificant = max;
        }
        else if (max < 0)
        {
            // @@@+ : at least min significant digits
            precision.Relaxed = true;
            precision.MinSignificant = min;
            precision.MaxSignificant = min;
        }
        else if (max > min && min == 1)
        {
            // @## : at most max significant digits
            precision.Relaxed = false;
            precision.MinSignificant = 1;
            precision.MaxSignificant = max;
        }
        else
        {
            throw Invalid(token, "use @@@+ (at least) or @## (at most) after the fraction digits");
        }
    }

    /// <summary>
    /// Parses <c>req req … opt opt …</c> with an optional trailing <c>+</c> or <c>*</c> (no maximum).
    /// </summary>
    private static void ParseDigitRun(string token, ReadOnlySpan<char> run, char required, out int min, out int max)
    {
        min = 0;
        var optional = 0;
        var unlimited = false;

        for (var i = 0; i < run.Length; i++)
        {
            var c = run[i];
            if (c == required && optional == 0)
            {
                min++;
            }
            else if (c == '#')
            {
                optional++;
            }
            else if ((c == '+' || c == '*') && i == run.Length - 1 && optional == 0)
            {
                unlimited = true;
            }
            else
            {
                throw Invalid(token, "invalid precision");
            }
        }

        max = unlimited ? -1 : min + optional;
    }

    /// <summary>
    /// <c>+000</c> (or <c>*000</c>): at least 3 integer digits; <c>##0</c>: 1 to 3 digits, larger ones truncated.
    /// </summary>
    private static void ParseIntegerWidth(string token, string option, NumberFormatOptions options)
    {
        var span = option.AsSpan();
        var unlimited = false;
        if (span.Length > 0 && (span[0] == '+' || span[0] == '*'))
        {
            unlimited = true;
            span = span.Slice(1);
        }

        var optional = 0;
        var required = 0;
        foreach (var c in span)
        {
            if (c == '#' && required == 0 && !unlimited)
            {
                optional++;
            }
            else if (c == '0')
            {
                required++;
            }
            else
            {
                throw Invalid(token, "invalid integer width");
            }
        }

        if (!unlimited && optional + required == 0)
        {
            throw Invalid(token, "invalid integer width");
        }

        options.MinimumIntegerDigits = required;
        options.MaximumIntegerDigits = unlimited ? -1 : optional + required;
    }

    private static void ParseIncrement(string token, string option, NumberFormatOptions options)
    {
        if (!DecimalQuantity.TryParse(option, out var increment) || increment.IsSpecial || increment.IsZero ||
            increment.IsNegative || option.IndexOfAny(new[] { 'e', 'E' }) >= 0)
        {
            throw Invalid(token, "the increment must be a positive decimal number");
        }

        var dot = option.IndexOf('.');
        options.Precision = new NumberPrecision
        {
            Kind = PrecisionKind.Increment,
            Increment = increment,
            MinFraction = dot < 0 ? 0 : option.Length - dot - 1
        };
    }

    private static void SetFraction(NumberFormatOptions options, int min, int max)
    {
        options.Precision = new NumberPrecision { Kind = PrecisionKind.Fraction, MinFraction = min, MaxFraction = max };
    }

    private static void RequireOption(string token, string option)
    {
        if (option.Length == 0)
        {
            throw Invalid(token, "missing option");
        }
    }

    private static bool IsAll(ReadOnlySpan<char> text, char c)
    {
        foreach (var ch in text)
        {
            if (ch != c)
            {
                return false;
            }
        }
        return text.Length > 0;
    }

    private static bool IsAll(string text, char c) => IsAll(text.AsSpan(), c);

    private static bool IsAsciiLetters(string text)
    {
        foreach (var c in text)
        {
            if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')))
            {
                return false;
            }
        }
        return true;
    }

    private static MessageFormatterException Invalid(string token, string reason)
    {
        return new MessageFormatterException($"Invalid number skeleton token '{token}': {reason}.");
    }
}
