using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Rh.MessageFormat.Formatting;
using Rh.MessageFormat.Formatting.Numbers;
using Rh.MessageFormat.Formatting.Skeletons;

namespace Rh.MessageFormat.Ast.Elements;

/// <summary>
/// Number range display style.
/// </summary>
internal enum NumberRangeStyle
{
    /// <summary>
    /// Default style with locale-appropriate separator.
    /// </summary>
    Default,

    /// <summary>
    /// Short format.
    /// </summary>
    Short,

    /// <summary>
    /// Uses skeleton notation for formatting.
    /// </summary>
    Skeleton
}

/// <summary>
/// Represents a number range format element: {range, numberRange} or {range, numberRange, style}
/// Formats a number range with locale-appropriate separators.
/// </summary>
internal sealed class NumberRangeElement : MessageElement
{
    private readonly string _startVariable;
    private readonly string _endVariable;
    private readonly NumberRangeStyle _style;
    private readonly NumberFormatOptions? _skeletonOptions;

    /// <summary>
    /// Creates a number range element with two separate variables.
    /// </summary>
    public NumberRangeElement(string startVariable, string endVariable, NumberRangeStyle style, SourceSpan location)
        : base(location)
    {
        _startVariable = startVariable;
        _endVariable = endVariable;
        _style = style;
        _skeletonOptions = null;
    }

    /// <summary>
    /// Creates a number range element with skeleton formatting.
    /// </summary>
    public NumberRangeElement(string startVariable, string endVariable, NumberFormatOptions skeletonOptions, SourceSpan location)
        : base(location)
    {
        _startVariable = startVariable;
        _endVariable = endVariable;
        _style = NumberRangeStyle.Skeleton;
        _skeletonOptions = skeletonOptions;
    }

    public string StartVariable
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _startVariable;
    }

    public string EndVariable
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _endVariable;
    }

    public NumberRangeStyle Style
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _style;
    }

    public override ElementType Type => ElementType.NumberRange;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override void Format(ref FormatterContext ctx, StringBuilder output)
    {
        // The quantities are rounded in place
        var startValue = ctx.GetNumber(_startVariable);
        var endValue = ctx.GetNumber(_endVariable);
        var start = FormatToParts(startValue, ref ctx, approximately: false);
        var end = FormatToParts(endValue, ref ctx, approximately: false);

        // As in ICU, two numbers that are equal after rounding are one approximate number: "~5"
        var equal = startValue.ValueEquals(endValue) && string.Equals(start.ToString(), end.ToString(), StringComparison.Ordinal);
        startValue.Release();
        endValue.Release();
        if (equal)
        {
            var value = ctx.GetNumber(_startVariable);
            output.Append(FormatToParts(value, ref ctx, approximately: true).ToString());
            value.Release();
            return;
        }

        var pattern = NumberSkeletonFormatter.TryGetLocalePattern(ref ctx, static d => d.NumberRangePattern, out var localePattern)
            ? localePattern
            : Constants.NumberRange.DefaultPattern;

        var sharedOuter = GetSharedOuter(ref ctx, in start, in end);
        AppendRange(output, pattern, in start, in end, sharedOuter);
    }

    private NumberParts FormatToParts(DecimalQuantity value, ref FormatterContext ctx, bool approximately)
    {
        return NumberSkeletonFormatter.FormatToParts(value, _skeletonOptions ?? NumberElement.IntegerStyle, ref ctx, approximately);
    }

    /// <summary>
    /// The unit or currency long name both numbers can share, in the plural form CLDR gives for the range
    /// ("1–5 kilometers": one and other make other in English), or null.
    /// </summary>
    private string? GetSharedOuter(ref FormatterContext ctx, in NumberParts start, in NumberParts end)
    {
        if (!start.OuterShareable || !end.OuterShareable || start.PluralCategory == null || end.PluralCategory == null)
        {
            return null;
        }

        var category = ResolvePluralRange(ref ctx, start.PluralCategory, end.PluralCategory);
        var outer = category == start.PluralCategory
            ? start.Outer
            : category == end.PluralCategory
                ? end.Outer
                : NumberSkeletonFormatter.GetOuterPattern(_skeletonOptions ?? NumberElement.IntegerStyle, category, ref ctx);

        return outer != null && outer.Contains(Constants.PatternPlaceholders.First) ? outer : null;
    }

    /// <summary>
    /// The plural category of a range from the CLDR plural ranges of the locale or its language.
    /// As in ICU, a pair without data is "other".
    /// </summary>
    private static string ResolvePluralRange(ref FormatterContext ctx, string start, string end)
    {
        var provider = ctx.CldrDataProvider;
        if (provider.TryGetLocaleData(ctx.Locale, out var data) && data != null &&
            data.TryGetPluralRange(start, end, out var category))
        {
            return category;
        }

        var baseLocale = LocaleHelper.GetBaseLocale(ctx.Locale);
        if (baseLocale != null && provider.TryGetLocaleData(baseLocale, out data) && data != null &&
            data.TryGetPluralRange(start, end, out category))
        {
            return category;
        }

        return Constants.Plurals.Other;
    }

    /// <summary>
    /// Writes the range as ICU does with its default (auto) collapse:
    /// <list type="bullet">
    /// <item>a unit or currency long name that both numbers show the same way is written once: "3–5 km";</item>
    /// <item>then the sign, symbol and compact affixes, when both numbers have the same ones and they are longer
    /// than one character: "3,00–5,00 €", but "$3.00 – $5.00";</item>
    /// <item>the separator gets a space on each side when the first number keeps an affix of its own:
    /// "3–5" but "-10 – 10" and "1K – 5K".</item>
    /// </list>
    /// A shared unit takes the plural form of the range: "1–5 kilometers".
    /// </summary>
    private static void AppendRange(StringBuilder output, string pattern, in NumberParts start, in NumberParts end,
        string? sharedOuter)
    {
        var shareOuter = start.Outer == null ? end.Outer == null : sharedOuter != null;

        var shareMiddle = shareOuter &&
                          string.Equals(start.MiddlePrefix, end.MiddlePrefix, StringComparison.Ordinal) &&
                          string.Equals(start.MiddleSuffix, end.MiddleSuffix, StringComparison.Ordinal) &&
                          CountCodePoints(start.MiddlePrefix) + CountCodePoints(start.MiddleSuffix) > 1;

        var spaced = start.HasExponent ||
                     (!shareMiddle && start.MiddlePrefix.Length + start.MiddleSuffix.Length > 0) ||
                     (!shareOuter && start.Outer != null);

        if (!shareOuter)
        {
            AppendNumbers(output, pattern, start.ToString(), end.ToString(), spaced);
            return;
        }

        var outerSplit = sharedOuter?.IndexOf(Constants.PatternPlaceholders.First, StringComparison.Ordinal) ?? -1;
        if (outerSplit >= 0)
        {
            output.Append(sharedOuter, 0, outerSplit);
        }

        if (shareMiddle)
        {
            output.Append(start.MiddlePrefix);
            AppendNumbers(output, pattern, start.Body, end.Body, spaced);
            output.Append(start.MiddleSuffix);
        }
        else
        {
            AppendNumbers(output, pattern, start.Middle, end.Middle, spaced);
        }

        if (outerSplit >= 0)
        {
            var afterNumber = outerSplit + Constants.PatternPlaceholders.First.Length;
            output.Append(sharedOuter, afterNumber, sharedOuter!.Length - afterNumber);
        }
    }

    /// <summary>
    /// Writes the two numbers into the CLDR range pattern ("{0}–{1}"), adding a space on each side of
    /// the separator that has none when <paramref name="spaced"/> is true.
    /// </summary>
    private static void AppendNumbers(StringBuilder output, string pattern, string start, string end, bool spaced)
    {
        var first = pattern.IndexOf(Constants.PatternPlaceholders.First, StringComparison.Ordinal);
        var second = pattern.IndexOf(Constants.PatternPlaceholders.Second, StringComparison.Ordinal);
        if (first < 0 || second < first)
        {
            pattern = Constants.NumberRange.DefaultPattern;
            first = pattern.IndexOf(Constants.PatternPlaceholders.First, StringComparison.Ordinal);
            second = pattern.IndexOf(Constants.PatternPlaceholders.Second, StringComparison.Ordinal);
        }

        var placeholderLength = Constants.PatternPlaceholders.First.Length;
        var infixStart = first + placeholderLength;
        var infix = pattern.AsSpan(infixStart, second - infixStart);

        output.Append(pattern, 0, first);
        output.Append(start);
        if (spaced && (infix.Length == 0 || !char.IsWhiteSpace(infix[0])))
        {
            output.Append(Constants.NumberRange.AffixSpacing);
        }

        output.Append(infix);
        if (spaced && (infix.Length == 0 || !char.IsWhiteSpace(infix[infix.Length - 1])))
        {
            output.Append(Constants.NumberRange.AffixSpacing);
        }

        output.Append(end);
        output.Append(pattern, second + placeholderLength, pattern.Length - second - placeholderLength);
    }

    private static int CountCodePoints(string text)
    {
        var count = 0;
        foreach (var c in text)
        {
            if (!char.IsLowSurrogate(c))
            {
                count++;
            }
        }

        return count;
    }
}
