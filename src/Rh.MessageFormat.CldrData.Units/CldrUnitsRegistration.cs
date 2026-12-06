using Rh.MessageFormat.Abstractions.Interfaces;
using Rh.MessageFormat.CldrData.Units;

namespace Rh.MessageFormat.CldrData.Services;

/// <summary>
/// Registers the unit data of Rh.MessageFormat.CldrData.Units with <see cref="CldrDataProvider"/>.
/// </summary>
public static class CldrUnitsRegistration
{
    /// <summary>
    /// Registers the unit data with <see cref="CldrDataProvider"/>, so that {n, number, ::unit/kilometer} uses it.
    /// The package registers itself when it is loaded; call this in Native AOT and trimmed apps, where the
    /// package is removed and never loaded unless the app refers to it:
    /// <code>
    /// var options = new MessageFormatterOptions { CldrDataProvider = new CldrDataProvider().UseUnits() };
    /// </code>
    /// </summary>
    /// <returns>The same provider, to chain other registrations.</returns>
    public static TProvider UseUnits<TProvider>(this TProvider provider)
        where TProvider : ICldrDataProvider
    {
        UnitDataProvider.Initialize();
        return provider;
    }
}
