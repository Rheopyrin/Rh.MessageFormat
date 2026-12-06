using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Rh.MessageFormat.Abstractions.Models;

namespace Rh.MessageFormat.Formatting.Spellout;

/// <summary>
/// RBNF (Rule-Based Number Format) interpreter engine.
/// Executes CLDR RBNF rules to convert numbers to words, with the semantics of ICU's RuleBasedNumberFormat:
/// <list type="bullet">
/// <item>a rule "100: &lt;&lt; hundred[ &gt;&gt;];" becomes two rules, "100: &lt;&lt; hundred" and "101: &lt;&lt; hundred &gt;&gt;";</item>
/// <item>&lt;&lt; formats the number divided by the rule's divisor and &gt;&gt; the remainder; for 200 the rule
/// at 101 rolls back to the one at 100, so that no "zero" is written;</item>
/// <item>"-x", "x.x", "0.x", "x.0", "Inf" and "NaN" rules take negative numbers, fractions, infinity and NaN;</item>
/// <item>a rule set that a fraction rule calls for the fraction part ("0.x: &gt;%%fractions&gt;") picks the rule
/// whose base value is the fraction's denominator ("10: &lt;%spellout-cardinal&lt; tenths");</item>
/// <item>"$(cardinal,one{тысяча}other{тысяч})$" picks the text for the plural category of the number divided
/// by the rule's divisor;</item>
/// <item>&gt;&gt;&gt; formats the remainder with the rule before this one, and "=#,##0=" writes digits.</item>
/// </list>
/// </summary>
public sealed class RbnfEngine
{
    private const int RecursionLimit = 64;
    private const string DigitsPattern = "#,##0";

    private static readonly string[] SubstitutionPrefixes = { "<<", "<%", "<#", "<0", ">>", ">%", ">#", ">0", "=%", "=#", "=0" };
    private static readonly string[] DefaultRuleSetNames = { "%spellout-numbering", "%digits-ordinal", "%duration" };

    private readonly Dictionary<string, RbnfRuleSet> _ruleSets;
    private readonly CultureInfo _culture;
    private readonly Lazy<Dictionary<string, CompiledRuleSet>> _compiled;
    private readonly IRbnfFormatHost _cultureHost;

    public RbnfEngine(Dictionary<string, RbnfRuleSet> ruleSets, CultureInfo culture)
    {
        _ruleSets = ruleSets;
        _culture = culture;
        _compiled = new Lazy<Dictionary<string, CompiledRuleSet>>(Compile);
        _cultureHost = new CultureHost(culture);
    }

    /// <summary>
    /// The rule set ICU formats with when none is named: "%spellout-numbering" when the locale has it,
    /// otherwise the last public rule set.
    /// </summary>
    public string? DefaultRuleSetName
    {
        get
        {
            // Found once: an empty name stands for "none"
            var name = _defaultRuleSetName ??= FindDefaultRuleSetName() ?? string.Empty;
            return name.Length == 0 ? null : name;
        }
    }

    private string? _defaultRuleSetName;

    private string? FindDefaultRuleSetName()
    {
        foreach (var name in DefaultRuleSetNames)
        {
            if (_ruleSets.ContainsKey(name))
            {
                return name;
            }
        }

        string? last = null;
        foreach (var name in _ruleSets.Keys)
        {
            if (!IsPrivate(name))
            {
                last = name;
            }
        }

        return last;
    }

    /// <summary>
    /// Formats a number using the specified rule set, with digits and plural categories of the invariant culture.
    /// </summary>
    public string Format(double number, string ruleSetName)
    {
        return Format(number, ruleSetName, null);
    }

    /// <summary>
    /// Formats a number using the specified rule set; <paramref name="host"/> writes digits and picks plural
    /// categories for the locale.
    /// </summary>
    public string Format(double number, string ruleSetName, IRbnfFormatHost? host)
    {
        var sb = new StringBuilder();
        Format(number, ruleSetName, host, sb);
        return sb.ToString();
    }

    /// <summary>
    /// Appends a number formatted with the specified rule set to <paramref name="output"/>;
    /// <paramref name="host"/> writes digits and picks plural categories for the locale.
    /// </summary>
    public void Format(double number, string ruleSetName, IRbnfFormatHost? host, StringBuilder output)
    {
        host ??= _cultureHost;

        if (!_compiled.Value.TryGetValue(ruleSetName, out var ruleSet))
        {
            // Fallback to numeric format if rule set not found
            output.Append(host.FormatNumber(number, DigitsPattern));
            return;
        }

        FormatDouble(number, ruleSet, output, host, 0);
    }

    #region Formatting

    private void FormatDouble(double number, CompiledRuleSet ruleSet, StringBuilder output, IRbnfFormatHost host, int depth)
    {
        CheckDepth(ruleSet, depth);

        if (!ruleSet.IsFraction && number < 0 && ruleSet.Negative == null)
        {
            // Without a negative-number rule the number is formatted as if it were positive
            number = -number;
        }

        var rule = FindRule(ruleSet, number);
        if (rule == null)
        {
            // NaN or infinity without a rule for it
            output.Append(host.FormatNumber(number, DigitsPattern));
            return;
        }

        var plural = rule.PluralForms == null ? null : SelectPlural(rule, PluralValue(rule, number), host);
        WriteRule(rule, plural, false, 0, number, ruleSet, output, host, depth + 1);
    }

    private void FormatLong(long number, CompiledRuleSet ruleSet, StringBuilder output, IRbnfFormatHost host, int depth)
    {
        CheckDepth(ruleSet, depth);

        if (ruleSet.IsFraction)
        {
            FormatDouble(number, ruleSet, output, host, depth);
            return;
        }

        if (number < 0 && ruleSet.Negative == null && number != long.MinValue)
        {
            number = -number;
        }

        var rule = FindNormalRule(ruleSet, number);
        var plural = rule.PluralForms == null ? null : SelectPlural(rule, number / rule.Divisor, host);
        WriteRule(rule, plural, true, number, number, ruleSet, output, host, depth + 1);
    }

    private static void CheckDepth(CompiledRuleSet ruleSet, int depth)
    {
        if (depth >= RecursionLimit)
        {
            throw new InvalidOperationException($"Recursion limit exceeded when applying rule set {ruleSet.Name}.");
        }
    }

    /// <summary>
    /// Writes the rule text with the plural text and the substitution results in their places.
    /// </summary>
    private void WriteRule(CompiledRule rule, string? plural, bool useLong, long longValue, double doubleValue,
        CompiledRuleSet ruleSet, StringBuilder output, IRbnfFormatHost host, int depth)
    {
        var text = rule.Text;
        var first = rule.Sub1;
        var second = rule.Sub2;
        var p1 = first?.Position ?? text.Length;
        var p2 = second?.Position ?? text.Length;
        if (p2 < p1)
        {
            (first, second, p1, p2) = (second, first, p2, p1);
        }

        AppendText(rule, plural, 0, p1, output);
        if (first != null)
        {
            Substitute(first, useLong, longValue, doubleValue, output, host, depth);
        }

        AppendText(rule, plural, p1, p2, output);
        if (second != null)
        {
            Substitute(second, useLong, longValue, doubleValue, output, host, depth);
        }

        AppendText(rule, plural, p2, text.Length, output);
    }

    /// <summary>Appends rule text [start, end), with the plural text in place of "$(...)$".</summary>
    private static void AppendText(CompiledRule rule, string? plural, int start, int end, StringBuilder output)
    {
        var text = rule.Text;
        var pluralStart = rule.PluralStart;
        if (plural == null || pluralStart < start || pluralStart >= end)
        {
            output.Append(text, start, end - start);
            return;
        }

        var pluralEnd = Math.Min(pluralStart + rule.PluralLength, end);
        output.Append(text, start, pluralStart - start);
        output.Append(plural);
        output.Append(text, pluralEnd, end - pluralEnd);
    }

    private void Substitute(Substitution sub, bool useLong, long longValue, double doubleValue, StringBuilder output,
        IRbnfFormatHost host, int depth)
    {
        if (useLong && sub.RuleSet != null)
        {
            SubstituteLong(sub, longValue, output, host, depth);
            return;
        }

        SubstituteDouble(sub, doubleValue, useLong, output, host, depth);
    }

    private void SubstituteLong(Substitution sub, long number, StringBuilder output, IRbnfFormatHost host, int depth)
    {
        var value = sub.Kind switch
        {
            SubstitutionKind.Multiplier => FloorDiv(number, sub.Divisor),
            SubstitutionKind.Modulus => number - FloorDiv(number, sub.Divisor) * sub.Divisor,
            SubstitutionKind.AbsoluteValue => number == long.MinValue ? long.MaxValue : Math.Abs(number),
            SubstitutionKind.FractionalPart => 0,
            SubstitutionKind.Numerator => number * sub.Divisor,
            _ => number
        };

        if (sub.RuleToUse != null)
        {
            // >>> formats the remainder with the rule before this one, without searching for a rule
            var rule = sub.RuleToUse;
            var plural = rule.PluralForms == null ? null : SelectPlural(rule, value / rule.Divisor, host);
            WriteRule(rule, plural, true, value, value, sub.RuleSet!, output, host, depth + 1);
            return;
        }

        FormatLong(value, sub.RuleSet!, output, host, depth);
    }

    private void SubstituteDouble(Substitution sub, double number, bool fromLong, StringBuilder output, IRbnfFormatHost host, int depth)
    {
        if (sub.Kind == SubstitutionKind.FractionalPart && sub.ByDigits)
        {
            WriteFractionDigits(sub, number, output, host, depth);
            return;
        }

        var value = sub.Kind switch
        {
            SubstitutionKind.Multiplier => sub.RuleSet == null ? number / sub.Divisor : Math.Floor(number / sub.Divisor),
            SubstitutionKind.Modulus => Math.Floor(number % sub.Divisor),
            SubstitutionKind.AbsoluteValue => Math.Abs(number),
            SubstitutionKind.IntegralPart => Math.Floor(number),
            SubstitutionKind.FractionalPart => number - Math.Floor(number),
            SubstitutionKind.Numerator => RoundHalfUp(number * sub.Divisor),
            _ => number
        };

        if (sub.Kind == SubstitutionKind.Numerator && sub.WithZeros && sub.RuleSet != null)
        {
            // "<%name<<" writes the leading zeros of the fraction: 0.003 in thousandths is "zero zero three"
            var digits = (long)value;
            while ((digits *= 10) < sub.Divisor)
            {
                FormatLong(0, sub.RuleSet, output, host, depth);
                output.Append(' ');
            }
        }

        if (sub.RuleSet == null)
        {
            if (fromLong && sub.Pattern!.IndexOf('.') < 0)
            {
                value = Math.Floor(value);
            }

            output.Append(host.FormatNumber(value, sub.Pattern!));
            return;
        }

        if (sub.RuleToUse != null)
        {
            var rule = sub.RuleToUse;
            var plural = rule.PluralForms == null ? null : SelectPlural(rule, PluralValue(rule, value), host);
            WriteRule(rule, plural, false, 0, value, sub.RuleSet, output, host, depth + 1);
            return;
        }

        if (value == Math.Floor(value) && Math.Abs(value) < long.MaxValue)
        {
            // Whole numbers are formatted in integer space, as ICU does
            FormatLong((long)value, sub.RuleSet, output, host, depth);
        }
        else
        {
            FormatDouble(value, sub.RuleSet, output, host, depth);
        }
    }

    /// <summary>
    /// Writes each fraction digit with the rule set: 1.25 becomes "two five", separated by spaces unless the
    /// substitution is &gt;&gt;&gt;.
    /// </summary>
    private void WriteFractionDigits(Substitution sub, double number, StringBuilder output, IRbnfFormatHost host, int depth)
    {
        Span<char> plain = stackalloc char[InvariantNumber.PlainCapacity];
        plain = plain.Slice(0, InvariantNumber.Format(number, plain));
        var dot = plain.IndexOf('.');
        if (dot < 0)
        {
            return;
        }

        for (var i = dot + 1; i < plain.Length; i++)
        {
            if (i > dot + 1 && sub.UseSpaces)
            {
                output.Append(' ');
            }

            FormatLong(plain[i] - '0', sub.RuleSet!, output, host, depth);
        }
    }

    /// <summary>
    /// The number whose plural category picks the text: the number divided by the rule's divisor, or the
    /// numerator of a fraction rule.
    /// </summary>
    private static long PluralValue(CompiledRule rule, double number)
    {
        var value = number >= 0 && number < 1 ? RoundHalfUp(number * rule.Divisor) : number / rule.Divisor;
        return value >= long.MaxValue ? long.MaxValue : (long)value;
    }

    private static string SelectPlural(CompiledRule rule, long value, IRbnfFormatHost host)
    {
        var forms = rule.PluralForms!;

        // An explicit value ("=0{...}") wins over the plural category
        if (rule.HasExplicitForms)
        {
            foreach (var (key, text) in forms)
            {
                if (key.Length > 1 && key[0] == '=' &&
                    long.TryParse(key.AsSpan(1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var explicitValue) &&
                    explicitValue == value)
                {
                    return text;
                }
            }
        }

        var category = host.SelectPlural(value, rule.PluralOrdinal);
        string? other = null;
        foreach (var (key, text) in forms)
        {
            if (key == category)
            {
                return text;
            }

            if (key == PluralOther)
            {
                other = text;
            }
        }

        return other ?? string.Empty;
    }

    private const string PluralOther = "other";

    #endregion

    #region Rule Lookup

    private static CompiledRule? FindRule(CompiledRuleSet ruleSet, double number)
    {
        if (ruleSet.IsFraction)
        {
            return FindFractionRule(ruleSet, number);
        }

        if (double.IsNaN(number))
        {
            return ruleSet.NaN;
        }

        if (number < 0)
        {
            if (ruleSet.Negative != null)
            {
                return ruleSet.Negative;
            }

            number = -number;
        }

        if (double.IsInfinity(number))
        {
            return ruleSet.Infinity;
        }

        if (number != Math.Floor(number))
        {
            if (number < 1 && ruleSet.ProperFraction != null)
            {
                return ruleSet.ProperFraction;
            }

            if (ruleSet.ImproperFraction != null)
            {
                return ruleSet.ImproperFraction;
            }
        }

        if (ruleSet.Default != null)
        {
            return ruleSet.Default;
        }

        var rounded = RoundHalfUp(number);
        return FindNormalRule(ruleSet, rounded >= long.MaxValue ? long.MaxValue : (long)rounded);
    }

    private static CompiledRule FindNormalRule(CompiledRuleSet ruleSet, long number)
    {
        if (number < 0 && ruleSet.Negative != null)
        {
            return ruleSet.Negative;
        }

        var rules = ruleSet.Rules;
        if (rules.Count == 0)
        {
            return ruleSet.Default ?? throw new InvalidOperationException($"The rule set {ruleSet.Name} has no rules.");
        }

        var lo = 0;
        var hi = rules.Count;
        while (lo < hi)
        {
            var mid = (lo + hi) >> 1;
            var baseValue = rules[mid].BaseValue;
            if (baseValue == number)
            {
                return rules[mid];
            }

            if (baseValue > number)
            {
                hi = mid;
            }
            else
            {
                lo = mid + 1;
            }
        }

        if (hi == 0)
        {
            throw new InvalidOperationException($"The rule set {ruleSet.Name} cannot format the value {number}.");
        }

        var result = rules[hi - 1];

        // "101: << hundred >>" must not write "two hundred zero" for 200: use the rule at 100
        if (result.ShouldRollBack(number))
        {
            if (hi == 1)
            {
                throw new InvalidOperationException($"The rule set {ruleSet.Name} cannot roll back from the rule at {result.BaseValue}.");
            }

            result = rules[hi - 2];
        }

        return result;
    }

    /// <summary>
    /// In a fraction rule set the base values are denominators: picks the rule whose denominator gives the
    /// fraction a whole numerator, or the closest one (0.3 picks "10: ... tenths").
    /// </summary>
    private static CompiledRule? FindFractionRule(CompiledRuleSet ruleSet, double number)
    {
        var rules = ruleSet.Rules;
        if (rules.Count == 0)
        {
            return ruleSet.Default;
        }

        var winner = 0;
        try
        {
            decimal leastCommonMultiple = Math.Max(rules[0].BaseValue, 1);
            for (var i = 1; i < rules.Count; i++)
            {
                leastCommonMultiple = Lcm(leastCommonMultiple, Math.Max(rules[i].BaseValue, 1));
            }

            var numerator = Math.Round((decimal)number * leastCommonMultiple, MidpointRounding.AwayFromZero);
            var difference = decimal.MaxValue;
            for (var i = 0; i < rules.Count; i++)
            {
                var distance = numerator * rules[i].BaseValue % leastCommonMultiple;
                if (leastCommonMultiple - distance < distance)
                {
                    distance = leastCommonMultiple - distance;
                }

                if (distance < difference)
                {
                    difference = distance;
                    winner = i;
                    if (difference == 0)
                    {
                        break;
                    }
                }
            }
        }
        catch (OverflowException)
        {
            winner = 0;
        }

        // Two rules with the same denominator: the first for a numerator of 1, the second for the others
        if (winner + 1 < rules.Count && rules[winner + 1].BaseValue == rules[winner].BaseValue)
        {
            var numerator = RoundHalfUp(number * rules[winner].BaseValue);
            if (numerator < 1 || numerator >= 2)
            {
                winner++;
            }
        }

        return rules[winner];
    }

    private static decimal Lcm(decimal a, decimal b)
    {
        var x = a;
        var y = b;
        while (y != 0)
        {
            (x, y) = (y, x % y);
        }

        return a / x * b;
    }

    private static long FloorDiv(long value, long divisor)
    {
        var quotient = value / divisor;
        return value % divisor != 0 && (value < 0) != (divisor < 0) ? quotient - 1 : quotient;
    }

    private static double RoundHalfUp(double value)
    {
        return Math.Floor(value + 0.5);
    }

    private static bool IsPrivate(string ruleSetName)
    {
        return ruleSetName.StartsWith("%%", StringComparison.Ordinal);
    }

    #endregion

    #region Compilation

    private Dictionary<string, CompiledRuleSet> Compile()
    {
        var compiled = new Dictionary<string, CompiledRuleSet>(StringComparer.Ordinal);
        foreach (var name in _ruleSets.Keys)
        {
            compiled[name] = new CompiledRuleSet(name);
        }

        MarkFractionRuleSets(compiled);

        foreach (var pair in _ruleSets)
        {
            var ruleSet = compiled[pair.Key];
            foreach (var raw in pair.Value.Rules)
            {
                var predecessor = ruleSet.Rules.Count > 0 ? ruleSet.Rules[ruleSet.Rules.Count - 1] : null;
                foreach (var rule in Expand(raw, ruleSet, predecessor, compiled))
                {
                    ruleSet.Add(rule);
                }
            }
        }

        return compiled;
    }

    /// <summary>
    /// A rule set that a fraction rule formats the fraction part with ("0.x: &gt;%%fractions&gt;") is a fraction
    /// rule set: its base values are denominators.
    /// </summary>
    private void MarkFractionRuleSets(Dictionary<string, CompiledRuleSet> compiled)
    {
        foreach (var pair in _ruleSets)
        {
            foreach (var raw in pair.Value.Rules)
            {
                if (raw.RuleType != RbnfRuleType.Decimal && raw.RuleType != RbnfRuleType.ProperFraction &&
                    raw.RuleType != RbnfRuleType.Default)
                {
                    continue;
                }

                var text = Normalize(raw.Output);
                var start = text.IndexOf(">%", StringComparison.Ordinal);
                while (start >= 0)
                {
                    var end = text.IndexOf('>', start + 1);
                    if (end < 0)
                    {
                        break;
                    }

                    var name = text.Substring(start + 1, end - start - 1);
                    if (name != pair.Key && compiled.TryGetValue(name, out var target))
                    {
                        target.IsFraction = true;
                    }

                    start = text.IndexOf(">%", end + 1, StringComparison.Ordinal);
                }
            }
        }
    }

    /// <summary>
    /// Turns a CLDR rule into ICU's rules: a rule with an optional part "[...]" whose base value is a multiple
    /// of its divisor becomes a rule without the part at the base value and one with it at the next value.
    /// "[a|b]" puts "b" in place of the part in the first rule.
    /// </summary>
    private static List<CompiledRule> Expand(RbnfRule raw, CompiledRuleSet ruleSet, CompiledRule? predecessor,
        Dictionary<string, CompiledRuleSet> all)
    {
        var type = raw.RuleType;
        var text = Normalize(raw.Output);
        var baseValue = type == RbnfRuleType.Normal ? (long)raw.BaseValue : 0;
        var divisor = Math.Max(1, (long)raw.Divisor);
        var result = new List<CompiledRule>(2);

        var open = text.IndexOf('[');
        var close = open < 0 ? -1 : text.IndexOf(']', open);
        if (close < 0 || type == RbnfRuleType.ProperFraction || type == RbnfRuleType.Negative ||
            type == RbnfRuleType.Infinity || type == RbnfRuleType.NotANumber)
        {
            result.Add(Make(type, baseValue, divisor, text, ruleSet, predecessor, all));
            return result;
        }

        var alternative = text.IndexOf('|', open);
        if (alternative > close)
        {
            alternative = -1;
        }

        var before = text.Substring(0, open);
        var after = text.Substring(close + 1);
        var without = before + (alternative >= 0 ? text.Substring(alternative + 1, close - alternative - 1) : string.Empty) + after;
        var with = before + (alternative >= 0 ? text.Substring(open + 1, alternative - open - 1) : text.Substring(open + 1, close - open - 1)) + after;

        var withType = type;
        var withBase = baseValue;
        if ((type == RbnfRuleType.Normal && baseValue > 0 && baseValue % divisor == 0) ||
            type == RbnfRuleType.Decimal || type == RbnfRuleType.Default)
        {
            var withoutType = type;
            if (type == RbnfRuleType.Normal)
            {
                if (!ruleSet.IsFraction)
                {
                    withBase = baseValue + 1;
                }
            }
            else if (type == RbnfRuleType.Decimal)
            {
                withoutType = RbnfRuleType.ProperFraction;
            }
            else
            {
                withType = RbnfRuleType.Decimal;
            }

            result.Add(Make(withoutType, baseValue, divisor, without, ruleSet, predecessor, all));
        }

        result.Add(Make(withType, withBase, divisor, with, ruleSet, predecessor, all));
        return result;
    }

    private static CompiledRule Make(RbnfRuleType type, long baseValue, long divisor, string text, CompiledRuleSet ruleSet,
        CompiledRule? predecessor, Dictionary<string, CompiledRuleSet> all)
    {
        var rule = new CompiledRule(type, baseValue, divisor);
        rule.Sub1 = Extract(ref text, rule, ruleSet, predecessor, all);
        if (rule.Sub1 != null)
        {
            rule.Sub2 = Extract(ref text, rule, ruleSet, predecessor, all);
        }

        rule.Text = text;

        var pluralStart = text.IndexOf("$(", StringComparison.Ordinal);
        var pluralEnd = pluralStart < 0 ? -1 : text.IndexOf(")$", pluralStart, StringComparison.Ordinal);
        if (pluralEnd >= 0)
        {
            var comma = text.IndexOf(',', pluralStart);
            if (comma < 0 || comma > pluralEnd)
            {
                throw new FormatException($"Rule '{text}' has a plural format without a type.");
            }

            rule.PluralStart = pluralStart;
            rule.PluralLength = pluralEnd + 2 - pluralStart;
            rule.PluralOrdinal = text.Substring(pluralStart + 2, comma - pluralStart - 2) == "ordinal";
            rule.PluralForms = ParsePluralForms(text.Substring(comma + 1, pluralEnd - comma - 1));
            rule.HasExplicitForms = rule.PluralForms.Exists(form => form.Key.StartsWith("=", StringComparison.Ordinal));
        }

        return rule;
    }

    /// <summary>
    /// Takes the first substitution token ("&lt;&lt;", "&gt;%name&gt;", "=#,##0=", "&gt;&gt;&gt;") out of the rule text.
    /// </summary>
    private static Substitution? Extract(ref string text, CompiledRule rule, CompiledRuleSet ruleSet, CompiledRule? predecessor,
        Dictionary<string, CompiledRuleSet> all)
    {
        var start = -1;
        foreach (var prefix in SubstitutionPrefixes)
        {
            var index = text.IndexOf(prefix, StringComparison.Ordinal);
            if (index >= 0 && (start < 0 || index < start))
            {
                start = index;
            }
        }

        if (start < 0)
        {
            return null;
        }

        int end;
        if (string.CompareOrdinal(text, start, ">>>", 0, 3) == 0)
        {
            end = start + 2;
        }
        else
        {
            var c = text[start];
            end = text.IndexOf(c, start + 1);

            // "<%name<<" in a fraction rule set
            if (c == '<' && end >= 0 && end < text.Length - 1 && text[end + 1] == c)
            {
                end++;
            }
        }

        if (end < 0)
        {
            return null;
        }

        var token = text.Substring(start, end - start + 1);
        text = text.Remove(start, end - start + 1);
        return MakeSubstitution(start, token, rule, ruleSet, predecessor, all);
    }

    private static Substitution MakeSubstitution(int position, string token, CompiledRule rule, CompiledRuleSet ruleSet,
        CompiledRule? predecessor, Dictionary<string, CompiledRuleSet> all)
    {
        var sub = new Substitution { Position = position };
        var isFractionRule = rule.Type == RbnfRuleType.Decimal || rule.Type == RbnfRuleType.ProperFraction ||
                             rule.Type == RbnfRuleType.Default;

        switch (token[0])
        {
            case '<':
                if (rule.Type == RbnfRuleType.Negative)
                {
                    throw new FormatException("<< is not allowed in a negative-number rule.");
                }

                if (isFractionRule)
                {
                    sub.Kind = SubstitutionKind.IntegralPart;
                }
                else if (ruleSet.IsFraction)
                {
                    sub.Kind = SubstitutionKind.Numerator;
                    sub.Divisor = Math.Max(1, rule.BaseValue);
                    if (token.Length > 2 && token.EndsWith("<<", StringComparison.Ordinal))
                    {
                        sub.WithZeros = true;
                        token = token.Substring(0, token.Length - 1);
                    }
                }
                else
                {
                    sub.Kind = SubstitutionKind.Multiplier;
                    sub.Divisor = rule.Divisor;
                }

                break;

            case '>':
                if (rule.Type == RbnfRuleType.Negative)
                {
                    sub.Kind = SubstitutionKind.AbsoluteValue;
                }
                else if (isFractionRule)
                {
                    sub.Kind = SubstitutionKind.FractionalPart;
                }
                else if (ruleSet.IsFraction)
                {
                    throw new FormatException(">> is not allowed in a fraction rule set.");
                }
                else
                {
                    sub.Kind = SubstitutionKind.Modulus;
                    sub.Divisor = rule.Divisor;
                    if (token == ">>>")
                    {
                        sub.RuleToUse = predecessor;
                    }
                }

                break;

            default:
                sub.Kind = SubstitutionKind.SameValue;
                break;
        }

        // The token's inside names the rule set or the decimal pattern: "<<" and ">>>" use this rule set
        var inside = token.Substring(1, token.Length - 2);
        if (inside.Length == 0 || inside[0] == '>')
        {
            sub.RuleSet = ruleSet;
        }
        else if (inside[0] == '%')
        {
            sub.RuleSet = all.TryGetValue(inside, out var target)
                ? target
                : throw new FormatException($"No rule set named {inside}.");
        }
        else if (inside[0] == '#' || inside[0] == '0')
        {
            sub.Pattern = inside;
        }
        else
        {
            throw new FormatException($"Illegal substitution {token}.");
        }

        if (sub.Kind == SubstitutionKind.FractionalPart)
        {
            sub.ByDigits = token == ">>" || token == ">>>" || sub.RuleSet == ruleSet;
            sub.UseSpaces = token != ">>>";
        }

        return sub;
    }

    /// <summary>Parses "one{тысяча}few{тысячи}other{тысяч}".</summary>
    private static List<(string Key, string Text)> ParsePluralForms(string pattern)
    {
        var forms = new List<(string Key, string Text)>();
        var i = 0;
        while (i < pattern.Length)
        {
            var open = pattern.IndexOf('{', i);
            if (open < 0)
            {
                break;
            }

            var key = pattern.Substring(i, open - i).Trim();
            var depth = 1;
            var close = open + 1;
            while (close < pattern.Length && depth > 0)
            {
                if (pattern[close] == '{')
                {
                    depth++;
                }
                else if (pattern[close] == '}')
                {
                    depth--;
                }

                close++;
            }

            forms.Add((key, pattern.Substring(open + 1, close - open - 2)));
            i = close;
        }

        return forms;
    }

    /// <summary>CLDR 48 and earlier write the substitution arrows as ← and →, ICU as &lt; and &gt;.</summary>
    private static string Normalize(string text)
    {
        return text.Replace('←', '<').Replace('→', '>');
    }

    #endregion

    #region Model

    private sealed class CompiledRuleSet
    {
        public CompiledRuleSet(string name)
        {
            Name = name;
        }

        public string Name { get; }

        public bool IsFraction { get; set; }

        public List<CompiledRule> Rules { get; } = new();

        public CompiledRule? Negative { get; private set; }

        public CompiledRule? ImproperFraction { get; private set; }

        public CompiledRule? ProperFraction { get; private set; }

        public CompiledRule? Default { get; private set; }

        public CompiledRule? Infinity { get; private set; }

        public CompiledRule? NaN { get; private set; }

        public void Add(CompiledRule rule)
        {
            switch (rule.Type)
            {
                case RbnfRuleType.Negative:
                    Negative = rule;
                    break;
                case RbnfRuleType.Decimal:
                    ImproperFraction ??= rule;
                    break;
                case RbnfRuleType.ProperFraction:
                    ProperFraction ??= rule;
                    break;
                case RbnfRuleType.Default:
                    Default ??= rule;
                    break;
                case RbnfRuleType.Infinity:
                    Infinity = rule;
                    break;
                case RbnfRuleType.NotANumber:
                    NaN = rule;
                    break;
                default:
                    Rules.Add(rule);
                    break;
            }
        }
    }

    private sealed class CompiledRule
    {
        public CompiledRule(RbnfRuleType type, long baseValue, long divisor)
        {
            Type = type;
            BaseValue = baseValue;
            Divisor = divisor;
        }

        public RbnfRuleType Type { get; }

        public long BaseValue { get; }

        public long Divisor { get; }

        /// <summary>The rule text without its substitution tokens.</summary>
        public string Text { get; set; } = string.Empty;

        public Substitution? Sub1 { get; set; }

        public Substitution? Sub2 { get; set; }

        public int PluralStart { get; set; } = -1;

        public int PluralLength { get; set; }

        public bool PluralOrdinal { get; set; }

        public List<(string Key, string Text)>? PluralForms { get; set; }

        public bool HasExplicitForms { get; set; }

        /// <summary>
        /// True when the rule has a remainder substitution, the number is a multiple of the divisor and the
        /// base value is not: the rule before this one formats the number without a "zero" remainder.
        /// </summary>
        public bool ShouldRollBack(long number)
        {
            var hasModulus = Sub1?.Kind == SubstitutionKind.Modulus || Sub2?.Kind == SubstitutionKind.Modulus;
            return hasModulus && number % Divisor == 0 && BaseValue % Divisor != 0;
        }
    }

    private enum SubstitutionKind
    {
        SameValue,
        Multiplier,
        Modulus,
        AbsoluteValue,
        IntegralPart,
        FractionalPart,
        Numerator
    }

    private sealed class Substitution
    {
        public int Position { get; set; }

        public SubstitutionKind Kind { get; set; }

        public CompiledRuleSet? RuleSet { get; set; }

        public string? Pattern { get; set; }

        /// <summary>The rule's divisor, or the denominator of a numerator substitution.</summary>
        public long Divisor { get; set; } = 1;

        public CompiledRule? RuleToUse { get; set; }

        public bool ByDigits { get; set; }

        public bool UseSpaces { get; set; }

        public bool WithZeros { get; set; }
    }

    /// <summary>Digits and plural categories without locale data.</summary>
    private sealed class CultureHost : IRbnfFormatHost
    {
        private readonly CultureInfo _culture;

        public CultureHost(CultureInfo culture)
        {
            _culture = culture;
        }

        public string FormatNumber(double value, string pattern)
        {
            return value.ToString(pattern, _culture);
        }

        public string SelectPlural(double value, bool ordinal)
        {
            return !ordinal && value == 1 ? "one" : PluralOther;
        }
    }

    #endregion
}
