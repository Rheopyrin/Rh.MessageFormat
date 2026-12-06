using System;
using System.Collections.Generic;

namespace Rh.MessageFormat.Formatting.Spellout;

/// <summary>
/// Represents a named set of RBNF rules.
/// </summary>
public sealed class RbnfRuleSet
{
    /// <summary>
    /// The name of this rule set (e.g., "%spellout-cardinal").
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Whether this is a private rule set (starts with %%).
    /// </summary>
    public bool IsPrivate => Name.StartsWith("%%");

    /// <summary>
    /// The rules in this set as CLDR lists them, ordered by base value; <see cref="RbnfEngine"/> interprets them.
    /// </summary>
    public IReadOnlyList<RbnfRule> Rules { get; }

    private readonly RbnfRule? _negativeRule;
    private readonly RbnfRule? _decimalRule;
    private readonly RbnfRule? _infinityRule;
    private readonly RbnfRule? _nanRule;

    public RbnfRuleSet(string name, IReadOnlyList<RbnfRule> rules)
    {
        Name = name;
        Rules = rules;

        // Cache special rules for quick access
        foreach (var rule in rules)
        {
            switch (rule.RuleType)
            {
                case RbnfRuleType.Negative:
                    _negativeRule = rule;
                    break;
                case RbnfRuleType.Decimal:
                    _decimalRule = rule;
                    break;
                case RbnfRuleType.Infinity:
                    _infinityRule = rule;
                    break;
                case RbnfRuleType.NotANumber:
                    _nanRule = rule;
                    break;
            }
        }
    }

    /// <summary>
    /// Gets the rule for a negative number.
    /// </summary>
    public RbnfRule? NegativeRule => _negativeRule;

    /// <summary>
    /// Gets the rule for a decimal number.
    /// </summary>
    public RbnfRule? DecimalRule => _decimalRule;

    /// <summary>
    /// Gets the rule for infinity.
    /// </summary>
    public RbnfRule? InfinityRule => _infinityRule;

    /// <summary>
    /// Gets the rule for NaN.
    /// </summary>
    public RbnfRule? NanRule => _nanRule;
}
