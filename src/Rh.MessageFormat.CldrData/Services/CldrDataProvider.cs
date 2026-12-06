using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using Rh.MessageFormat.Abstractions.Interfaces;
using Rh.MessageFormat.Abstractions.Models;
using Rh.MessageFormat.Formatting.Spellout;

namespace Rh.MessageFormat.CldrData.Services;

/// <summary>
/// Provides access to CLDR locale data with lazy loading.
/// Each locale class is only JIT compiled when first accessed.
/// </summary>
public sealed partial class CldrDataProvider : ICldrDataProvider
{
    // The _locales dictionary is defined in the generated partial class (CldrDataProvider.g.cs)
    // Each locale maps to a lazy singleton - thread safety handled by Lazy<T> inside each class

    private IReadOnlyList<string>? _availableLocales;

    /// <summary>
    /// Static delegate for spellout data lookup. Set by Rh.MessageFormat.CldrData.Spellout package when loaded.
    /// </summary>
    public static Func<string, SpelloutData?>? SpelloutDataProvider { get; set; }

    /// <summary>
    /// Static delegate for relative time data lookup. Set by Rh.MessageFormat.CldrData.RelativeTime package when loaded.
    /// </summary>
    public static Func<string, string, string, RelativeTimeData?>? RelativeTimeDataProvider { get; set; }

    /// <summary>
    /// Static delegate for list pattern data lookup. Set by Rh.MessageFormat.CldrData.Lists package when loaded.
    /// </summary>
    public static Func<string, string, ListPatternData?>? ListDataProvider { get; set; }

    /// <summary>
    /// Static delegate for date range/interval data lookup. Set by Rh.MessageFormat.CldrData.DateRange package when loaded.
    /// </summary>
    public static Func<string, IntervalFormatData?>? DateRangeDataProvider { get; set; }

    /// <summary>
    /// Static delegate for unit data lookup. Set by Rh.MessageFormat.CldrData.Units package when loaded.
    /// </summary>
    public static Func<string, string, UnitData?>? UnitDataProvider { get; set; }

    private const string SpelloutAssemblyName = "Rh.MessageFormat.CldrData.Spellout";
    private const string RelativeTimeAssemblyName = "Rh.MessageFormat.CldrData.RelativeTime";
    private const string ListsAssemblyName = "Rh.MessageFormat.CldrData.Lists";
    private const string DateRangeAssemblyName = "Rh.MessageFormat.CldrData.DateRange";
    private const string UnitsAssemblyName = "Rh.MessageFormat.CldrData.Units";

    /// <summary>The relative time width when none is given.</summary>
    private const string DefaultRelativeTimeWidth = "long";

    /// <summary>The list type when none is given.</summary>
    private const string DefaultListType = "standard";

    private static int _spelloutLoadAttempted;
    private static int _relativeTimeLoadAttempted;
    private static int _listsLoadAttempted;
    private static int _dateRangeLoadAttempted;
    private static int _unitsLoadAttempted;

    /// <summary>
    /// Makes sure an optional data package has had the chance to register itself.
    /// Optional packages register through a module initializer, which the runtime runs only once
    /// the package's assembly is loaded. An application that only references the package, without
    /// touching any of its types, never loads it, so the first lookup loads it here (at most once).
    /// When the package is not deployed, the lookup keeps its default fallback behavior.
    /// </summary>
    private static void EnsureOptionalPackageLoaded(ref int attempted, string assemblyName)
    {
        // Fast path once the attempt finished: a plain read, no write to shared state
        if (Volatile.Read(ref attempted) != 0)
        {
            return;
        }

        // Concurrent first callers wait until the package has registered, so none of them
        // formats with the fallback while the load is still running
        lock (OptionalPackageLoadLock)
        {
            if (attempted != 0)
            {
                return;
            }

            try
            {
                var assembly = Assembly.Load(new AssemblyName(assemblyName));
                RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
            }
            catch (Exception)
            {
                // Package not deployed (FileNotFoundException), not loadable, dynamic loading not
                // supported (trimmed/AOT apps, where module initializers run at startup), or its
                // initializer failed: keep the fallback behavior
            }
            finally
            {
                Volatile.Write(ref attempted, 1);
            }
        }
    }

    private static readonly object OptionalPackageLoadLock = new();

    /// <inheritdoc />
    public ICldrLocaleData? GetLocaleData(string locale)
    {
        if (string.IsNullOrEmpty(locale))
        {
            return null;
        }

        return TryGetLocaleData(locale, out var data) ? data : null;
    }

    /// <inheritdoc />
    public bool TryGetLocaleData(string locale, out ICldrLocaleData? data)
    {
        if (string.IsNullOrEmpty(locale))
        {
            data = null;
            return false;
        }

        if (_locales.TryGetValue(locale, out var factory))
        {
            data = factory();
            return true;
        }

        // Then its CLDR parents: "zh-TW" is "zh-Hant-TW", then "zh-Hant"; "en_GB" is "en-GB"
        var candidates = CldrLocaleFallback.GetCandidates(locale);
        for (var i = 0; i < candidates.Count; i++)
        {
            if (_locales.TryGetValue(candidates[i], out factory))
            {
                data = factory();
                return true;
            }
        }

        data = null;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetSpelloutData(string locale, out SpelloutData? data)
    {
        if (string.IsNullOrEmpty(locale))
        {
            data = null;
            return false;
        }

        // Use the registered spellout provider if available
        var provider = SpelloutDataProvider;
        if (provider == null)
        {
            EnsureOptionalPackageLoaded(ref _spelloutLoadAttempted, SpelloutAssemblyName);
            provider = SpelloutDataProvider;
        }
        if (provider != null)
        {
            data = provider(locale);
            return data != null;
        }

        data = null;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetRelativeTimeData(string locale, string field, string width, out RelativeTimeData? data)
    {
        if (string.IsNullOrEmpty(locale) || string.IsNullOrEmpty(field))
        {
            data = null;
            return false;
        }

        // Use the registered relative time provider if available
        var provider = RelativeTimeDataProvider;
        if (provider == null)
        {
            EnsureOptionalPackageLoaded(ref _relativeTimeLoadAttempted, RelativeTimeAssemblyName);
            provider = RelativeTimeDataProvider;
        }
        if (provider != null)
        {
            data = provider(locale, field, width ?? DefaultRelativeTimeWidth);
            return data != null;
        }

        data = null;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetListData(string locale, string type, out ListPatternData? data)
    {
        if (string.IsNullOrEmpty(locale))
        {
            data = null;
            return false;
        }

        // Use the registered list provider if available
        var provider = ListDataProvider;
        if (provider == null)
        {
            EnsureOptionalPackageLoaded(ref _listsLoadAttempted, ListsAssemblyName);
            provider = ListDataProvider;
        }
        if (provider != null)
        {
            data = provider(locale, type ?? DefaultListType);
            return data != null;
        }

        data = null;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetDateRangeData(string locale, out IntervalFormatData? data)
    {
        if (string.IsNullOrEmpty(locale))
        {
            data = null;
            return false;
        }

        // Use the registered date range provider if available
        var provider = DateRangeDataProvider;
        if (provider == null)
        {
            EnsureOptionalPackageLoaded(ref _dateRangeLoadAttempted, DateRangeAssemblyName);
            provider = DateRangeDataProvider;
        }
        if (provider != null)
        {
            data = provider(locale);
            return data != null;
        }

        data = null;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetUnitData(string locale, string unitId, out UnitData? data)
    {
        if (string.IsNullOrEmpty(locale) || string.IsNullOrEmpty(unitId))
        {
            data = null;
            return false;
        }

        // Use the registered unit provider if available
        var provider = UnitDataProvider;
        if (provider == null)
        {
            EnsureOptionalPackageLoaded(ref _unitsLoadAttempted, UnitsAssemblyName);
            provider = UnitDataProvider;
        }
        if (provider != null)
        {
            data = provider(locale, unitId);
            return data != null;
        }

        data = null;
        return false;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> AvailableLocales
    {
        get
        {
            if (_availableLocales != null)
            {
                return _availableLocales;
            }

            var locales = _locales.Keys.ToList().AsReadOnly();
            Interlocked.CompareExchange(ref _availableLocales, locales, null);
            return _availableLocales;
        }
    }

    /// <inheritdoc />
    public bool TryGetNumberSystemDigits(string numberingSystem, out string digits)
    {
        if (string.IsNullOrEmpty(numberingSystem))
        {
            digits = string.Empty;
            return false;
        }

        return Generated.NumberSystems.TryGetDigits(numberingSystem, out digits!);
    }

    /// <inheritdoc />
    public bool TryGetCurrencyFractionDigits(string currencyCode, out int digits)
    {
        if (string.IsNullOrEmpty(currencyCode))
        {
            digits = 0;
            return false;
        }

        return Generated.CurrencyFractions.TryGetDigits(currencyCode, out digits);
    }

    /// <inheritdoc />
    public bool TryGetCurrencyCashRounding(string currencyCode, out int digits, out int roundingIncrement)
    {
        if (string.IsNullOrEmpty(currencyCode))
        {
            digits = 0;
            roundingIncrement = 0;
            return false;
        }

        return Generated.CurrencyFractions.TryGetCashRounding(currencyCode, out digits, out roundingIncrement);
    }
}