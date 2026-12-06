using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using System.Threading;

namespace Rh.MessageFormat.CldrData.Services;

/// <summary>
/// CLDR locale fallback: the locales whose data stands in for a requested locale, most specific first.
/// <list type="bullet">
/// <item>"en_GB" and "EN-gb" are "en-GB"; extensions such as "-u-nu-arab" are ignored.</item>
/// <item>A region where the language is written in another script gets that script: "zh-TW" is "zh-Hant-TW",
/// "sr-ME" is "sr-Latn-ME".</item>
/// <item>The parents come from CLDR: "en-AU" → "en-001" → "en", "es-MX" → "es-419" → "es". A locale with a
/// script that is not the language's default stops before the language: "zh-Hant-TW" → "zh-Hant", never "zh".</item>
/// </list>
/// </summary>
public static partial class CldrLocaleFallback
{
    private const string Root = "root";
    private const string Undetermined = "und";
    private const char Separator = '-';
    private const int MaxCachedLocales = 1024;

    private static readonly ConcurrentDictionary<string, string[]> Cache = new(StringComparer.Ordinal);
    private static int _cachedCount;

    /// <summary>
    /// The locales to look up for <paramref name="locale"/>, most specific first: "zh_TW" gives
    /// "zh-Hant-TW", "zh-Hant"; "en-AU" gives "en-AU", "en-001", "en".
    /// </summary>
    public static IReadOnlyList<string> GetCandidates(string locale)
    {
        if (string.IsNullOrEmpty(locale))
        {
            return Array.Empty<string>();
        }

        if (Cache.TryGetValue(locale, out var candidates))
        {
            return candidates;
        }

        // Locale names can come from user input: keep at most MaxCachedLocales of them
        candidates = Compute(locale);
        if (Volatile.Read(ref _cachedCount) < MaxCachedLocales && Cache.TryAdd(locale, candidates))
        {
            Interlocked.Increment(ref _cachedCount);
        }

        return candidates;
    }

    private static string[] Compute(string locale)
    {
        var candidates = new List<string>();
        var current = AddScript(Normalize(locale));

        while (current.Length > 0)
        {
            candidates.Add(current);

            if (ParentLocales.TryGetValue(current, out var parent))
            {
                if (parent == Root || parent == Undetermined)
                {
                    break;
                }

                current = parent;
                continue;
            }

            var last = current.LastIndexOf(Separator);
            current = last > 0 ? current.Substring(0, last) : string.Empty;
        }

        return candidates.ToArray();
    }

    /// <summary>"en_gb" → "en-GB", "zh-hant-tw" → "zh-Hant-TW", "de-DE-u-co-phonebk" → "de-DE".</summary>
    private static string Normalize(string locale)
    {
        var subtags = locale.Split(Separator, '_');
        var sb = new StringBuilder(locale.Length);
        for (var i = 0; i < subtags.Length; i++)
        {
            var tag = subtags[i];
            if (tag.Length == 0)
            {
                continue;
            }

            // A singleton starts an extension ("-u-", "-x-")
            if (i > 0 && tag.Length == 1)
            {
                break;
            }

            if (sb.Length > 0)
            {
                sb.Append(Separator);
            }

            if (i == 0)
            {
                sb.Append(tag.ToLowerInvariant());
            }
            else if (tag.Length == 4 && char.IsLetter(tag[0]))
            {
                sb.Append(char.ToUpperInvariant(tag[0])).Append(tag.Substring(1).ToLowerInvariant());
            }
            else if (tag.Length == 2 || (tag.Length == 3 && char.IsDigit(tag[0])))
            {
                sb.Append(tag.ToUpperInvariant());
            }
            else
            {
                sb.Append(tag.ToLowerInvariant());
            }
        }

        return sb.ToString();
    }

    /// <summary>"zh-TW" → "zh-Hant-TW": a locale without a script gets the script of its region.</summary>
    private static string AddScript(string locale)
    {
        var subtags = locale.Split(Separator);
        if (subtags.Length < 2 || subtags[1].Length == 4)
        {
            return locale;
        }

        if (!RegionalScripts.TryGetValue(subtags[0] + Separator + subtags[1], out var script))
        {
            return locale;
        }

        return subtags[0] + Separator + script + locale.Substring(subtags[0].Length);
    }
}
