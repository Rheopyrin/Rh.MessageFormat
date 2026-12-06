namespace Rh.MessageFormat.CldrGenerator.Generators;

/// <summary>
/// Plural and ordinal rule collection.
/// </summary>
public partial class LocaleDataCollector
{
    private async Task<Dictionary<string, Dictionary<string, string>>> CollectPluralRulesAsync(CancellationToken ct)
    {
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        var pluralsPath = Path.Combine(_cldrExtractedDir, _config.Paths.PluralsJson);

        using var doc = await ReadJsonFileAsync(pluralsPath, ct);

        if (doc.RootElement.TryGetProperty("supplemental", out var supplemental) &&
            supplemental.TryGetProperty("plurals-type-cardinal", out var cardinalRules))
        {
            foreach (var localeProperty in cardinalRules.EnumerateObject())
            {
                if (!LocaleFilter.IsSupported(localeProperty.Name))
                {
                    continue;
                }

                var normalizedLocale = LocaleFilter.Normalize(localeProperty.Name);
                var rules = new Dictionary<string, string>();

                foreach (var ruleProperty in localeProperty.Value.EnumerateObject())
                {
                    // "pluralRule-count-one" -> "one"
                    var count = ruleProperty.Name.Replace("pluralRule-count-", "");
                    rules[count] = ruleProperty.Value.GetString() ?? "";
                }

                result[normalizedLocale] = rules;
            }
        }

        return result;
    }

    /// <summary>
    /// Collects the CLDR plural ranges of each language: the plural category of a range from the
    /// categories of its start and end, keyed "start:end" (en: "one:other" -> "other").
    /// </summary>
    private async Task<Dictionary<string, Dictionary<string, string>>> CollectPluralRangesAsync(CancellationToken ct)
    {
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(_config.Paths.PluralRangesJson))
        {
            return result;
        }

        var rangesPath = Path.Combine(_cldrExtractedDir, _config.Paths.PluralRangesJson);
        if (!File.Exists(rangesPath))
        {
            return result;
        }

        using var doc = await ReadJsonFileAsync(rangesPath, ct);

        if (doc.RootElement.TryGetProperty("supplemental", out var supplemental) &&
            supplemental.TryGetProperty("plurals", out var plurals))
        {
            foreach (var localeProperty in plurals.EnumerateObject())
            {
                if (!LocaleFilter.IsSupported(localeProperty.Name))
                {
                    continue;
                }

                var ranges = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var rangeProperty in localeProperty.Value.EnumerateObject())
                {
                    // "pluralRange-start-one-end-other" -> "one:other"
                    var name = rangeProperty.Name;
                    const string startMarker = "pluralRange-start-";
                    const string endMarker = "-end-";
                    var endIndex = name.IndexOf(endMarker, StringComparison.Ordinal);
                    if (!name.StartsWith(startMarker, StringComparison.Ordinal) || endIndex < 0)
                    {
                        continue;
                    }

                    var start = name.Substring(startMarker.Length, endIndex - startMarker.Length);
                    var end = name.Substring(endIndex + endMarker.Length);
                    ranges[$"{start}:{end}"] = rangeProperty.Value.GetString() ?? "";
                }

                result[LocaleFilter.Normalize(localeProperty.Name)] = ranges;
            }
        }

        return result;
    }

    private async Task<Dictionary<string, Dictionary<string, string>>> CollectOrdinalRulesAsync(CancellationToken ct)
    {
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        var ordinalsPath = Path.Combine(_cldrExtractedDir, _config.Paths.OrdinalsJson);

        using var doc = await ReadJsonFileAsync(ordinalsPath, ct);

        if (doc.RootElement.TryGetProperty("supplemental", out var supplemental) &&
            supplemental.TryGetProperty("plurals-type-ordinal", out var ordinalRules))
        {
            foreach (var localeProperty in ordinalRules.EnumerateObject())
            {
                if (!LocaleFilter.IsSupported(localeProperty.Name))
                {
                    continue;
                }

                var normalizedLocale = LocaleFilter.Normalize(localeProperty.Name);
                var rules = new Dictionary<string, string>();

                foreach (var ruleProperty in localeProperty.Value.EnumerateObject())
                {
                    var count = ruleProperty.Name.Replace("pluralRule-count-", "");
                    rules[count] = ruleProperty.Value.GetString() ?? "";
                }

                result[normalizedLocale] = rules;
            }
        }

        return result;
    }
}
