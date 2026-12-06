namespace Rh.MessageFormat.CldrGenerator.Generators;

/// <summary>
/// The data of a locale as an optional package generates it: its class, and the code it would have with a
/// neutral class name and locale, which is equal for two locales exactly when their data is.
/// </summary>
public sealed record GeneratedLocale(string Locale, string ClassName, string Code, string Fingerprint);

/// <summary>
/// A locale whose data is the same as its nearest CLDR ancestor's (most regional variants: "en-AU" has the
/// units of "en-001", "de-AT" the relative times of "de") gets no class of its own: the package's locale table
/// points it at the ancestor's class. Lookups and the list of available locales stay the same.
/// </summary>
public static class SharedLocaleData
{
    /// <summary>The class name and locale that <see cref="GeneratedLocale.Fingerprint"/> code is generated with.</summary>
    public const string NeutralName = "Shared";

    private const string Root = "root";
    private const string Undetermined = "und";
    private const char Separator = '-';
    private const string GeneratedFileSuffix = ".g.cs";

    /// <summary>
    /// Writes the class of each locale that does not share its ancestor's data, and returns every locale with the
    /// class it uses, for the package's locale table.
    /// </summary>
    public static async Task<List<(string Locale, string ClassName)>> WriteAsync(CldrConfig config, string cldrRootDir,
        string outputDir, IReadOnlyList<GeneratedLocale> locales, CancellationToken ct)
    {
        var parents = await LocaleFallbackCodeGenerator.ReadMapAsync(cldrRootDir, config.Paths.ParentLocalesJson, ct,
            "supplemental", "parentLocales", "parentLocale");
        var byLocale = locales.ToDictionary(l => l.Locale, StringComparer.OrdinalIgnoreCase);
        var owners = new Dictionary<string, GeneratedLocale>(StringComparer.OrdinalIgnoreCase);

        var result = new List<(string Locale, string ClassName)>(locales.Count);
        var written = 0;
        foreach (var locale in locales)
        {
            var owner = FindOwner(locale, byLocale, parents, owners);
            if (ReferenceEquals(owner, locale))
            {
                await File.WriteAllTextAsync(Path.Combine(outputDir, locale.ClassName + GeneratedFileSuffix), locale.Code, ct);
                written++;
            }

            result.Add((locale.Locale, owner.ClassName));
        }

        Console.WriteLine($"  {written} classes, {locales.Count - written} locales share their CLDR parent's.");
        return result;
    }

    /// <summary>
    /// The locale whose class <paramref name="locale"/> uses: its nearest generated ancestor's owner when their
    /// data is the same, otherwise the locale itself.
    /// </summary>
    private static GeneratedLocale FindOwner(GeneratedLocale locale, IReadOnlyDictionary<string, GeneratedLocale> byLocale,
        IReadOnlyDictionary<string, string> parents, Dictionary<string, GeneratedLocale> owners)
    {
        if (owners.TryGetValue(locale.Locale, out var known))
        {
            return known;
        }

        var owner = locale;
        for (var parent = GetParent(locale.Locale, parents); parent != null; parent = GetParent(parent, parents))
        {
            if (!byLocale.TryGetValue(parent, out var ancestor))
            {
                continue;
            }

            if (string.Equals(ancestor.Fingerprint, locale.Fingerprint, StringComparison.Ordinal))
            {
                owner = FindOwner(ancestor, byLocale, parents, owners);
            }

            break;
        }

        owners[locale.Locale] = owner;
        return owner;
    }

    /// <summary>The CLDR parent: from parentLocales ("en-AU" → "en-001"), otherwise without the last subtag.</summary>
    private static string? GetParent(string locale, IReadOnlyDictionary<string, string> parents)
    {
        if (parents.TryGetValue(locale, out var parent))
        {
            return parent is Root or Undetermined ? null : parent;
        }

        var last = locale.LastIndexOf(Separator);
        return last > 0 ? locale.Substring(0, last) : null;
    }
}
