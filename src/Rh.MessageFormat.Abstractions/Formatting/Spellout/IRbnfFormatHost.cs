namespace Rh.MessageFormat.Formatting.Spellout;

/// <summary>
/// Locale services an RBNF rule needs from the formatter: numbers written with a decimal pattern
/// ("=#,##0=") and plural categories ("$(cardinal,one{тысяча}other{тысяч})$").
/// </summary>
public interface IRbnfFormatHost
{
    /// <summary>
    /// Formats <paramref name="value"/> with a decimal pattern such as "#,##0", "#,##0.#" or "0.0",
    /// using the locale's number symbols.
    /// </summary>
    string FormatNumber(double value, string pattern);

    /// <summary>
    /// Returns the locale's plural category of <paramref name="value"/>: cardinal ("one", "few", "other")
    /// or, when <paramref name="ordinal"/> is true, ordinal.
    /// </summary>
    string SelectPlural(double value, bool ordinal);
}
