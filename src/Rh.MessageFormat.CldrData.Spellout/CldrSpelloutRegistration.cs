using Rh.MessageFormat.Abstractions.Interfaces;
using Rh.MessageFormat.CldrData.Spellout;

namespace Rh.MessageFormat.CldrData.Services;

/// <summary>
/// Registers the spellout (number-to-words) data of Rh.MessageFormat.CldrData.Spellout with <see cref="CldrDataProvider"/>.
/// </summary>
public static class CldrSpelloutRegistration
{
    /// <summary>
    /// Registers the spellout (number-to-words) data with <see cref="CldrDataProvider"/>, so that {n, spellout} uses it.
    /// The package registers itself when it is loaded; call this in Native AOT and trimmed apps, where the
    /// package is removed and never loaded unless the app refers to it:
    /// <code>
    /// var options = new MessageFormatterOptions { CldrDataProvider = new CldrDataProvider().UseSpellout() };
    /// </code>
    /// </summary>
    /// <returns>The same provider, to chain other registrations.</returns>
    public static TProvider UseSpellout<TProvider>(this TProvider provider)
        where TProvider : ICldrDataProvider
    {
        SpelloutDataProvider.Initialize();
        return provider;
    }
}
