using System.Text.Json;

namespace Rh.MessageFormat.CldrGenerator.Generators;

/// <summary>
/// Gregorian calendar data for ICU date formatting: names, raw ICU patterns, availableFormats,
/// append items, field names, hour cycle, day period rules and the GMT format.
/// </summary>
public partial class LocaleDataCollector
{
    private static readonly string[] NameWidths = { "abbreviated", "wide", "narrow" };
    private static readonly string[] DayWidths = { "abbreviated", "wide", "narrow", "short" };
    private static readonly string[] Contexts = { "format", "stand-alone" };
    private static readonly string[] StyleNames = { "full", "long", "medium", "short" };
    private static readonly string[] DayKeys = { "sun", "mon", "tue", "wed", "thu", "fri", "sat" };

    /// <summary>CLDR day period names in the order of <c>DayPeriod</c>.</summary>
    private static readonly string[] DayPeriodKeys =
    {
        "midnight", "am", "noon", "pm", "morning1", "morning2", "afternoon1", "afternoon2",
        "evening1", "evening2", "night1", "night2"
    };

    /// <summary>CLDR append item names by ICU field number; null where CLDR has none.</summary>
    private static readonly string?[] AppendItemKeys =
    {
        "Era", "Year", "Quarter", "Month", "Week", null, "Day-Of-Week", null, null, "Day", null,
        "Hour", "Minute", "Second", null, "Timezone"
    };

    /// <summary>CLDR date field names by ICU field number; null where CLDR has none.</summary>
    private static readonly string?[] FieldNameKeys =
    {
        "era", "year", "quarter", "month", "week", "weekOfMonth", "weekday", "dayOfYear", "weekdayOfMonth",
        "day", "dayperiod", "hour", "minute", "second", null, "zone"
    };

    private const string AltSuffix = "-alt-";
    private const string CountSuffix = "-count-";
    private const string CountOther = "-count-other";

    private async Task CollectCalendarDataAsync(Dictionary<string, LocaleData> locales, CancellationToken ct)
    {
        var timeData = await ReadTimeDataAsync(ct);
        var dayPeriodRules = await ReadDayPeriodRulesAsync(ct);
        var likelySubtags = await ReadLikelySubtagsAsync(ct);
        var mainPath = Path.Combine(_cldrExtractedDir, _config.Paths.DatePatternsFolder);

        foreach (var localeDir in GetSupportedLocaleDirectories(mainPath))
        {
            var localeName = Path.GetFileName(localeDir);
            var normalizedLocale = LocaleFilter.Normalize(localeName);

            using var doc = await ReadJsonFileOptionalAsync(Path.Combine(localeDir, _config.Paths.DatePatternsFile), ct);
            if (doc == null || !TryGetLocaleRoot(doc, out var localeRoot) ||
                !localeRoot.TryGetProperty("dates", out var dates) ||
                !dates.TryGetProperty("calendars", out var calendars) ||
                !calendars.TryGetProperty("gregorian", out var gregorian))
            {
                continue;
            }

            var calendar = new LocaleCalendarData
            {
                Months = ReadNameTable(gregorian, "months", NameWidths, 12, index => (index + 1).ToString()),
                Days = ReadNameTable(gregorian, "days", DayWidths, 7, index => DayKeys[index]),
                Quarters = ReadNameTable(gregorian, "quarters", NameWidths, 4, index => (index + 1).ToString()),
                DayPeriods = ReadDayPeriods(gregorian),
                Eras = ReadEras(gregorian),
                DateFormats = ReadStyles(gregorian, "dateFormats"),
                TimeFormats = ReadStyles(gregorian, "timeFormats"),
                DateTimeFormats = ReadStyles(gregorian, "dateTimeFormats")
            };

            if (gregorian.TryGetProperty("dateTimeFormats", out var dateTimeFormats))
            {
                ReadAvailableFormats(dateTimeFormats, calendar.AvailableFormats);
                calendar.AppendItems = ReadAppendItems(dateTimeFormats);
            }

            calendar.FieldNames = await ReadFieldNamesAsync(localeDir, ct);
            await ReadTimeZoneFormatsAsync(localeDir, calendar, ct);

            var language = normalizedLocale.Split('-')[0];
            var region = GetRegionFromLocale(normalizedLocale, likelySubtags) ?? WorldRegion;
            if (timeData.TryGetValue(language + "_" + region, out var hours) ||
                timeData.TryGetValue(region, out hours) ||
                timeData.TryGetValue(WorldRegion, out hours))
            {
                calendar.PreferredHour = hours.Preferred;
                calendar.AllowedHours = hours.Allowed;
            }

            if (dayPeriodRules.TryGetValue(normalizedLocale.Replace('-', '_'), out var rules) ||
                dayPeriodRules.TryGetValue(language, out rules) ||
                dayPeriodRules.TryGetValue("root", out rules))
            {
                calendar.DayPeriodRules = rules;
            }

            GetOrCreateLocaleData(locales, normalizedLocale).Calendar = calendar;
        }
    }

    private static bool TryGetLocaleRoot(JsonDocument doc, out JsonElement localeRoot)
    {
        if (doc.RootElement.TryGetProperty("main", out var main))
        {
            foreach (var property in main.EnumerateObject())
            {
                localeRoot = property.Value;
                return true;
            }
        }

        localeRoot = default;
        return false;
    }

    /// <summary>Names by context and width: format widths first, then the same stand-alone.</summary>
    private static string[]?[] ReadNameTable(JsonElement gregorian, string field, string[] widths, int count, Func<int, string> key)
    {
        var table = new string[]?[Contexts.Length * widths.Length];
        if (!gregorian.TryGetProperty(field, out var element))
        {
            return table;
        }

        for (var c = 0; c < Contexts.Length; c++)
        {
            if (!element.TryGetProperty(Contexts[c], out var context))
            {
                continue;
            }

            for (var w = 0; w < widths.Length; w++)
            {
                if (!context.TryGetProperty(widths[w], out var names))
                {
                    continue;
                }

                var row = new string[count];
                var complete = true;
                for (var i = 0; i < count; i++)
                {
                    var name = GetStringProperty(names, key(i));
                    if (string.IsNullOrEmpty(name))
                    {
                        complete = false;
                        break;
                    }

                    row[i] = name;
                }

                table[c * widths.Length + w] = complete ? row : null;
            }
        }

        return table;
    }

    /// <summary>Format day period names by width, in the order of <c>DayPeriod</c>; null where the locale has none.</summary>
    private static string[]?[] ReadDayPeriods(JsonElement gregorian)
    {
        var table = new string[]?[NameWidths.Length];
        if (!gregorian.TryGetProperty("dayPeriods", out var dayPeriods) ||
            !dayPeriods.TryGetProperty("format", out var format))
        {
            return table;
        }

        for (var w = 0; w < NameWidths.Length; w++)
        {
            if (!format.TryGetProperty(NameWidths[w], out var names))
            {
                continue;
            }

            var row = new string[DayPeriodKeys.Length];
            for (var i = 0; i < DayPeriodKeys.Length; i++)
            {
                row[i] = GetStringProperty(names, DayPeriodKeys[i])!;
            }

            table[w] = row;
        }

        return table;
    }

    /// <summary>Era names, BC then AD, by width.</summary>
    private static string[]?[] ReadEras(JsonElement gregorian)
    {
        var keys = new[] { "eraAbbr", "eraNames", "eraNarrow" };
        var table = new string[]?[keys.Length];
        if (!gregorian.TryGetProperty("eras", out var eras))
        {
            return table;
        }

        for (var w = 0; w < keys.Length; w++)
        {
            if (eras.TryGetProperty(keys[w], out var names) &&
                GetStringProperty(names, "0") is { } bc && GetStringProperty(names, "1") is { } ad)
            {
                table[w] = new[] { bc, ad };
            }
        }

        return table;
    }

    /// <summary>The full, long, medium and short patterns of a style group, as ICU patterns.</summary>
    private static string[] ReadStyles(JsonElement gregorian, string group)
    {
        var styles = new string[StyleNames.Length];
        if (!gregorian.TryGetProperty(group, out var element))
        {
            return styles;
        }

        for (var i = 0; i < StyleNames.Length; i++)
        {
            styles[i] = element.TryGetProperty(StyleNames[i], out var style) ? GetPatternValue(style) ?? string.Empty : string.Empty;
        }

        return styles;
    }

    /// <summary>
    /// The availableFormats patterns by skeleton. Alternative patterns ("-alt-ascii") are skipped; of the plural
    /// forms of a skeleton ("MMMMW-count-one") the "other" one is kept.
    /// </summary>
    private static void ReadAvailableFormats(JsonElement dateTimeFormats, Dictionary<string, string> result)
    {
        if (!dateTimeFormats.TryGetProperty("availableFormats", out var available))
        {
            return;
        }

        foreach (var property in available.EnumerateObject())
        {
            var skeleton = property.Name;
            if (skeleton.Contains(AltSuffix, StringComparison.Ordinal))
            {
                continue;
            }

            if (skeleton.Contains(CountSuffix, StringComparison.Ordinal))
            {
                if (!skeleton.EndsWith(CountOther, StringComparison.Ordinal))
                {
                    continue;
                }

                skeleton = skeleton.Substring(0, skeleton.Length - CountOther.Length);
            }

            var pattern = property.Value.GetString();
            if (!string.IsNullOrEmpty(pattern))
            {
                result[skeleton] = pattern;
            }
        }
    }

    private static string?[] ReadAppendItems(JsonElement dateTimeFormats)
    {
        var items = new string?[AppendItemKeys.Length];
        if (!dateTimeFormats.TryGetProperty("appendItems", out var appendItems))
        {
            return items;
        }

        for (var i = 0; i < AppendItemKeys.Length; i++)
        {
            if (AppendItemKeys[i] is { } key)
            {
                items[i] = GetStringProperty(appendItems, key);
            }
        }

        return items;
    }

    private async Task<string?[]> ReadFieldNamesAsync(string localeDir, CancellationToken ct)
    {
        var names = new string?[FieldNameKeys.Length];
        using var doc = await ReadJsonFileOptionalAsync(Path.Combine(localeDir, _config.Paths.DateFieldsFile), ct);
        if (doc == null || !TryGetLocaleRoot(doc, out var localeRoot) ||
            !localeRoot.TryGetProperty("dates", out var dates) ||
            !dates.TryGetProperty("fields", out var fields))
        {
            return names;
        }

        for (var i = 0; i < FieldNameKeys.Length; i++)
        {
            if (FieldNameKeys[i] is { } key && fields.TryGetProperty(key, out var field))
            {
                names[i] = GetStringProperty(field, "displayName");
            }
        }

        return names;
    }

    private async Task ReadTimeZoneFormatsAsync(string localeDir, LocaleCalendarData calendar, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(_config.Paths.TimeZoneNamesFile))
        {
            return;
        }

        using var doc = await ReadJsonFileOptionalAsync(Path.Combine(localeDir, _config.Paths.TimeZoneNamesFile), ct);
        if (doc == null || !TryGetLocaleRoot(doc, out var localeRoot) ||
            !localeRoot.TryGetProperty("dates", out var dates) ||
            !dates.TryGetProperty("timeZoneNames", out var names))
        {
            return;
        }

        calendar.GmtFormat = GetStringProperty(names, "gmtFormat") ?? calendar.GmtFormat;
        calendar.GmtZeroFormat = GetStringProperty(names, "gmtZeroFormat") ?? calendar.GmtZeroFormat;
        calendar.HourFormat = GetStringProperty(names, "hourFormat") ?? calendar.HourFormat;
    }

    /// <summary>The preferred and allowed hour formats by region ("US" → h, [h, hb, H, hB]).</summary>
    private async Task<Dictionary<string, (string Preferred, string[] Allowed)>> ReadTimeDataAsync(CancellationToken ct)
    {
        var result = new Dictionary<string, (string, string[])>(StringComparer.OrdinalIgnoreCase);
        using var doc = await ReadRequiredSupplementalAsync(_config.Paths.TimeDataJson, ct);
        if (!doc.RootElement.TryGetProperty("supplemental", out var supplemental) ||
            !supplemental.TryGetProperty("timeData", out var timeData))
        {
            throw new InvalidDataException($"The CLDR time data has no supplemental.timeData: {_config.Paths.TimeDataJson}");
        }

        foreach (var region in timeData.EnumerateObject())
        {
            var preferred = GetStringProperty(region.Value, "_preferred");
            var allowed = GetStringProperty(region.Value, "_allowed");
            if (!string.IsNullOrEmpty(preferred))
            {
                result[region.Name] = (preferred, (allowed ?? preferred).Split(' ', StringSplitOptions.RemoveEmptyEntries));
            }
        }

        return result;
    }

    /// <summary>The day period rules by language, in minutes of the day.</summary>
    private async Task<Dictionary<string, List<LocaleDayPeriodRule>>> ReadDayPeriodRulesAsync(CancellationToken ct)
    {
        var result = new Dictionary<string, List<LocaleDayPeriodRule>>(StringComparer.OrdinalIgnoreCase);
        using var doc = await ReadRequiredSupplementalAsync(_config.Paths.DayPeriodsJson, ct);
        if (!doc.RootElement.TryGetProperty("supplemental", out var supplemental) ||
            !supplemental.TryGetProperty("dayPeriodRuleSet", out var ruleSets))
        {
            throw new InvalidDataException($"The CLDR day periods have no supplemental.dayPeriodRuleSet: {_config.Paths.DayPeriodsJson}");
        }

        foreach (var language in ruleSets.EnumerateObject())
        {
            var rules = new List<LocaleDayPeriodRule>();
            foreach (var rule in language.Value.EnumerateObject())
            {
                var period = Array.IndexOf(DayPeriodKeys, rule.Name);
                if (period < 0)
                {
                    continue;
                }

                if (GetStringProperty(rule.Value, "_at") is { } at)
                {
                    var minute = ParseMinutes(at);
                    rules.Add(new LocaleDayPeriodRule { Period = period, From = minute, Before = minute });
                }
                else if (GetStringProperty(rule.Value, "_from") is { } from && GetStringProperty(rule.Value, "_before") is { } before)
                {
                    rules.Add(new LocaleDayPeriodRule { Period = period, From = ParseMinutes(from), Before = ParseMinutes(before) });
                }
            }

            result[language.Name] = rules;
        }

        return result;
    }

    /// <summary>Reads a supplemental file the generated data cannot do without; a missing one stops the generator.</summary>
    private async Task<JsonDocument> ReadRequiredSupplementalAsync(string relativePath, CancellationToken ct)
    {
        var file = Path.Combine(_cldrExtractedDir, relativePath);
        if (string.IsNullOrEmpty(relativePath) || !File.Exists(file))
        {
            throw new FileNotFoundException($"A required CLDR file was not found: {relativePath}", file);
        }

        return await ReadJsonFileAsync(file, ct);
    }

    /// <summary>"06:00" → 360; "24:00" → 1440.</summary>
    private static int ParseMinutes(string time)
    {
        var colon = time.IndexOf(':');
        return int.Parse(time.Substring(0, colon)) * 60 + int.Parse(time.Substring(colon + 1));
    }
}
