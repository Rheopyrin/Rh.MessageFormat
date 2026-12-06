using System;
using Rh.MessageFormat.Ast.Elements;
using static Rh.MessageFormat.Constants.Parser;

namespace Rh.MessageFormat.Ast.Parser;

/// <summary>
/// Rich text tag parsing.
/// </summary>
internal sealed partial class MessageParser
{
    /// <summary>
    /// Parses a rich text tag: <c>&lt;name&gt;content&lt;/name&gt;</c>.
    /// </summary>
    private TagElement ParseTag(State s, int depth, bool inPlural, bool nested)
    {
        var startPos = s.Pos;
        var startLine = s.Line;
        var startColumn = s.Column;

        s.Advance(); // <
        var tagName = ParseIdentifier(s);
        if (tagName.Length == 0)
        {
            throw s.Error("Expected a tag name");
        }

        if (s.AtEnd || s.Current != Chars.GreaterThan)
        {
            throw s.Error($"Expected '>' after tag name '{tagName}'");
        }

        s.Advance(); // >

        var content = ParseMessage(s, depth + 1, inPlural, insideTag: true, nested: nested);

        if (s.AtEnd || s.Current == Chars.CloseBrace)
        {
            throw s.ErrorAt($"Unclosed tag '<{tagName}>'", startLine, startColumn);
        }

        // At "</": the closing tag must match.
        var closeLine = s.Line;
        var closeColumn = s.Column;
        s.Advance(2);
        var closingName = ParseIdentifier(s);
        if (!string.Equals(closingName, tagName, StringComparison.Ordinal) ||
            s.AtEnd || s.Current != Chars.GreaterThan)
        {
            throw s.ErrorAt($"Unclosed tag '<{tagName}>': expected '</{tagName}>'", closeLine, closeColumn);
        }

        s.Advance(); // >

        var span = new SourceSpan(startPos, s.Pos - 1, startLine, startColumn);
        return new TagElement(tagName, new ParsedMessage(content, string.Empty), span);
    }

    private static bool IsTagStart(State s)
    {
        return char.IsLetter(s.Peek(1));
    }

    private static bool IsClosingTagStart(State s)
    {
        return s.Peek(1) == Chars.Slash && char.IsLetter(s.Peek(2));
    }
}
