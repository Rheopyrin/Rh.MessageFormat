using System.Text;
using Rh.MessageFormat.Ast.Elements;
using static Rh.MessageFormat.Constants.Parser;

namespace Rh.MessageFormat.Ast.Parser;

/// <summary>
/// Literal text parsing.
/// </summary>
internal sealed partial class MessageParser
{
    /// <summary>
    /// Parses literal text, applying ICU apostrophe quoting.
    /// </summary>
    private static LiteralElement ParseLiteral(State s, bool inPlural)
    {
        var start = s.Pos;
        var startLine = s.Line;
        var startColumn = s.Column;
        StringBuilder? sb = null;
        var runStart = s.Pos;

        while (!s.AtEnd)
        {
            var c = s.Current;

            if (c == Chars.OpenBrace || c == Chars.CloseBrace)
            {
                break;
            }

            if (inPlural && c == Chars.Hash)
            {
                break;
            }

            if (!s.IgnoreTag && c == Chars.LessThan && (IsTagStart(s) || IsClosingTagStart(s)))
            {
                break;
            }

            if (c != Chars.Quote)
            {
                s.Advance();
                continue;
            }

            // Apostrophe: flush the plain run before it.
            sb ??= new StringBuilder();
            sb.Append(s.Text, runStart, s.Pos - runStart);

            var next = s.Peek(1);
            if (next == Chars.Quote)
            {
                // '' is a literal apostrophe
                sb.Append(Chars.Quote);
                s.Advance(2);
            }
            else if (next == Chars.OpenBrace || next == Chars.CloseBrace ||
                     (inPlural && next == Chars.Hash) ||
                     (!s.IgnoreTag && next == Chars.LessThan))
            {
                // Quoted literal text up to the next single apostrophe
                s.Advance();
                while (!s.AtEnd)
                {
                    var q = s.Current;
                    if (q == Chars.Quote)
                    {
                        if (s.Peek(1) == Chars.Quote)
                        {
                            sb.Append(Chars.Quote);
                            s.Advance(2);
                            continue;
                        }

                        s.Advance();
                        break;
                    }

                    sb.Append(q);
                    s.Advance();
                }
            }
            else
            {
                // A lone apostrophe is literal
                sb.Append(Chars.Quote);
                s.Advance();
            }

            runStart = s.Pos;
        }

        string text;
        if (sb == null)
        {
            text = s.Text.Substring(start, s.Pos - start);
        }
        else
        {
            sb.Append(s.Text, runStart, s.Pos - runStart);
            text = sb.ToString();
        }

        return new LiteralElement(text, new SourceSpan(start, s.Pos - 1, startLine, startColumn));
    }
}
