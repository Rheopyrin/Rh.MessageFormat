using System;
using System.Runtime.CompilerServices;
using System.Text;
using Rh.MessageFormat.Exceptions;
using Rh.MessageFormat.Formatting.Numbers;
using Rh.MessageFormat.Formatting.Skeletons;
using static Rh.MessageFormat.Constants.Numbers;

namespace Rh.MessageFormat.Ast.Elements;

/// <summary>
/// Number style for predefined formats.
/// </summary>
internal enum NumberStyle
{
    Default,
    Integer,
    Currency,
    Percent,
    Skeleton
}

/// <summary>
/// Represents a number format element: {n, number} or {n, number, style}
/// </summary>
internal sealed class NumberElement : MessageElement
{
    private readonly string _variable;
    private readonly NumberStyle _style;
    private readonly string? _customFormat;
    private readonly NumberFormatOptions? _skeletonOptions;

    public NumberElement(string variable, NumberStyle style, SourceSpan location) : base(location)
    {
        _variable = variable;
        _style = style;
        _customFormat = null;
        _skeletonOptions = null;
    }

    public NumberElement(string variable, string customFormat, SourceSpan location) : base(location)
    {
        _variable = variable;
        _style = NumberStyle.Default;
        _customFormat = customFormat;
        _skeletonOptions = null;
    }

    public NumberElement(string variable, NumberFormatOptions skeletonOptions, SourceSpan location) : base(location)
    {
        _variable = variable;
        _style = NumberStyle.Skeleton;
        _customFormat = null;
        _skeletonOptions = skeletonOptions;
    }

    public string Variable
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _variable;
    }

    public NumberStyle Style
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _style;
    }

    public string? CustomFormat
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _customFormat;
    }

    public NumberFormatOptions? SkeletonOptions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _skeletonOptions;
    }

    public override ElementType Type => ElementType.Number;

    /// <summary><c>{n, number}</c>: ICU's default decimal format, up to 3 fraction digits.</summary>
    private static readonly NumberFormatOptions DefaultStyle = new()
    {
        Precision = new NumberPrecision { Kind = PrecisionKind.Fraction, MinFraction = 0, MaxFraction = 3 }
    };

    /// <summary><c>{n, number, integer}</c>: rounded half-even to an integer.</summary>
    internal static readonly NumberFormatOptions IntegerStyle = new()
    {
        Precision = new NumberPrecision { Kind = PrecisionKind.Fraction, MinFraction = 0, MaxFraction = 0 }
    };

    /// <summary><c>{n, number, percent}</c>: the value times 100 with the locale's percent pattern (0.25 -> "25%").</summary>
    private static readonly NumberFormatOptions PercentStyle = new()
    {
        IsPercent = true,
        Scale = DecimalQuantity.FromLong(100),
        Precision = new NumberPrecision { Kind = PrecisionKind.Fraction, MinFraction = 0, MaxFraction = 0 }
    };

    public override void Format(ref FormatterContext ctx, StringBuilder output)
    {
        output.Append(FormatNumber(ref ctx));
    }

    private string FormatNumber(ref FormatterContext ctx)
    {
        // Skeleton formatting takes precedence
        if (_style == NumberStyle.Skeleton && _skeletonOptions != null)
        {
            return FormatQuantity(ctx.GetNumber(_variable), _skeletonOptions, ref ctx);
        }

        // Custom .NET format string (e.g., "0.00")
        if (!string.IsNullOrEmpty(_customFormat))
        {
            var n = ctx.GetDoubleValue(_variable);
            try
            {
                return n.ToString(_customFormat, ctx.Culture);
            }
            catch (Exception ex) when (ex is not MessageFormatterException)
            {
                throw new MessageFormatterException($"Invalid number format string: '{_customFormat}'", ex);
            }
        }

        return _style switch
        {
            NumberStyle.Integer => FormatQuantity(ctx.GetNumber(_variable), IntegerStyle, ref ctx),
            NumberStyle.Currency => ctx.GetDoubleValue(_variable).ToString(Formats.Currency, ctx.Culture),
            NumberStyle.Percent => FormatQuantity(ctx.GetNumber(_variable), PercentStyle, ref ctx),
            _ => FormatQuantity(ctx.GetNumber(_variable), DefaultStyle, ref ctx)
        };
    }

    /// <summary>Formats a quantity of this call and gives it back to the pool.</summary>
    private static string FormatQuantity(DecimalQuantity quantity, NumberFormatOptions options, ref FormatterContext ctx)
    {
        var result = NumberSkeletonFormatter.Format(quantity, options, ref ctx);
        quantity.Release();
        return result;
    }

    /// <summary>
    /// Formats a number as <c>{n, number}</c> does.
    /// </summary>
    internal static string FormatDefault(double n, ref FormatterContext ctx)
    {
        return NumberSkeletonFormatter.Format(n, DefaultStyle, ref ctx);
    }

    /// <summary>
    /// Formats an integer as <c>{n, number, integer}</c> does.
    /// </summary>
    internal static string FormatInteger(DecimalQuantity n, ref FormatterContext ctx)
    {
        return NumberSkeletonFormatter.Format(n, IntegerStyle, ref ctx);
    }

}
