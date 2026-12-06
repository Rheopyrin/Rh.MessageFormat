using System;
using System.Collections.Generic;

namespace Rh.MessageFormat.Abstractions.Models;

/// <summary>
/// Contains localized unit display data.
/// </summary>
public readonly struct UnitData
{
    private const char KeySeparator = ':';
    private const string OtherCount = "other";

    private static readonly string[] Widths = { "long", "short", "narrow" };
    private static readonly string[] Counts = { "zero", "one", "two", "few", "many", OtherCount, "per", "compound" };

    // "long:one" and the other keys of the widths and counts, built once
    private static readonly string[] Keys = BuildKeys();

    /// <summary>
    /// The unit identifier in CLDR format (e.g., "length-meter", "duration-hour").
    /// </summary>
    public readonly string Id;

    /// <summary>
    /// Display names by width and count.
    /// Key format: "width:count" (e.g., "long:one", "long:other", "short:one", "narrow:other").
    /// </summary>
    public readonly IReadOnlyDictionary<string, string>? DisplayNames;

    /// <summary>
    /// Creates a new UnitData instance.
    /// </summary>
    public UnitData(string id, IReadOnlyDictionary<string, string>? displayNames = null)
    {
        Id = id;
        DisplayNames = displayNames;
    }

    /// <summary>
    /// Tries to get a display name for the specified width and plural count.
    /// </summary>
    /// <param name="width">The width: "long", "short", or "narrow".</param>
    /// <param name="count">The plural category: "one", "other", "few", "many", etc.</param>
    /// <param name="displayName">The display name if found.</param>
    /// <returns>True if found, false otherwise.</returns>
    public bool TryGetDisplayName(string width, string count, out string displayName)
    {
        if (DisplayNames == null)
        {
            displayName = string.Empty;
            return false;
        }

        if (DisplayNames.TryGetValue(GetKey(width, count), out var name))
        {
            displayName = name;
            return true;
        }

        // Fallback to "other" if specific count not found
        if (count != OtherCount)
        {
            if (DisplayNames.TryGetValue(GetKey(width, OtherCount), out name))
            {
                displayName = name;
                return true;
            }
        }

        displayName = string.Empty;
        return false;
    }

    /// <summary>
    /// The key of <see cref="DisplayNames"/> for a width and a plural category or "per" ("long:one"), without
    /// building a string for the CLDR widths and categories.
    /// </summary>
    public static string GetKey(string width, string count)
    {
        var widthIndex = Array.IndexOf(Widths, width);
        var countIndex = Array.IndexOf(Counts, count);
        return widthIndex >= 0 && countIndex >= 0
            ? Keys[widthIndex * Counts.Length + countIndex]
            : string.Concat(width, KeySeparator.ToString(), count);
    }

    private static string[] BuildKeys()
    {
        var keys = new string[Widths.Length * Counts.Length];
        for (var w = 0; w < Widths.Length; w++)
        {
            for (var c = 0; c < Counts.Length; c++)
            {
                keys[w * Counts.Length + c] = string.Concat(Widths[w], KeySeparator.ToString(), Counts[c]);
            }
        }

        return keys;
    }
}
