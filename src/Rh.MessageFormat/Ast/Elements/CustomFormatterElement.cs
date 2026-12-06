using System;
using System.Runtime.CompilerServices;
using System.Text;
using Rh.MessageFormat.Exceptions;
using Rh.MessageFormat.Formatting;

namespace Rh.MessageFormat.Ast.Elements;

/// <summary>
/// Represents a custom formatter element: {var, customType} or {var, customType, style}
/// Used for user-registered custom formatters.
/// </summary>
internal sealed class CustomFormatterElement : MessageElement
{
    private readonly string _variable;
    private readonly string _formatterName;
    private readonly string? _style;

    public CustomFormatterElement(string variable, string formatterName, string? style, SourceSpan location)
        : base(location)
    {
        _variable = variable;
        _formatterName = formatterName;
        _style = style;
    }

    public string Variable
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _variable;
    }

    public string FormatterName
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _formatterName;
    }

    public string? Style
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _style;
    }

    public override ElementType Type => ElementType.Custom;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override void Format(ref FormatterContext ctx, StringBuilder output)
    {
        var value = ctx.GetValue(_variable);

        if (!ctx.TryGetCustomFormatter(_formatterName, out var formatter))
        {
            // No formatter registered under this name: output the value as a string.
            if (value != null)
            {
                var text = value is IFormattable f ? f.ToString(null, ctx.Culture) : value.ToString();
                output.Append(ctx.HtmlMode && value is not string ? HtmlEncoder.Escape(text ?? string.Empty) : text);
            }

            return;
        }

        if (ctx.HtmlMode && value != null && value is not string)
        {
            // In HTML messages custom formatters get non-string values as escaped text.
            var text = value is IFormattable f ? f.ToString(null, ctx.Culture) : value.ToString();
            value = HtmlEncoder.Escape(text ?? string.Empty);
        }

        string? result;
        try
        {
            result = formatter(value, _style, ctx.Locale, ctx.Culture);
        }
        catch (Exception ex) when (ex is not MessageFormatterException)
        {
            throw new MessageFormatterException($"Custom formatter '{_formatterName}' failed: {ex.Message}", ex);
        }

        output.Append(result);
    }
}