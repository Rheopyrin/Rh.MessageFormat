using System;
using Rh.MessageFormat.Exceptions;
using Rh.MessageFormat.Formatting;
using static Rh.MessageFormat.Constants;
using static Rh.MessageFormat.Constants.Parser;

namespace Rh.MessageFormat.Ast.Parser;

/// <summary>
/// Identifiers, argument types and the parser state.
/// </summary>
internal sealed partial class MessageParser
{
    private static string ParseIdentifier(State s)
    {
        var start = s.Pos;
        while (!s.AtEnd)
        {
            var c = s.Current;
            if (char.IsLetterOrDigit(c) || c == Chars.Underscore || c == Chars.Dash)
            {
                s.Advance();
            }
            else
            {
                break;
            }
        }

        return s.Text.Substring(start, s.Pos - start);
    }

    /// <summary>
    /// Maps a built-in argument type to its canonical name, ignoring case as ICU does.
    /// Returns null for custom formatter names.
    /// </summary>
    private static string? ResolveType(string type)
    {
        foreach (var known in KnownTypes)
        {
            if (string.Equals(type, known, StringComparison.OrdinalIgnoreCase))
            {
                return known;
            }
        }

        return null;
    }

    private static readonly string[] KnownTypes =
    {
        Formatters.Number, Formatters.Date, Formatters.Time, Formatters.DateTime, Formatters.DateRange,
        Formatters.Plural, Formatters.Select, Formatters.SelectOrdinal, Formatters.List,
        Formatters.RelativeTime, Formatters.Duration, Formatters.NumberRange, Formatters.Spellout
    };

    private static string InternKey(string key)
    {
        var commonKeys = Plurals.CommonKeys;
        for (var i = 0; i < commonKeys.Length; i++)
        {
            if (key == commonKeys[i])
            {
                return commonKeys[i];
            }
        }

        return key;
    }

    /// <summary>
    /// Mutable cursor over the pattern for one parse call.
    /// </summary>
    private sealed class State
    {
        public readonly string Text;
        public readonly bool IgnoreTag;
        public int Pos;
        public int Line = 1;
        private int _lineStart;

        public State(string text, bool ignoreTag)
        {
            Text = text;
            IgnoreTag = ignoreTag;
        }

        /// <summary>Whether an argument name has the separator of nested keys ("user__name").</summary>
        public bool HasNestedVariables { get; private set; }

        public void NoteVariable(string name)
        {
            if (name.Contains(VariableFlattener.DefaultSeparator, StringComparison.Ordinal))
            {
                HasNestedVariables = true;
            }
        }

        public bool AtEnd => Pos >= Text.Length;

        public char Current => Text[Pos];

        public int Column => Pos - _lineStart + 1;

        public char Peek(int offset)
        {
            var index = Pos + offset;
            return index < Text.Length ? Text[index] : '\0';
        }

        public void Advance()
        {
            if (Text[Pos] == Chars.Newline)
            {
                Line++;
                _lineStart = Pos + 1;
            }

            Pos++;
        }

        public void Advance(int count)
        {
            for (var i = 0; i < count && Pos < Text.Length; i++)
            {
                Advance();
            }
        }

        public void SkipWhitespace()
        {
            while (Pos < Text.Length && char.IsWhiteSpace(Text[Pos]))
            {
                Advance();
            }
        }

        public bool StartsWithIgnoreCase(string value)
        {
            return Text.AsSpan(Pos).StartsWith(value.AsSpan(), StringComparison.OrdinalIgnoreCase);
        }

        public MessageFormatterException Error(string message) => ErrorAt(message, Line, Column);

        public MessageFormatterException ErrorAt(string message, int line, int column)
        {
            return new MessageFormatterException($"{message} at line {line}, column {column}");
        }
    }
}
