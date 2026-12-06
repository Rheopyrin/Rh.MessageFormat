using System.Collections.Generic;
using Rh.MessageFormat.Pools;

namespace Rh.MessageFormat.Formatting;

/// <summary>
/// Utility for HTML encoding and decoding values for safe HTML message formatting.
/// Used by FormatHtmlMessage to prevent XSS attacks.
/// </summary>
public static class HtmlEncoder
{
    /// <summary>
    /// HTML-encodes a string, converting special characters to their HTML entity equivalents.
    /// </summary>
    /// <param name="value">The string to encode.</param>
    /// <returns>The HTML-encoded string.</returns>
    public static string Escape(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        // First pass: check if any escaping is needed
        var needsEscaping = false;
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (c == Constants.Html.Ampersand || c == Constants.Html.DoubleQuote || c == Constants.Html.Apostrophe || c == Constants.Html.LessThan || c == Constants.Html.GreaterThan)
            {
                needsEscaping = true;
                break;
            }
        }

        if (!needsEscaping)
        {
            return value;
        }

        // Second pass: build escaped string using pooled StringBuilder
        var sb = StringBuilderPool.Get();
        try
        {
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                switch (c)
                {
                    case Constants.Html.Ampersand:
                        sb.Append(Constants.Html.AmpersandEntity);
                        break;
                    case Constants.Html.DoubleQuote:
                        sb.Append(Constants.Html.DoubleQuoteEntity);
                        break;
                    case Constants.Html.Apostrophe:
                        sb.Append(Constants.Html.ApostropheEntity);
                        break;
                    case Constants.Html.LessThan:
                        sb.Append(Constants.Html.LessThanEntity);
                        break;
                    case Constants.Html.GreaterThan:
                        sb.Append(Constants.Html.GreaterThanEntity);
                        break;
                    default:
                        sb.Append(c);
                        break;
                }
            }

            return sb.ToString();
        }
        finally
        {
            StringBuilderPool.Return(sb);
        }
    }

    /// <summary>
    /// HTML-decodes a string, converting HTML entities back to their character equivalents.
    /// </summary>
    /// <param name="value">The HTML-encoded string to decode.</param>
    /// <returns>The decoded string.</returns>
    public static string Unescape(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        // Quick check: if no ampersand, nothing to unescape
        var ampIndex = value.IndexOf(Constants.Html.Ampersand);
        if (ampIndex == -1)
        {
            return value;
        }

        var sb = StringBuilderPool.Get();
        try
        {
            var i = 0;
            while (i < value.Length)
            {
                if (value[i] == Constants.Html.Ampersand)
                {
                    // Try to match known entities
                    if (MatchEntity(value, i, Constants.Html.GreaterThanEntity, out var len))
                    {
                        sb.Append(Constants.Html.GreaterThan);
                        i += len;
                    }
                    else if (MatchEntity(value, i, Constants.Html.LessThanEntity, out len))
                    {
                        sb.Append(Constants.Html.LessThan);
                        i += len;
                    }
                    else if (MatchEntity(value, i, Constants.Html.ApostropheEntity, out len))
                    {
                        sb.Append(Constants.Html.Apostrophe);
                        i += len;
                    }
                    else if (MatchEntity(value, i, Constants.Html.ApostrophePaddedEntity, out len))
                    {
                        sb.Append(Constants.Html.Apostrophe);
                        i += len;
                    }
                    else if (MatchEntity(value, i, Constants.Html.DoubleQuoteEntity, out len))
                    {
                        sb.Append(Constants.Html.DoubleQuote);
                        i += len;
                    }
                    else if (MatchEntity(value, i, Constants.Html.AmpersandEntity, out len))
                    {
                        sb.Append(Constants.Html.Ampersand);
                        i += len;
                    }
                    else
                    {
                        sb.Append(value[i]);
                        i++;
                    }
                }
                else
                {
                    sb.Append(value[i]);
                    i++;
                }
            }

            return sb.ToString();
        }
        finally
        {
            StringBuilderPool.Return(sb);
        }
    }

    private static bool MatchEntity(string value, int startIndex, string entity, out int length)
    {
        length = entity.Length;
        if (startIndex + length > value.Length)
        {
            return false;
        }

        for (var i = 0; i < length; i++)
        {
            if (value[startIndex + i] != entity[i])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Safely encodes a string for use in HTML, handling already-encoded values
    /// to prevent double-encoding.
    /// </summary>
    /// <param name="value">The string to encode.</param>
    /// <returns>The safely HTML-encoded string.</returns>
    public static string SafeEscape(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        // First unescape to handle already-encoded values, then escape
        // This prevents double-encoding (e.g., &amp;lt; becoming &amp;amp;lt;)
        return Escape(Unescape(value));
    }

    /// <summary>
    /// HTML-escapes the string values in a dictionary for safe HTML message formatting.
    /// </summary>
    /// <remarks>
    /// Strings, and strings inside lists, are escaped. Other values (numbers, dates and so on) are
    /// kept as they are, so they are formatted with the formatter's locale; arguments that print
    /// such values as text escape that text when they are formatted.
    /// </remarks>
    /// <param name="values">The values dictionary to process.</param>
    /// <returns>A new dictionary with the same key comparer and with string values HTML-escaped.</returns>
    public static Dictionary<string, object?> EscapeValues(IReadOnlyDictionary<string, object?> values)
    {
        var escapedValues = values is Dictionary<string, object?> source
            ? new Dictionary<string, object?>(values.Count, source.Comparer)
            : new Dictionary<string, object?>(values.Count);

        foreach (var kvp in values)
        {
            escapedValues[kvp.Key] = EscapeValue(kvp.Value);
        }

        return escapedValues;
    }

    private static object? EscapeValue(object? value)
    {
        switch (value)
        {
            case null:
                return null;
            case string stringValue:
                // Use SafeEscape to prevent double-encoding
                return SafeEscape(stringValue);
            case System.Collections.IDictionary:
                return value;
            case System.Collections.IEnumerable items:
                var list = new List<object?>();
                foreach (var item in items)
                {
                    list.Add(item is string s ? SafeEscape(s) : item);
                }

                return list;
            default:
                return value;
        }
    }
}
