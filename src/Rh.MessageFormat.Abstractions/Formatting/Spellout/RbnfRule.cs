using System;
using System.Globalization;

namespace Rh.MessageFormat.Formatting.Spellout;

/// <summary>
/// Represents a single RBNF rule as written in CLDR: a descriptor ("100", "1000/100", "-x", "x.x", "0.x")
/// and the rule text ("&lt;&lt; hundred[ &gt;&gt;]"). <see cref="RbnfEngine"/> interprets the rule text.
/// </summary>
public sealed class RbnfRule
{
    private const int DefaultRadix = 10;

    /// <summary>
    /// The base value this rule applies to.
    /// For special rules: -1 = negative, -2 = improper fraction (x.x), -3 = infinity, -4 = NaN,
    /// -5 = proper fraction (0.x), -6 = default rule (x.0).
    /// </summary>
    public double BaseValue { get; }

    /// <summary>
    /// The divisor of the rule's substitutions: its radix raised to the highest power not above the base value
    /// (100 for "100", "1000/100" and "199"; 20 for "80/20").
    /// </summary>
    public double Divisor { get; }

    /// <summary>
    /// The rule output template.
    /// </summary>
    public string Output { get; }

    /// <summary>
    /// Special rule type.
    /// </summary>
    public RbnfRuleType RuleType { get; }

    public RbnfRule(double baseValue, double divisor, string output, RbnfRuleType ruleType = RbnfRuleType.Normal)
    {
        BaseValue = baseValue;
        Divisor = divisor;
        Output = output;
        RuleType = ruleType;
    }

    /// <summary>
    /// Parses a CLDR rule: <paramref name="key"/> is the descriptor, <paramref name="value"/> the rule text
    /// with its closing ';'.
    /// </summary>
    public static RbnfRule Parse(string key, string value)
    {
        var output = value.TrimEnd(';');

        // A leading apostrophe keeps the whitespace after it ("' and =%spellout-cardinal=")
        if (output.Length > 0 && output[0] == '\'')
        {
            output = output.Substring(1);
        }

        switch (key)
        {
            case "-x":
                return new RbnfRule(-1, 1, output, RbnfRuleType.Negative);
            case "x.x":
            case "x,x": // Some locales use comma as decimal separator in RBNF
                return new RbnfRule(-2, 1, output, RbnfRuleType.Decimal);
            case "0.x":
            case "0,x":
                return new RbnfRule(-5, 1, output, RbnfRuleType.ProperFraction);
            case "x.0":
            case "x,0":
                return new RbnfRule(-6, 1, output, RbnfRuleType.Default);
            case "Inf":
                return new RbnfRule(-3, 1, output, RbnfRuleType.Infinity);
            case "NaN":
                return new RbnfRule(-4, 1, output, RbnfRuleType.NotANumber);
        }

        // "100", "1000/100" (radix 100) and "100>" (one power lower per '>')
        var descriptor = key;
        var lowerPowers = 0;
        while (descriptor.Length > 0 && descriptor[descriptor.Length - 1] == '>')
        {
            lowerPowers++;
            descriptor = descriptor.Substring(0, descriptor.Length - 1);
        }

        var radix = DefaultRadix;
        var slashIndex = descriptor.IndexOf('/');
        if (slashIndex > 0)
        {
            radix = int.Parse(descriptor.Substring(slashIndex + 1), NumberStyles.None, CultureInfo.InvariantCulture);
            descriptor = descriptor.Substring(0, slashIndex);
        }

        var baseValue = double.Parse(descriptor.Replace(",", string.Empty), NumberStyles.None, CultureInfo.InvariantCulture);
        var exponent = Math.Max(0, ExpectedExponent(baseValue, radix) - lowerPowers);
        return new RbnfRule(baseValue, Math.Pow(radix, exponent), output);
    }

    /// <summary>The highest power of the radix that is not above the base value, as ICU computes it.</summary>
    private static int ExpectedExponent(double baseValue, int radix)
    {
        if (radix <= 1 || baseValue < 1)
        {
            return 0;
        }

        // Math.Log(1000) / Math.Log(10) can come out as 2.9999999996
        var exponent = (int)(Math.Log(baseValue) / Math.Log(radix));
        return Math.Pow(radix, exponent + 1) <= baseValue ? exponent + 1 : exponent;
    }
}

/// <summary>
/// Type of RBNF rule.
/// </summary>
public enum RbnfRuleType
{
    /// <summary>A rule for whole numbers from its base value.</summary>
    Normal,

    /// <summary>"-x": negative numbers.</summary>
    Negative,

    /// <summary>"x.x": numbers with a fraction (improper fraction rule).</summary>
    Decimal,

    /// <summary>"Inf": infinity.</summary>
    Infinity,

    /// <summary>"NaN": not a number.</summary>
    NotANumber,

    /// <summary>"0.x": numbers between 0 and 1 (proper fraction rule).</summary>
    ProperFraction,

    /// <summary>"x.0": every number the other special rules don't take (default rule).</summary>
    Default
}
