using Rh.MessageFormat.CldrGenerator.Generators;
using Xunit;

namespace Rh.MessageFormat.CldrGenerator.Tests;

/// <summary>
/// Tests for RbnfRulesReader - reading RBNF rules from the inline (CLDR 48 and earlier)
/// and external text file (CLDR 49+) layouts.
/// </summary>
public class RbnfRulesReaderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "rbnf-reader-" + Guid.NewGuid().ToString("N"));

    public RbnfRulesReaderTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void ParseRulesText_ReadsRuleSetsAndConvertsArrows()
    {
        var text = "%%2d-year:\n0: hundred;\n1: oh-=%spellout-numbering=;\n" +
                   "%spellout-ordinal:\n-x: minus >>;\n20: twent[y->>|ieth];\n100: <%spellout-numbering< hundred[ >>|th];\n";

        var ruleSets = RbnfRulesReader.ParseRulesText(text);

        Assert.Equal(new[] { "%%2d-year", "%spellout-ordinal" }, ruleSets.Keys);
        Assert.Equal(new[] { ("0", "hundred;"), ("1", "oh-=%spellout-numbering=;") }, ruleSets["%%2d-year"]);
        Assert.Equal(new[]
        {
            ("-x", "minus →→;"),
            ("20", "twent[y-→→|ieth];"),
            ("100", "←%spellout-numbering← hundred[ →→|th];")
        }, ruleSets["%spellout-ordinal"]);
    }

    [Fact]
    public void ParseRulesText_KeepsLeadingApostropheAndColonsInRuleText()
    {
        var ruleSets = RbnfRulesReader.ParseRulesText("%%th:\r\n1: ' =%spellout-ordinal=;\r\n1000000000000000000: =#,##0=':e;\r\n");

        Assert.Equal(new[] { ("1", "' =%spellout-ordinal=;"), ("1000000000000000000", "=#,##0=':e;") }, ruleSets["%%th"]);
    }

    [Fact]
    public async Task ReadAsync_ReadsExternalRulesFile()
    {
        await File.WriteAllTextAsync(Path.Combine(_dir, "en-SpelloutRules.txt"), "%spellout-cardinal:\n0: zero;\n");
        var json = Path.Combine(_dir, "en.json");
        await File.WriteAllTextAsync(json,
            """{ "rbnf": { "identity": { "language": "en" }, "rbnf": { "SpelloutRules": { "_rbnfRulesFile": "en-SpelloutRules.txt" } } } }""");

        var ruleSets = await RbnfRulesReader.ReadAsync(json, "SpelloutRules");

        Assert.NotNull(ruleSets);
        Assert.Equal(new[] { ("0", "zero;") }, ruleSets["%spellout-cardinal"]);
    }

    [Fact]
    public async Task ReadAsync_ReadsInlineRules()
    {
        var json = Path.Combine(_dir, "en.json");
        await File.WriteAllTextAsync(json,
            """{ "rbnf": { "rbnf": { "SpelloutRules": { "%spellout-cardinal": [["0", "zero;"], ["-x", "minus →→;"]] } } } }""");

        var ruleSets = await RbnfRulesReader.ReadAsync(json, "SpelloutRules");

        Assert.NotNull(ruleSets);
        Assert.Equal(new[] { ("0", "zero;"), ("-x", "minus →→;") }, ruleSets["%spellout-cardinal"]);
    }

    [Fact]
    public async Task ReadAsync_ReturnsNull_WhenGroupOrFileMissing()
    {
        var json = Path.Combine(_dir, "en.json");
        await File.WriteAllTextAsync(json,
            """{ "rbnf": { "rbnf": { "OrdinalRules": { "_rbnfRulesFile": "missing.txt" } } } }""");

        Assert.Null(await RbnfRulesReader.ReadAsync(json, "SpelloutRules"));
        Assert.Null(await RbnfRulesReader.ReadAsync(json, "OrdinalRules"));
    }
}
