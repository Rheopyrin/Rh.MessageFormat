using System.Collections.Generic;
using System.Globalization;
using Rh.MessageFormat.Formatting.Spellout;
using Xunit;

namespace Rh.MessageFormat.Tests.Formatting.Spellout;

/// <summary>
/// Tests for RbnfEngine optional sections.
/// </summary>
public class RbnfEngineTests
{
    private static string Format(double number, params (string Key, string Value)[] rules)
    {
        var parsed = new List<RbnfRule>();
        foreach (var (key, value) in rules)
        {
            parsed.Add(RbnfRule.Parse(key, value));
        }

        var ruleSets = new Dictionary<string, RbnfRuleSet> { ["%test"] = new RbnfRuleSet("%test", parsed) };
        return new RbnfEngine(ruleSets, CultureInfo.InvariantCulture).Format(number, "%test");
    }

    private static readonly (string, string)[] OrdinalRules =
    {
        ("0", "zeroth;"), ("1", "first;"), ("2", "second;"),
        ("20", "twent[y-→→|ieth];")
    };

    [Theory]
    [InlineData(20, "twentieth")]
    [InlineData(21, "twenty-first")]
    [InlineData(22, "twenty-second")]
    public void OptionalSection_WithAlternative_PicksTextByRemainder(double number, string expected)
    {
        Assert.Equal(expected, Format(number, OrdinalRules));
    }

    [Theory]
    [InlineData(20, "twenty")]
    [InlineData(21, "twenty-one")]
    public void OptionalSection_WithoutAlternative_IsOmittedForEvenMultiple(double number, string expected)
    {
        Assert.Equal(expected, Format(number, ("0", "zero;"), ("1", "one;"), ("20", "twenty[-→→];")));
    }
}
