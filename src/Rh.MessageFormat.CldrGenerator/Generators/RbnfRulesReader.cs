using System.Text.Json;

namespace Rh.MessageFormat.CldrGenerator.Generators;

/// <summary>
/// Reads CLDR RBNF rule sets (e.g. "SpelloutRules", "OrdinalRules") from cldr-json, in either layout:
/// <list type="bullet">
/// <item>CLDR 48 and earlier: rules inline in <c>rbnf/{locale}.json</c>, as
/// <c>{ "%spellout-cardinal": [["0", "zero;"], ...] }</c>, with substitution arrows as ← and →.</item>
/// <item>CLDR 49 and later: <c>{ "_rbnfRulesFile": "en-SpelloutRules.txt" }</c>, pointing to a text file
/// next to the JSON with lines <c>%spellout-cardinal:</c> and <c>0: zero;</c>, using ICU's ASCII
/// &lt; and &gt; arrows.</item>
/// </list>
/// Rules are returned in the inline layout (arrows as ← and →), which the runtime RBNF engine expects.
/// </summary>
public static class RbnfRulesReader
{
    private const string RulesFileProperty = "_rbnfRulesFile";

    /// <summary>
    /// Reads the rule sets of one RBNF group (e.g. "SpelloutRules") from an <c>rbnf/{locale}.json</c> file.
    /// </summary>
    /// <returns>Rule sets by name, in file order, or null when the group is missing.</returns>
    public static async Task<Dictionary<string, List<(string Key, string Value)>>?> ReadAsync(
        string jsonFile, string group, CancellationToken ct = default)
    {
        var json = await File.ReadAllTextAsync(jsonFile, ct);
        using var doc = JsonDocument.Parse(json);

        if (!doc.RootElement.TryGetProperty("rbnf", out var rbnfRoot) ||
            !rbnfRoot.TryGetProperty("rbnf", out var rbnfData) ||
            !rbnfData.TryGetProperty(group, out var groupElement) ||
            groupElement.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        // CLDR 49+: rules live in an external text file
        if (groupElement.TryGetProperty(RulesFileProperty, out var rulesFileElement) &&
            rulesFileElement.ValueKind == JsonValueKind.String)
        {
            var rulesFile = rulesFileElement.GetString();
            if (string.IsNullOrEmpty(rulesFile))
            {
                return null;
            }

            var rulesPath = Path.Combine(Path.GetDirectoryName(jsonFile)!, rulesFile);
            if (!File.Exists(rulesPath))
            {
                return null;
            }

            return ParseRulesText(await File.ReadAllTextAsync(rulesPath, ct));
        }

        // CLDR 48 and earlier: rules inline
        return ParseInlineRules(groupElement);
    }

    /// <summary>
    /// Parses the CLDR 49+ RBNF text layout:
    /// <code>
    /// %spellout-numbering:
    /// -x: minus >>;
    /// 0: =%spellout-cardinal=;
    /// </code>
    /// </summary>
    public static Dictionary<string, List<(string Key, string Value)>> ParseRulesText(string text)
    {
        var ruleSets = new Dictionary<string, List<(string Key, string Value)>>(StringComparer.Ordinal);
        List<(string Key, string Value)>? current = null;

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            if (line.Length == 0)
            {
                continue;
            }

            // Rule set header: "%name:" or "%%name:"
            if (line[0] == '%' && line[^1] == ':' && line.IndexOf(' ') < 0)
            {
                var name = line.Substring(0, line.Length - 1);
                current = new List<(string Key, string Value)>();
                ruleSets[name] = current;
                continue;
            }

            // Rule: "descriptor: rule text;"
            var separator = line.IndexOf(": ", StringComparison.Ordinal);
            if (current == null || separator <= 0)
            {
                continue;
            }

            var key = line.Substring(0, separator);
            var value = line.Substring(separator + 2);
            if (value.Length > 0)
            {
                current.Add((key, ToUnicodeArrows(value)));
            }
        }

        return ruleSets;
    }

    private static Dictionary<string, List<(string Key, string Value)>> ParseInlineRules(JsonElement groupElement)
    {
        var ruleSets = new Dictionary<string, List<(string Key, string Value)>>(StringComparer.Ordinal);

        foreach (var property in groupElement.EnumerateObject())
        {
            // Skip metadata properties
            if (property.Name.StartsWith('_') || property.Value.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var rules = new List<(string Key, string Value)>();
            foreach (var ruleArray in property.Value.EnumerateArray())
            {
                if (ruleArray.ValueKind != JsonValueKind.Array || ruleArray.GetArrayLength() < 2)
                {
                    continue;
                }

                var key = ruleArray[0].GetString();
                var value = ruleArray[1].GetString();
                if (!string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(value))
                {
                    rules.Add((key, value));
                }
            }

            ruleSets[property.Name] = rules;
        }

        return ruleSets;
    }

    /// <summary>
    /// Converts ICU's ASCII substitution arrows to the ← and → form of the inline JSON layout.
    /// In RBNF rule text, &lt; and &gt; are always substitution tokens (never literal text).
    /// </summary>
    private static string ToUnicodeArrows(string ruleText) =>
        ruleText.Replace('<', '←').Replace('>', '→');
}
