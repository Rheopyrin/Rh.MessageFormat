using System.Text;

namespace Rh.MessageFormat.Ast.Elements;

/// <summary>
/// Represents an unquoted <c>#</c> inside plural or selectordinal content.
/// It is formatted as the number of the closest enclosing plural argument, minus its offset,
/// in the same way as <c>{n, number}</c>.
/// </summary>
internal sealed class PoundElement : MessageElement
{
    public PoundElement(SourceSpan location) : base(location)
    {
    }

    public override ElementType Type => ElementType.Pound;

    public override void Format(ref FormatterContext ctx, StringBuilder output)
    {
        if (ctx.PluralNumber is { } number)
        {
            output.Append(NumberElement.FormatDefault(number, ref ctx));
        }
        else
        {
            output.Append('#');
        }
    }
}
