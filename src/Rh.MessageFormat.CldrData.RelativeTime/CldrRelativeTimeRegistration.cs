using Rh.MessageFormat.Abstractions.Interfaces;
using Rh.MessageFormat.CldrData.RelativeTime;

namespace Rh.MessageFormat.CldrData.Services;

/// <summary>
/// Registers the relative time data of Rh.MessageFormat.CldrData.RelativeTime with <see cref="CldrDataProvider"/>.
/// </summary>
public static class CldrRelativeTimeRegistration
{
    /// <summary>
    /// Registers the relative time data with <see cref="CldrDataProvider"/>, so that {n, relativeTime, day} uses it.
    /// The package registers itself when it is loaded; call this in Native AOT and trimmed apps, where the
    /// package is removed and never loaded unless the app refers to it:
    /// <code>
    /// var options = new MessageFormatterOptions { CldrDataProvider = new CldrDataProvider().UseRelativeTime() };
    /// </code>
    /// </summary>
    /// <returns>The same provider, to chain other registrations.</returns>
    public static TProvider UseRelativeTime<TProvider>(this TProvider provider)
        where TProvider : ICldrDataProvider
    {
        RelativeTimeDataProvider.Initialize();
        return provider;
    }
}
