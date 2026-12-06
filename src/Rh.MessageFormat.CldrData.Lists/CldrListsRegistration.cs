using Rh.MessageFormat.Abstractions.Interfaces;
using Rh.MessageFormat.CldrData.Lists;

namespace Rh.MessageFormat.CldrData.Services;

/// <summary>
/// Registers the list pattern data of Rh.MessageFormat.CldrData.Lists with <see cref="CldrDataProvider"/>.
/// </summary>
public static class CldrListsRegistration
{
    /// <summary>
    /// Registers the list pattern data with <see cref="CldrDataProvider"/>, so that {l, list} uses it.
    /// The package registers itself when it is loaded; call this in Native AOT and trimmed apps, where the
    /// package is removed and never loaded unless the app refers to it:
    /// <code>
    /// var options = new MessageFormatterOptions { CldrDataProvider = new CldrDataProvider().UseLists() };
    /// </code>
    /// </summary>
    /// <returns>The same provider, to chain other registrations.</returns>
    public static TProvider UseLists<TProvider>(this TProvider provider)
        where TProvider : ICldrDataProvider
    {
        ListPatternDataProvider.Initialize();
        return provider;
    }
}
