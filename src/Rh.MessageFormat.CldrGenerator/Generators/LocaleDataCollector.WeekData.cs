namespace Rh.MessageFormat.CldrGenerator.Generators;

/// <summary>
/// Week data collection from supplemental data.
/// </summary>
public partial class LocaleDataCollector
{
    private async Task CollectWeekDataAsync(Dictionary<string, LocaleData> locales, CancellationToken ct)
    {
        var weekDataPath = Path.Combine(_cldrExtractedDir, _config.Paths.WeekDataJson);

        using var doc = await ReadJsonFileOptionalAsync(weekDataPath, ct);
        if (doc == null)
        {
            Console.WriteLine("Warning: weekData.json not found, week info will use defaults");
            return;
        }

        if (!doc.RootElement.TryGetProperty("supplemental", out var supplemental) ||
            !supplemental.TryGetProperty("weekData", out var weekData))
        {
            return;
        }

        // Parse minDays by region
        var minDaysByRegion = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (weekData.TryGetProperty("minDays", out var minDays))
        {
            foreach (var prop in minDays.EnumerateObject())
            {
                if (int.TryParse(prop.Value.GetString(), out var value))
                {
                    minDaysByRegion[prop.Name] = value;
                }
            }
        }

        // Parse firstDay by region
        var firstDayByRegion = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (weekData.TryGetProperty("firstDay", out var firstDay))
        {
            foreach (var prop in firstDay.EnumerateObject())
            {
                var dayValue = ParseDayOfWeek(prop.Value.GetString());
                firstDayByRegion[prop.Name] = dayValue;
            }
        }

        var likelySubtags = await ReadLikelySubtagsAsync(ct);

        // Apply week data to locales based on region: the locale's own, else its likely one ("en" is in "US")
        foreach (var (locale, data) in locales)
        {
            var region = GetRegionFromLocale(locale, likelySubtags) ?? WorldRegion;

            var weekInfo = new LocaleWeekData();

            // Get first day (default to Monday from "001")
            if (firstDayByRegion.TryGetValue(region, out var fd))
            {
                weekInfo.FirstDay = fd;
            }
            else if (firstDayByRegion.TryGetValue(WorldRegion, out fd))
            {
                weekInfo.FirstDay = fd;
            }
            else
            {
                weekInfo.FirstDay = 1; // Monday
            }

            // Get min days (default to 1 from "001")
            if (minDaysByRegion.TryGetValue(region, out var md))
            {
                weekInfo.MinDays = md;
            }
            else if (minDaysByRegion.TryGetValue(WorldRegion, out md))
            {
                weekInfo.MinDays = md;
            }
            else
            {
                weekInfo.MinDays = 1;
            }

            data.WeekInfo = weekInfo;
        }
    }

    private const string WorldRegion = "001";

    /// <summary>
    /// Reads CLDR likely subtags: "en" → "en-Latn-US", "sr-Latn" → "sr-Latn-RS".
    /// </summary>
    private async Task<Dictionary<string, string>> ReadLikelySubtagsAsync(CancellationToken ct)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using var doc = await ReadRequiredSupplementalAsync(_config.Paths.LikelySubtagsJson, ct);
        if (!doc.RootElement.TryGetProperty("supplemental", out var supplemental) ||
            !supplemental.TryGetProperty("likelySubtags", out var likely))
        {
            throw new InvalidDataException($"The CLDR likely subtags have no supplemental.likelySubtags: {_config.Paths.LikelySubtagsJson}");
        }

        foreach (var prop in likely.EnumerateObject())
        {
            var value = prop.Value.GetString();
            if (value != null)
            {
                result[prop.Name.Replace('_', '-')] = value.Replace('_', '-');
            }
        }

        return result;
    }

    private static int ParseDayOfWeek(string? day)
    {
        return day?.ToLowerInvariant() switch
        {
            "sun" => 0,
            "mon" => 1,
            "tue" => 2,
            "wed" => 3,
            "thu" => 4,
            "fri" => 5,
            "sat" => 6,
            _ => 1 // Default to Monday
        };
    }

    /// <summary>
    /// The region of a locale: its region subtag ("de-AT" → "AT", "zh-Hant-TW" → "TW"), else the region of its
    /// likely subtags ("en" → "US", "zh-Hant" → "TW").
    /// </summary>
    internal static string? GetRegionFromLocale(string locale, IReadOnlyDictionary<string, string> likelySubtags)
    {
        var subtags = locale.Replace('_', '-').Split('-');
        var region = FindRegion(subtags);
        if (region != null)
        {
            return region;
        }

        // "sr-Latn" first, then "sr"
        for (var count = subtags.Length; count >= 1; count--)
        {
            if (likelySubtags.TryGetValue(string.Join("-", subtags.Take(count)), out var likely))
            {
                region = FindRegion(likely.Split('-'));
                if (region != null)
                {
                    return region;
                }
            }
        }

        return null;
    }

    /// <summary>A region subtag: two letters or three digits after the language.</summary>
    private static string? FindRegion(string[] subtags)
    {
        for (var i = 1; i < subtags.Length; i++)
        {
            var tag = subtags[i];
            if ((tag.Length == 2 && tag.All(char.IsLetter)) || (tag.Length == 3 && tag.All(char.IsDigit)))
            {
                return tag.ToUpperInvariant();
            }
        }

        return null;
    }
}
