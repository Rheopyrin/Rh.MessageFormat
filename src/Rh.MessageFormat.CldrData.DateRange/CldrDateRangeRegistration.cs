using Rh.MessageFormat.Abstractions.Interfaces;
using Rh.MessageFormat.CldrData.DateRange;

namespace Rh.MessageFormat.CldrData.Services;

/// <summary>
/// Registers the date interval data of Rh.MessageFormat.CldrData.DateRange with <see cref="CldrDataProvider"/>.
/// </summary>
public static class CldrDateRangeRegistration
{
    /// <summary>
    /// Registers the date interval data with <see cref="CldrDataProvider"/>, so that {a, dateRange, b} uses it.
    /// The package registers itself when it is loaded; call this in Native AOT and trimmed apps, where the
    /// package is removed and never loaded unless the app refers to it:
    /// <code>
    /// var options = new MessageFormatterOptions { CldrDataProvider = new CldrDataProvider().UseDateRange() };
    /// </code>
    /// </summary>
    /// <returns>The same provider, to chain other registrations.</returns>
    public static TProvider UseDateRange<TProvider>(this TProvider provider)
        where TProvider : ICldrDataProvider
    {
        DateRangeDataProvider.Initialize();
        return provider;
    }
}
