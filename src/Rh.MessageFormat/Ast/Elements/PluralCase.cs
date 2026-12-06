using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace Rh.MessageFormat.Ast.Elements;

/// <summary>
/// Represents a case in a plural element (e.g., "one", "other", "=5").
/// </summary>
internal sealed class PluralCase
{
    private readonly string _key;
    private readonly ParsedMessage _content;
    private readonly double? _exactMatch;

    public PluralCase(string key, ParsedMessage content)
    {
        _key = key;
        _content = content;

        // Pre-parse exact match keys like "=5"
        if (key.Length > 1 && key[0] == '=')
        {
            if (double.TryParse(key.Substring(1), NumberStyles.Any, CultureInfo.InvariantCulture, out var exactValue))
            {
                _exactMatch = exactValue;
            }
        }
    }

    public string Key
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _key;
    }

    public ParsedMessage Content
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _content;
    }

    /// <summary>
    /// If this case is an exact match (e.g., "=5"), returns the exact value.
    /// </summary>
    public double? ExactMatch
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _exactMatch;
    }

    /// <summary>
    /// Formats the case content. A <c>#</c> in the content is formatted as <paramref name="number"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Format(ref FormatterContext ctx, StringBuilder output, double number)
    {
        var outer = ctx.PluralNumber;
        ctx.PluralNumber = number;
        _content.Format(ref ctx, output);
        ctx.PluralNumber = outer;
    }
}
