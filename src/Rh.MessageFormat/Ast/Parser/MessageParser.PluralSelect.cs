using System.Collections.Generic;
using System.Globalization;
using Rh.MessageFormat.Ast.Elements;
using static Rh.MessageFormat.Constants;
using static Rh.MessageFormat.Constants.Parser;

namespace Rh.MessageFormat.Ast.Parser;

/// <summary>
/// Plural, selectordinal and select parsing.
/// </summary>
internal sealed partial class MessageParser
{
    /// <summary>
    /// Parses the options of a plural, selectordinal or select argument, including the final
    /// closing brace.
    /// </summary>
    private MessageElement ParseChoiceArgument(State s, string name, string type, int depth, bool inPlural,
        int startPos, int startLine, int startColumn)
    {
        var isPlural = type != Formatters.Select;
        double offset = 0;

        s.SkipWhitespace();

        if (isPlural && s.StartsWithIgnoreCase(Sequences.OffsetKeyword))
        {
            s.Advance(Sequences.OffsetKeyword.Length);
            s.SkipWhitespace();

            var numberStart = s.Pos;
            var numberLine = s.Line;
            var numberColumn = s.Column;
            var number = ParseNumberToken(s);
            if (number.Length == 0 ||
                !double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out offset))
            {
                throw s.ErrorAt($"Invalid plural offset '{s.Text.Substring(numberStart, s.Pos - numberStart)}'",
                    numberLine, numberColumn);
            }
        }

        var keys = new List<string>();
        var contents = new List<ParsedMessage>();
        var contentInPlural = isPlural || inPlural;

        while (true)
        {
            s.SkipWhitespace();

            if (s.AtEnd)
            {
                throw s.ErrorAt($"Expected closing brace for {type} argument '{{{name}'", startLine, startColumn);
            }

            if (s.Current == Chars.CloseBrace)
            {
                s.Advance();
                break;
            }

            var keyLine = s.Line;
            var keyColumn = s.Column;
            var key = ParseSelector(s, isPlural);

            if (keys.Contains(key))
            {
                throw s.ErrorAt($"Duplicate option '{key}' in {type} argument '{name}'", keyLine, keyColumn);
            }

            s.SkipWhitespace();
            if (s.AtEnd || s.Current != Chars.OpenBrace)
            {
                throw s.Error($"Expected '{{' after option '{key}' in {type} argument '{name}'");
            }

            s.Advance(); // {
            var content = ParseMessage(s, depth + 1, contentInPlural, insideTag: false, nested: true);

            if (s.AtEnd)
            {
                throw s.ErrorAt($"Expected closing brace for option '{key}' in {type} argument '{name}'", keyLine, keyColumn);
            }

            s.Advance(); // }
            keys.Add(InternKey(key));
            contents.Add(new ParsedMessage(content, string.Empty));
        }

        if (keys.Count == 0)
        {
            throw s.ErrorAt($"The {type} argument '{name}' requires cases", startLine, startColumn);
        }

        if (!keys.Contains(Plurals.Other))
        {
            throw s.ErrorAt($"'other' option not found in {type} argument '{name}'", startLine, startColumn);
        }

        var span = new SourceSpan(startPos, s.Pos - 1, startLine, startColumn);

        if (!isPlural)
        {
            var selectCases = new SelectCase[keys.Count];
            for (var i = 0; i < selectCases.Length; i++)
            {
                selectCases[i] = new SelectCase(keys[i], contents[i]);
            }

            return new SelectElement(name, selectCases, span);
        }

        var pluralCases = new PluralCase[keys.Count];
        for (var i = 0; i < pluralCases.Length; i++)
        {
            pluralCases[i] = new PluralCase(keys[i], contents[i]);
        }

        return type == Formatters.Plural
            ? new PluralElement(name, pluralCases, offset, span)
            : new SelectOrdinalElement(name, pluralCases, offset, span);
    }

    /// <summary>
    /// Parses an option selector: a keyword, or <c>=N</c> for plural arguments.
    /// </summary>
    private static string ParseSelector(State s, bool isPlural)
    {
        var start = s.Pos;

        if (s.Current == Chars.EqualsSign)
        {
            if (!isPlural)
            {
                throw s.Error("Explicit '=N' options are only allowed in plural and selectordinal arguments");
            }

            s.Advance();
            var number = ParseNumberToken(s);
            if (number.Length == 0 ||
                !double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            {
                throw s.Error("Expected a number after '='");
            }

            return s.Text.Substring(start, s.Pos - start);
        }

        while (!s.AtEnd && IsSelectorChar(s.Current))
        {
            s.Advance();
        }

        if (s.Pos == start)
        {
            throw s.Error($"Unexpected character '{s.Current}', expected an option keyword");
        }

        return s.Text.Substring(start, s.Pos - start);
    }

    private static bool IsSelectorChar(char c)
    {
        return !char.IsWhiteSpace(c) &&
               c != Chars.OpenBrace && c != Chars.CloseBrace &&
               c != Chars.Quote && c != Chars.Hash &&
               c != Chars.LessThan && c != Chars.GreaterThan &&
               c != Chars.Comma && c != Chars.EqualsSign;
    }

    private static string ParseNumberToken(State s)
    {
        var start = s.Pos;
        if (!s.AtEnd && (s.Current == Chars.Dash || s.Current == '+'))
        {
            s.Advance();
        }

        while (!s.AtEnd && (char.IsAsciiDigit(s.Current) || s.Current == Chars.Dot))
        {
            s.Advance();
        }

        return s.Text.Substring(start, s.Pos - start);
    }
}
