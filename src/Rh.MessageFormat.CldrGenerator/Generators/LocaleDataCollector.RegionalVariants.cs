using System.Text.Json;
namespace Rh.MessageFormat.CldrGenerator.Generators;

/// <summary>
/// Regional variant handling and locale comparison.
/// </summary>
public partial class LocaleDataCollector
{
    /// <summary>
    /// Creates locale data entries for regional variants (e.g., en-US, en-GB)
    /// and determines whether they can reuse the base locale's class.
    /// Also ensures all regional variants inherit plural/ordinal rules from their base language.
    /// </summary>
    private void CreateRegionalVariantEntries(Dictionary<string, LocaleData> locales)
    {
        // First, handle explicitly requested regional variants (when user filter is active)
        var explicitRegionalVariants = LocaleFilter.GetRegionalVariantBases();
        foreach (var (regionalLocale, baseLocale) in explicitRegionalVariants)
        {
            if (!locales.ContainsKey(regionalLocale) && locales.TryGetValue(baseLocale, out _))
            {
                // No CLDR folder for this regional variant - use base class
                locales[regionalLocale] = new LocaleData
                {
                    Locale = regionalLocale,
                    UseClassFrom = baseLocale
                };
                Console.WriteLine($"  {regionalLocale}: no CLDR data, reusing class from '{baseLocale}'");
            }
        }

        // Then, inherit plural/ordinal rules for ALL regional variants in the collection
        // CLDR stores plural rules at the base language level (e.g., "en"), not regional variants (e.g., "en-GB")
        var regionalLocales = locales
            .Where(kvp => kvp.Key.Contains('-') && kvp.Value.UseClassFrom == null)
            .ToList();

        Console.WriteLine($"Inheriting plural rules for {regionalLocales.Count} regional variants...");

        foreach (var (locale, data) in regionalLocales)
        {
            var dashIndex = locale.IndexOf('-');
            var baseLocale = locale.Substring(0, dashIndex);

            if (!locales.TryGetValue(baseLocale, out var baseData))
            {
                continue;
            }

            // Inherit plural/ordinal rules from base if not set
            if (data.PluralRules.Count == 0 && baseData.PluralRules.Count > 0)
            {
                data.PluralRules = baseData.PluralRules;
            }
            if (data.OrdinalRules.Count == 0 && baseData.OrdinalRules.Count > 0)
            {
                data.OrdinalRules = baseData.OrdinalRules;
            }
            if (data.PluralRanges.Count == 0 && baseData.PluralRanges.Count > 0)
            {
                data.PluralRanges = baseData.PluralRanges;
            }

            // Compare with base - if identical, use base class
            if (IsDataIdentical(data, baseData))
            {
                data.UseClassFrom = baseLocale;
                Console.WriteLine($"  {locale}: identical to '{baseLocale}', reusing class");
            }
        }
    }

    /// <summary>
    /// Compares two LocaleData instances: a regional variant reuses the base class only when every piece of its
    /// data is the same (fr-CD writes the Congolese franc as "FC", ru-BY has its own week data).
    /// </summary>
    internal static bool IsDataIdentical(LocaleData a, LocaleData b)
    {
        return Serialize(a) == Serialize(b);
    }

    private static string Serialize(LocaleData data)
    {
        var node = JsonSerializer.SerializeToNode(data)!.AsObject();
        node.Remove(nameof(LocaleData.Locale));
        node.Remove(nameof(LocaleData.UseClassFrom));
        return node.ToJsonString();
    }
}
