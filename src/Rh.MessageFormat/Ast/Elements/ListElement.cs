using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using Rh.MessageFormat.Abstractions.Models;
using Rh.MessageFormat.Formatting.Formatters;
using Rh.MessageFormat.Pools;
using static Rh.MessageFormat.Constants;
using static Rh.MessageFormat.Constants.List;

namespace Rh.MessageFormat.Ast.Elements;

/// <summary>
/// List formatting style.
/// </summary>
internal enum ListStyle
{
    /// <summary>
    /// Conjunction: "A, B, and C"
    /// </summary>
    Conjunction,

    /// <summary>
    /// Disjunction: "A, B, or C"
    /// </summary>
    Disjunction,

    /// <summary>
    /// Unit: "A, B, C" (no conjunction word)
    /// </summary>
    Unit
}

/// <summary>
/// List display width.
/// </summary>
internal enum ListWidth
{
    /// <summary>
    /// Long format: "A, B, and C"
    /// </summary>
    Long,

    /// <summary>
    /// Short format: "A, B, &amp; C"
    /// </summary>
    Short,

    /// <summary>
    /// Narrow format: "A, B, C"
    /// </summary>
    Narrow
}

/// <summary>
/// Represents a list format element: {items, list} or {items, list, style}
/// Formats arrays/collections as localized lists.
/// </summary>
internal sealed class ListElement : MessageElement
{
    private readonly string _variable;
    private readonly ListStyle _style;
    private readonly ListWidth _width;

    public ListElement(string variable, ListStyle style, ListWidth width, SourceSpan location)
        : base(location)
    {
        _variable = variable;
        _style = style;
        _width = width;
    }

    public string Variable
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _variable;
    }

    public ListStyle Style
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _style;
    }

    public ListWidth Width
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _width;
    }

    public override ElementType Type => ElementType.List;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override void Format(ref FormatterContext ctx, StringBuilder output)
    {
        var value = ctx.GetValue(_variable);
        var (items, needsDisposal) = GetItems(value);

        if (items.Count == 0)
        {
            return;
        }

        try
        {
            if (items.Count == 1)
            {
                output.Append(items[0]);
            }
            else
            {
                AppendJoined(output, GetPatterns(ref ctx), items);
            }
        }
        finally
        {
            // Only return to pool if we allocated a new list
            if (needsDisposal && items is List<string> list)
            {
                list.Clear();
            }
        }
    }

    private static (IReadOnlyList<string> items, bool needsDisposal) GetItems(object? value)
    {
        if (value == null)
        {
            return (Array.Empty<string>(), false);
        }

        // Fast path: already a usable type - no allocation needed
        if (value is IReadOnlyList<string> readOnlyList)
        {
            return (readOnlyList, false);
        }

        if (value is string[] array)
        {
            return (array, false);
        }

        // Need to materialize the enumerable
        if (value is IEnumerable<string> stringEnumerable)
        {
            var list = new List<string>(stringEnumerable);
            return (list, true);
        }

        if (value is IEnumerable enumerable)
        {
            var list = new List<string>();
            foreach (var item in enumerable)
            {
                list.Add(item?.ToString() ?? Common.Empty);
            }
            return (list, true);
        }

        // Single item - use single-element array to avoid list allocation
        return (new[] { value.ToString() ?? Common.Empty }, true);
    }

    /// <summary>
    /// Appends two or more items joined as ICU does: the "two" pattern for two items; otherwise the "start"
    /// pattern for the first two, "middle" for each further one and "end" for the last. Text around the
    /// placeholders is kept. A pattern is "pre{0}mid{1}post", so the nested patterns are written left to right:
    /// the prefixes of end, middles and start, the first item, then each further item with its pattern's mid
    /// before and post after it.
    /// </summary>
    internal static void AppendJoined(StringBuilder output, ListPatternData patterns, IReadOnlyList<string> items)
    {
        var count = items.Count;
        if (count == 0)
        {
            return;
        }

        if (count == 1)
        {
            output.Append(items[0]);
            return;
        }

        if (count == 2)
        {
            var two = new PatternParts(patterns.Two);
            if (!two.IsOrdered)
            {
                output.Append(JoinItems(patterns, items));
                return;
            }

            two.AppendPrefix(output);
            output.Append(items[0]);
            two.AppendItem(output, items[1]);
            return;
        }

        var start = new PatternParts(patterns.Start);
        var middle = new PatternParts(patterns.Middle);
        var end = new PatternParts(patterns.End);
        if (!start.IsOrdered || !middle.IsOrdered || !end.IsOrdered)
        {
            output.Append(JoinItems(patterns, items));
            return;
        }

        end.AppendPrefix(output);
        for (var i = 2; i < count - 1; i++)
        {
            middle.AppendPrefix(output);
        }

        start.AppendPrefix(output);
        output.Append(items[0]);
        start.AppendItem(output, items[1]);
        for (var i = 2; i < count - 1; i++)
        {
            middle.AppendItem(output, items[i]);
        }

        end.AppendItem(output, items[count - 1]);
    }

    /// <summary>
    /// A list pattern split at its placeholders: "pre{0}mid{1}post".
    /// </summary>
    private readonly struct PatternParts
    {
        private readonly string _pattern;
        private readonly int _first;
        private readonly int _second;

        public PatternParts(string pattern)
        {
            _pattern = pattern;
            _first = pattern.IndexOf(Placeholders.First, StringComparison.Ordinal);
            _second = pattern.IndexOf(Placeholders.Second, StringComparison.Ordinal);
        }

        /// <summary>True when the pattern has {0} before {1}; other patterns are joined as strings.</summary>
        public bool IsOrdered => _first >= 0 && _second > _first;

        public void AppendPrefix(StringBuilder output)
        {
            output.Append(_pattern, 0, _first);
        }

        /// <summary>Appends the text between the placeholders, the item and the text after it.</summary>
        public void AppendItem(StringBuilder output, string item)
        {
            const int length = Placeholders.PlaceholderLength;
            output.Append(_pattern, _first + length, _second - _first - length);
            output.Append(item);
            output.Append(_pattern, _second + length, _pattern.Length - _second - length);
        }
    }

    /// <summary>
    /// Joins two or more items with CLDR list patterns, for patterns that put {1} before {0}.
    /// </summary>
    internal static string JoinItems(ListPatternData patterns, IReadOnlyList<string> items)
    {
        if (items.Count == 0)
        {
            return Common.Empty;
        }

        if (items.Count == 1)
        {
            return items[0];
        }

        if (items.Count == 2)
        {
            return Join(patterns.Two, items[0], items[1]);
        }

        var result = Join(patterns.Start, items[0], items[1]);
        for (var i = 2; i < items.Count - 1; i++)
        {
            result = Join(patterns.Middle, result, items[i]);
        }

        var last = items[items.Count - 1];
        return Join(patterns.End, result, last);
    }

    private ListPatternData GetPatterns(ref FormatterContext ctx)
    {
        // Map style enum to CLDR style name
        var style = _style switch
        {
            ListStyle.Conjunction => StyleTypes.Conjunction,
            ListStyle.Disjunction => StyleTypes.Disjunction,
            ListStyle.Unit => StyleTypes.Unit,
            _ => StyleTypes.Conjunction
        };

        // Map width enum to CLDR width name
        var width = _width switch
        {
            ListWidth.Long => WidthTypes.Long,
            ListWidth.Short => WidthTypes.Short,
            ListWidth.Narrow => WidthTypes.Narrow,
            _ => WidthTypes.Long
        };

        return ListPatternMetadata.GetPatterns(ref ctx, style, width);
    }

    /// <summary>
    /// Substitutes the two placeholders of a list pattern ("{0}, {1}").
    /// </summary>
    private static string Join(string pattern, string first, string second)
    {
        var i0 = pattern.IndexOf(Placeholders.First, StringComparison.Ordinal);
        var i1 = pattern.IndexOf(Placeholders.Second, StringComparison.Ordinal);
        if (i0 < 0 || i1 < 0)
        {
            return string.Concat(first, FallbackConnectors.Separator, second);
        }

        var sb = StringBuilderPool.Get();
        try
        {
            var (firstIndex, firstValue, secondIndex, secondValue) = i0 < i1
                ? (i0, first, i1, second)
                : (i1, second, i0, first);

            const int length = Placeholders.PlaceholderLength;
            sb.Append(pattern, 0, firstIndex);
            sb.Append(firstValue);
            sb.Append(pattern, firstIndex + length, secondIndex - firstIndex - length);
            sb.Append(secondValue);
            sb.Append(pattern, secondIndex + length, pattern.Length - secondIndex - length);
            return sb.ToString();
        }
        finally
        {
            StringBuilderPool.Return(sb);
        }
    }
}
