using Rh.MessageFormat.Ast.Elements;
using static Rh.MessageFormat.Constants;
using static Rh.MessageFormat.Constants.Parser;

namespace Rh.MessageFormat.Ast.Parser;

/// <summary>
/// Argument parsing: {name}, {name, type, style}.
/// </summary>
internal sealed partial class MessageParser
{
    /// <summary>
    /// Parses an argument: <c>{name}</c>, <c>{name, type}</c>, <c>{name, type, style}</c>,
    /// or a plural/select/selectordinal argument with its options.
    /// </summary>
    private MessageElement ParseArgument(State s, int depth, bool inPlural)
    {
        var startPos = s.Pos;
        var startLine = s.Line;
        var startColumn = s.Column;

        s.Advance(); // {
        s.SkipWhitespace();

        var name = ParseIdentifier(s);
        if (name.Length == 0)
        {
            throw s.Error("Expected an argument name");
        }

        s.NoteVariable(name);

        s.SkipWhitespace();
        if (s.AtEnd)
        {
            throw s.ErrorAt($"Expected closing brace for argument '{{{name}'", startLine, startColumn);
        }

        if (s.Current == Chars.CloseBrace)
        {
            s.Advance();
            return new ArgumentElement(name, new SourceSpan(startPos, s.Pos - 1, startLine, startColumn));
        }

        if (s.Current != Chars.Comma)
        {
            throw s.Error($"Expected ',' or closing brace after argument name '{name}'");
        }

        s.Advance(); // ,
        s.SkipWhitespace();

        var type = ParseIdentifier(s);
        if (type.Length == 0)
        {
            throw s.Error($"Expected an argument type after '{name},'");
        }

        var knownType = ResolveType(type);
        s.SkipWhitespace();

        if (knownType == Formatters.Plural || knownType == Formatters.SelectOrdinal || knownType == Formatters.Select)
        {
            if (s.AtEnd || s.Current != Chars.Comma)
            {
                throw s.Error($"The {knownType} argument '{name}' requires cases");
            }

            s.Advance(); // ,
            return ParseChoiceArgument(s, name, knownType, depth, inPlural, startPos, startLine, startColumn);
        }

        string? style = null;
        if (!s.AtEnd && s.Current == Chars.Comma)
        {
            s.Advance(); // ,
            style = ParseStyleText(s, startLine, startColumn);
            if (knownType == Formatters.DateRange || knownType == Formatters.NumberRange)
            {
                // The end variable comes first in the style of a range: "{a, daterange, b, ::yMMMd}"
                var comma = style.IndexOf(Chars.Comma);
                s.NoteVariable(comma < 0 ? style : style.Substring(0, comma));
            }
        }

        if (s.AtEnd || s.Current != Chars.CloseBrace)
        {
            if (s.AtEnd)
            {
                throw s.ErrorAt($"Expected closing brace for argument '{{{name}'", startLine, startColumn);
            }

            throw s.Error($"Expected closing brace for argument '{name}'");
        }

        s.Advance(); // }
        var span = new SourceSpan(startPos, s.Pos - 1, startLine, startColumn);
        return CreateElement(name, knownType ?? type, knownType == null, style, span);
    }

    /// <summary>
    /// Collects the style text of a simple argument up to (not including) the closing brace.
    /// Apostrophes quote text, and nested braces must balance.
    /// </summary>
    private static string ParseStyleText(State s, int argLine, int argColumn)
    {
        var start = s.Pos;
        var braceDepth = 0;

        while (!s.AtEnd)
        {
            var c = s.Current;

            if (c == Chars.Quote)
            {
                s.Advance();
                while (!s.AtEnd && s.Current != Chars.Quote)
                {
                    s.Advance();
                }

                if (s.AtEnd)
                {
                    throw s.ErrorAt("Quoted text in the argument style is not closed", argLine, argColumn);
                }

                s.Advance();
                continue;
            }

            if (c == Chars.OpenBrace)
            {
                braceDepth++;
            }
            else if (c == Chars.CloseBrace)
            {
                if (braceDepth == 0)
                {
                    break;
                }

                braceDepth--;
            }

            s.Advance();
        }

        return s.Text.Substring(start, s.Pos - start);
    }
}
