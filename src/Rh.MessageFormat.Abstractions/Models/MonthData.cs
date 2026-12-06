namespace Rh.MessageFormat.Abstractions.Models;

/// <summary>
/// Contains CLDR month names (Gregorian calendar) for a locale.
/// Arrays are 0-indexed: [0] = January ... [11] = December.
/// </summary>
public readonly struct MonthData
{
    /// <summary>
    /// Abbreviated month names in format context (ICU pattern "MMM"), e.g. "июн." in Russian.
    /// </summary>
    public readonly string[]? FormatAbbreviated;

    /// <summary>
    /// Wide month names in format context (ICU pattern "MMMM"), e.g. "июня" in Russian.
    /// </summary>
    public readonly string[]? FormatWide;

    /// <summary>
    /// Abbreviated month names in stand-alone context (ICU pattern "LLL"), e.g. "июнь" in Russian.
    /// </summary>
    public readonly string[]? StandAloneAbbreviated;

    /// <summary>
    /// Wide month names in stand-alone context (ICU pattern "LLLL"), e.g. "июнь" in Russian.
    /// </summary>
    public readonly string[]? StandAloneWide;

    /// <summary>
    /// Creates a new MonthData instance.
    /// </summary>
    public MonthData(string[]? formatAbbreviated, string[]? formatWide, string[]? standAloneAbbreviated, string[]? standAloneWide)
    {
        FormatAbbreviated = formatAbbreviated;
        FormatWide = formatWide;
        StandAloneAbbreviated = standAloneAbbreviated;
        StandAloneWide = standAloneWide;
    }

    /// <summary>
    /// Indicates whether this data has any month names.
    /// </summary>
    public bool HasData => FormatAbbreviated != null || FormatWide != null || StandAloneAbbreviated != null || StandAloneWide != null;

    /// <summary>
    /// Gets a month name.
    /// </summary>
    /// <param name="month">The month (1-12).</param>
    /// <param name="wide">True for wide names, false for abbreviated names.</param>
    /// <param name="standAlone">True for stand-alone context, false for format context.</param>
    /// <returns>The month name, or null when not available.</returns>
    public string? GetMonth(int month, bool wide, bool standAlone)
    {
        if (month < 1 || month > 12)
        {
            return null;
        }

        var names = (wide, standAlone) switch
        {
            (true, true) => StandAloneWide,
            (true, false) => FormatWide,
            (false, true) => StandAloneAbbreviated,
            _ => FormatAbbreviated
        };

        return names is { Length: 12 } ? names[month - 1] : null;
    }
}
