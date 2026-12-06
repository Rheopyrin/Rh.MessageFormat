namespace Rh.MessageFormat.CldrGenerator;

public class CldrConfig
{
    public string GitHubApiUrl { get; set; } = string.Empty;
    public string ArchiveUrlPattern { get; set; } = string.Empty;
    public string ExtractedFolderPattern { get; set; } = string.Empty;
    public string ArchiveFilePattern { get; set; } = string.Empty;
    public CldrPaths Paths { get; set; } = new();
    public CldrOutputFiles OutputFiles { get; set; } = new();

    public string GetArchiveUrl(string version) =>
        ArchiveUrlPattern.Replace("{version}", version);

    public string GetExtractedFolder(string version) =>
        ExtractedFolderPattern.Replace("{version}", version);

    public string GetArchiveFile(string version) =>
        ArchiveFilePattern.Replace("{version}", version);
}

public class CldrPaths
{
    public string PluralsJson { get; set; } = string.Empty;
    public string OrdinalsJson { get; set; } = string.Empty;

    /// <summary>CLDR plural ranges; optional, ranges are not generated when empty or missing.</summary>
    public string PluralRangesJson { get; set; } = string.Empty;
    public string CurrenciesFolder { get; set; } = string.Empty;
    public string CurrenciesFile { get; set; } = string.Empty;
    public string DatePatternsFolder { get; set; } = string.Empty;
    public string DatePatternsFile { get; set; } = string.Empty;
    public string DateFieldsFile { get; set; } = string.Empty;
    public string UnitsFolder { get; set; } = string.Empty;
    public string UnitsFile { get; set; } = string.Empty;
    public string ListPatternsFolder { get; set; } = string.Empty;
    public string ListPatternsFile { get; set; } = string.Empty;
    public string WeekDataJson { get; set; } = string.Empty;

    /// <summary>CLDR time data: the preferred and allowed hour formats of each region ("j" and "C" skeletons).</summary>
    public string TimeDataJson { get; set; } = string.Empty;

    /// <summary>CLDR day period rules of each language ("morning1" from 06:00 before 12:00).</summary>
    public string DayPeriodsJson { get; set; } = string.Empty;

    /// <summary>The time zone names file of a locale (GMT format, hour format).</summary>
    public string TimeZoneNamesFile { get; set; } = string.Empty;

    /// <summary>CLDR likely subtags ("en" is "en-Latn-US"): the region of a locale without one; required.</summary>
    public string LikelySubtagsJson { get; set; } = string.Empty;

    /// <summary>CLDR parent locales ("en-AU" falls back to "en-001"); required.</summary>
    public string ParentLocalesJson { get; set; } = string.Empty;
    public string RbnfFolder { get; set; } = string.Empty;
    public string NumberSystemsJson { get; set; } = string.Empty;
    public string NumbersFolder { get; set; } = string.Empty;
    public string NumbersFile { get; set; } = string.Empty;
    public string CurrencyDataJson { get; set; } = string.Empty;
}

public class CldrOutputFiles
{
    public string Plurals { get; set; } = string.Empty;
    public string Ordinals { get; set; } = string.Empty;
    public string Currencies { get; set; } = string.Empty;
    public string DatePatterns { get; set; } = string.Empty;
    public string Units { get; set; } = string.Empty;
    public string ListPatterns { get; set; } = string.Empty;
}
