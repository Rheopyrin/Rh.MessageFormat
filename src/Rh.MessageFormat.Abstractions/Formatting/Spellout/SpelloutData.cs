using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;

namespace Rh.MessageFormat.Formatting.Spellout;

/// <summary>
/// Contains RBNF spellout data for a locale.
/// </summary>
public sealed class SpelloutData
{
    private const string CardinalRuleSet = "%spellout-cardinal";
    private const string OrdinalRuleSet = "%spellout-ordinal";
    private const string VerboseRuleSet = "%spellout-cardinal-verbose";
    private const string YearRuleSet = "%spellout-numbering-year";
    private const char RuleSetPrefix = '%';

    // Names come from message patterns: keep at most this many resolved names
    private const int MaxResolvedNames = 256;

    private readonly Dictionary<string, RbnfRuleSet> _ruleSets;
    private readonly RbnfEngine _engine;
    private readonly ConcurrentDictionary<string, string> _resolvedNames = new(StringComparer.Ordinal);
    private int _resolvedCount;

    public SpelloutData(string locale, Dictionary<string, RbnfRuleSet> ruleSets)
    {
        _ruleSets = ruleSets;
        _engine = new RbnfEngine(ruleSets, GetCulture(locale));
    }

    /// <summary>
    /// Gets the available rule set names.
    /// </summary>
    public IEnumerable<string> RuleSetNames => _ruleSets.Keys;

    /// <summary>
    /// The rule set ICU's <c>{n, spellout}</c> formats with: "%spellout-numbering" when the locale has it.
    /// </summary>
    public string? DefaultRuleSetName => _engine.DefaultRuleSetName;

    /// <summary>
    /// Checks if a rule set exists.
    /// </summary>
    public bool HasRuleSet(string name) => _ruleSets.ContainsKey(name);

    /// <summary>
    /// Finds the rule set for a name: the rule set itself ("%spellout-ordinal" or "spellout-ordinal"), else
    /// the first public one that refines it ("%spellout-ordinal-masculine"), else the default rule set.
    /// </summary>
    public string? ResolveRuleSetName(string name)
    {
        if (_resolvedNames.TryGetValue(name, out var resolved))
        {
            return resolved;
        }

        resolved = FindRuleSetName(name);
        if (resolved != null && Volatile.Read(ref _resolvedCount) < MaxResolvedNames && _resolvedNames.TryAdd(name, resolved))
        {
            Interlocked.Increment(ref _resolvedCount);
        }

        return resolved;
    }

    private string? FindRuleSetName(string name)
    {
        var fullName = name.Length > 0 && name[0] == RuleSetPrefix ? name : RuleSetPrefix + name;
        if (_ruleSets.ContainsKey(fullName))
        {
            return fullName;
        }

        foreach (var ruleSetName in _ruleSets.Keys)
        {
            if (ruleSetName.Length > fullName.Length + 1 && ruleSetName[fullName.Length] == '-' &&
                ruleSetName.StartsWith(fullName, StringComparison.Ordinal))
            {
                return ruleSetName;
            }
        }

        return DefaultRuleSetName;
    }

    /// <summary>
    /// Formats a number using the specified rule set.
    /// </summary>
    public string Format(double number, string ruleSetName)
    {
        return _engine.Format(number, ruleSetName);
    }

    /// <summary>
    /// Formats a number using the specified rule set, with the locale's digits and plural rules from
    /// <paramref name="host"/>.
    /// </summary>
    public string Format(double number, string ruleSetName, IRbnfFormatHost? host)
    {
        return _engine.Format(number, ruleSetName, host);
    }

    /// <summary>
    /// Appends a number formatted with the rule set that <paramref name="ruleSetName"/> resolves to
    /// (see <see cref="ResolveRuleSetName"/>) to <paramref name="output"/>.
    /// </summary>
    public void Format(double number, string ruleSetName, IRbnfFormatHost? host, StringBuilder output)
    {
        _engine.Format(number, ResolveRuleSetName(ruleSetName) ?? ruleSetName, host, output);
    }

    /// <summary>
    /// Formats a number as cardinal words (e.g., "one hundred twenty-three").
    /// </summary>
    public string FormatCardinal(double number, IRbnfFormatHost? host = null)
    {
        return FormatWith(number, CardinalRuleSet, host);
    }

    /// <summary>
    /// Formats a number as ordinal words (e.g., "first", "second", "third").
    /// </summary>
    public string FormatOrdinal(double number, IRbnfFormatHost? host = null)
    {
        return FormatWith(number, OrdinalRuleSet, host);
    }

    /// <summary>
    /// Formats a number using verbose spellout (e.g., "one hundred and twenty-three").
    /// </summary>
    public string FormatVerbose(double number, IRbnfFormatHost? host = null)
    {
        return FormatWith(number, _ruleSets.ContainsKey(VerboseRuleSet) ? VerboseRuleSet : CardinalRuleSet, host);
    }

    /// <summary>
    /// Formats a year (e.g., "nineteen ninety-nine").
    /// </summary>
    public string FormatYear(double number, IRbnfFormatHost? host = null)
    {
        return FormatWith(number, YearRuleSet, host);
    }

    /// <summary>
    /// Formats a number with the default rule set, as ICU's <c>{n, spellout}</c> does.
    /// </summary>
    public string FormatDefault(double number, IRbnfFormatHost? host = null)
    {
        return _engine.Format(number, DefaultRuleSetName ?? CardinalRuleSet, host);
    }

    private string FormatWith(double number, string ruleSetName, IRbnfFormatHost? host)
    {
        return _engine.Format(number, ResolveRuleSetName(ruleSetName) ?? ruleSetName, host);
    }

    private static CultureInfo GetCulture(string locale)
    {
        try
        {
            return CultureInfo.GetCultureInfo(locale.Replace('_', '-'));
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }
}
