using System.Text.Json;
using System.Text.RegularExpressions;

namespace Rh.MessageFormat.CldrGenerator.Generators;

/// <summary>
/// Ordinal suffix collection from RBNF data.
/// </summary>
public partial class LocaleDataCollector
{
    // Pattern to extract ordinal suffixes from RBNF format: $(ordinal,one{st}two{nd}few{rd}other{th})$
    private static readonly Regex OrdinalSuffixPattern = new(
        @"\$\(ordinal,([^)]+)\)\$",
        RegexOptions.Compiled);

    // Pattern to extract individual category-suffix pairs: one{st}
    private static readonly Regex CategorySuffixPattern = new(
        @"(\w+)\{([^}]*)\}",
        RegexOptions.Compiled);

    /// <summary>
    /// Collects ordinal suffixes from RBNF JSON files.
    /// </summary>
    public async Task CollectOrdinalSuffixesAsync(Dictionary<string, LocaleData> locales, CancellationToken ct = default)
    {
        var rbnfPath = Path.Combine(_cldrExtractedDir, _config.Paths.RbnfFolder);

        if (!Directory.Exists(rbnfPath))
        {
            Console.WriteLine($"RBNF folder not found: {rbnfPath}");
            return;
        }

        foreach (var jsonFile in Directory.GetFiles(rbnfPath, "*.json"))
        {
            var fileName = Path.GetFileNameWithoutExtension(jsonFile);

            // Skip files with suffixes (like language-Script)
            if (fileName.Contains('-'))
            {
                continue;
            }

            var normalizedLocale = LocaleFilter.Normalize(fileName);

            try
            {
                var suffixes = await ExtractOrdinalSuffixesFromJsonAsync(jsonFile, ct);

                if (suffixes != null && suffixes.Count > 0)
                {
                    // Apply to base locale
                    if (locales.TryGetValue(normalizedLocale, out var localeData))
                    {
                        localeData.OrdinalSuffixes = suffixes;
                    }

                    // Also apply to regional variants that inherit from this locale
                    foreach (var (locale, data) in locales)
                    {
                        if (locale.StartsWith(normalizedLocale + "_", StringComparison.OrdinalIgnoreCase) ||
                            locale.StartsWith(normalizedLocale + "-", StringComparison.OrdinalIgnoreCase))
                        {
                            data.OrdinalSuffixes ??= suffixes;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Warning: Failed to process RBNF file {jsonFile}: {ex.Message}");
            }
        }
    }

    private static async Task<Dictionary<string, string>?> ExtractOrdinalSuffixesFromJsonAsync(string jsonPath, CancellationToken ct)
    {
        // rbnf.rbnf.OrdinalRules, inline (CLDR 48 and earlier) or in an external rules file (CLDR 49+)
        var ruleSets = await RbnfRulesReader.ReadAsync(jsonPath, "OrdinalRules", ct);

        // Look for %digits-ordinal rule (the default ordinal formatter)
        if (ruleSets == null || !ruleSets.TryGetValue("%digits-ordinal", out var digitsOrdinal))
        {
            return null;
        }

        // Rule text such as "=#,##0=$(ordinal,one{st}two{nd}few{rd}other{th})$;"
        foreach (var (_, ruleText) in digitsOrdinal)
        {
            var suffixes = ParseOrdinalSuffixes(ruleText);
            if (suffixes != null && suffixes.Count > 0)
            {
                return suffixes;
            }
        }

        return null;
    }

    private static Dictionary<string, string>? ParseOrdinalSuffixes(string ruleText)
    {
        // Match: $(ordinal,one{st}two{nd}few{rd}other{th})$
        var match = OrdinalSuffixPattern.Match(ruleText);
        if (!match.Success)
        {
            return null;
        }

        var content = match.Groups[1].Value;
        var suffixes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Match individual category-suffix pairs: one{st}
        var categoryMatches = CategorySuffixPattern.Matches(content);
        foreach (Match categoryMatch in categoryMatches)
        {
            var category = categoryMatch.Groups[1].Value.ToLowerInvariant();
            var suffix = categoryMatch.Groups[2].Value;
            suffixes[category] = suffix;
        }

        return suffixes.Count > 0 ? suffixes : null;
    }
}
