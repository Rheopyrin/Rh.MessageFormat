using System;
using System.Runtime.CompilerServices;
using System.Text;
using Rh.MessageFormat.Formatting.Formatters;
using Rh.MessageFormat.Formatting.Spellout;

namespace Rh.MessageFormat.Ast.Elements;

/// <summary>
/// Spellout style for number-to-words formatting.
/// </summary>
internal enum SpelloutStyle
{
    /// <summary>
    /// The locale's default rule set, as ICU's {n, spellout}: "%spellout-numbering".
    /// </summary>
    Default,

    /// <summary>
    /// Cardinal spellout (one, two, three, etc.).
    /// </summary>
    Cardinal,

    /// <summary>
    /// Ordinal spellout (first, second, third, etc.).
    /// </summary>
    Ordinal,

    /// <summary>
    /// Verbose cardinal (one hundred and twenty-three).
    /// </summary>
    Verbose,

    /// <summary>
    /// Year formatting (nineteen ninety-nine).
    /// </summary>
    Year
}

/// <summary>
/// Represents a spellout format element: {n, spellout} or {n, spellout, style}
/// Converts numbers to words using CLDR RBNF data.
/// </summary>
internal sealed class SpelloutElement : MessageElement
{
    private readonly string _variable;
    private readonly SpelloutStyle _style;
    private readonly string? _customRuleSet;

    public SpelloutElement(string variable, SpelloutStyle style, SourceSpan location)
        : base(location)
    {
        _variable = variable;
        _style = style;
        _customRuleSet = null;
    }

    public SpelloutElement(string variable, string customRuleSet, SourceSpan location)
        : base(location)
    {
        _variable = variable;
        _style = SpelloutStyle.Cardinal;
        _customRuleSet = customRuleSet;
    }

    public string Variable
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _variable;
    }

    public SpelloutStyle Style
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _style;
    }

    public string? CustomRuleSet
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _customRuleSet;
    }

    public override ElementType Type => ElementType.Spellout;

    public override void Format(ref FormatterContext ctx, StringBuilder output)
    {
        var value = ctx.GetDoubleValue(_variable);
        var host = ctx.SpelloutHost;

        // Try to get spellout data from CLDR, for the locale and then for the fallback locale
        if ((ctx.CldrDataProvider.TryGetSpelloutData(ctx.Locale, out var spelloutData) && spelloutData != null) ||
            (ctx.FallbackLocale != null &&
             ctx.CldrDataProvider.TryGetSpelloutData(ctx.FallbackLocale, out spelloutData) && spelloutData != null))
        {
            spelloutData.Format(value, GetRuleSetName(spelloutData), host, output);
            return;
        }

        // Without spellout data the number is written in digits
        output.Append(host.FormatNumber(value, Constants.Spellout.DigitsPattern));
    }

    /// <summary>
    /// The rule set of the style: {n, spellout} uses the locale's default rule set, as ICU does.
    /// </summary>
    private string GetRuleSetName(SpelloutData spelloutData)
    {
        if (_customRuleSet != null)
        {
            return _customRuleSet;
        }

        return _style switch
        {
            SpelloutStyle.Cardinal => Constants.Spellout.CardinalRuleSet,
            SpelloutStyle.Ordinal => Constants.Spellout.OrdinalRuleSet,
            SpelloutStyle.Verbose => spelloutData.HasRuleSet(Constants.Spellout.VerboseRuleSet)
                ? Constants.Spellout.VerboseRuleSet
                : Constants.Spellout.CardinalRuleSet,
            SpelloutStyle.Year => Constants.Spellout.YearRuleSet,
            _ => spelloutData.DefaultRuleSetName ?? Constants.Spellout.CardinalRuleSet
        };
    }
}
