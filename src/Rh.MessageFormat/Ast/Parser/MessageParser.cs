using System.Collections.Generic;
using Rh.MessageFormat.Ast.Elements;
using Rh.MessageFormat.Exceptions;
using static Rh.MessageFormat.Constants.Parser;

namespace Rh.MessageFormat.Ast.Parser;

/// <summary>
/// Parses message patterns into a <see cref="ParsedMessage"/> AST.
/// </summary>
/// <remarks>
/// The parser follows ICU MessageFormat rules:
/// <list type="bullet">
///   <item>Nested plural, select and tag content is parsed in place, so error positions are
///   reported relative to the whole pattern.</item>
///   <item>Apostrophes quote text when followed by <c>{</c>, <c>}</c>, <c>#</c> (inside plural
///   content) or <c>&lt;</c> (when tags are parsed); <c>''</c> is a literal apostrophe.</item>
///   <item>An unquoted <c>#</c> inside plural or selectordinal content is the number.</item>
///   <item>Invalid syntax (an unmatched <c>}</c>, junk between options, duplicate options,
///   a missing <c>other</c> option) is reported as a <see cref="MessageFormatterException"/>.</item>
/// </list>
/// The parser keeps no state between calls and is safe to share between threads.
/// </remarks>
internal sealed partial class MessageParser
{
    private readonly int _maxNestingDepth;

    /// <param name="maxNestingDepth">Maximum nesting depth of arguments and tags.</param>
    public MessageParser(int maxNestingDepth)
    {
        _maxNestingDepth = maxNestingDepth;
    }

    /// <summary>
    /// Parses a pattern into a ParsedMessage.
    /// </summary>
    public ParsedMessage Parse(string pattern) => Parse(pattern, ignoreTag: false);

    /// <summary>
    /// Parses a pattern into a ParsedMessage with optional tag ignoring.
    /// </summary>
    /// <param name="pattern">The message pattern to parse.</param>
    /// <param name="ignoreTag">
    /// When true, treats &lt;...&gt; as literal text instead of rich text tags.
    /// This is useful for HTML messages where tags should be preserved as-is.
    /// </param>
    public ParsedMessage Parse(string pattern, bool ignoreTag)
    {
        if (pattern == null)
        {
            throw new MessageFormatterException("The message pattern is null.");
        }

        var state = new State(pattern, ignoreTag);
        var elements = ParseMessage(state, depth: 0, inPlural: false, insideTag: false, nested: false);
        return new ParsedMessage(elements, pattern) { HasNestedVariables = state.HasNestedVariables };
    }

    /// <summary>
    /// Parses message text until the end of the pattern, or (when nested) until an unmatched
    /// <c>}</c>, or (inside a tag) until a closing tag. The terminator is not consumed.
    /// </summary>
    private List<MessageElement> ParseMessage(State s, int depth, bool inPlural, bool insideTag, bool nested)
    {
        if (depth > _maxNestingDepth)
        {
            throw s.Error($"The message is nested more than {_maxNestingDepth} levels deep");
        }

        var elements = new List<MessageElement>();

        while (!s.AtEnd)
        {
            var c = s.Current;

            if (c == Chars.OpenBrace)
            {
                elements.Add(ParseArgument(s, depth, inPlural));
                continue;
            }

            if (c == Chars.CloseBrace)
            {
                if (nested)
                {
                    return elements;
                }

                throw s.Error("Unexpected '}'");
            }

            if (!s.IgnoreTag && c == Chars.LessThan)
            {
                if (IsClosingTagStart(s))
                {
                    if (insideTag)
                    {
                        return elements;
                    }

                    throw s.Error("Unexpected closing tag");
                }

                if (IsTagStart(s))
                {
                    elements.Add(ParseTag(s, depth, inPlural, nested));
                    continue;
                }
            }

            if (inPlural && c == Chars.Hash)
            {
                var span = new SourceSpan(s.Pos, s.Pos, s.Line, s.Column);
                s.Advance();
                elements.Add(new PoundElement(span));
                continue;
            }

            var literal = ParseLiteral(s, inPlural);
            if (literal.Text.Length > 0)
            {
                elements.Add(literal);
            }
        }

        return elements;
    }
}
