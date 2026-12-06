using System;
using System.Runtime.CompilerServices;
using System.Text;
using Rh.MessageFormat.Formatting;

namespace Rh.MessageFormat.Ast.Elements;

/// <summary>
/// Represents a simple variable argument: {name}
/// </summary>
internal sealed class ArgumentElement : MessageElement
{
    private readonly string _variable;

    public ArgumentElement(string variable, SourceSpan location) : base(location)
    {
        _variable = variable;
    }

    public string Variable
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _variable;
    }

    public override ElementType Type => ElementType.Argument;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override void Format(ref FormatterContext ctx, StringBuilder output)
    {
        var value = ctx.GetValue(_variable);
        if (value == null)
        {
            return;
        }

        if (ctx.HtmlMode && value is not string)
        {
            output.Append(HtmlEncoder.Escape(Convert.ToString(value, ctx.Culture) ?? string.Empty));
            return;
        }

        output.Append(value is IFormattable formattable ? formattable.ToString(null, ctx.Culture) : value.ToString());
    }
}