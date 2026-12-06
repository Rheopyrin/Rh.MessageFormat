using System;

namespace Rh.MessageFormat.Formatting;

/// <summary>
/// Transforms digits between numbering systems using CLDR data.
/// </summary>
internal static class NumberSystemTransformer
{
    private const int DigitCount = 10;

    // Longer results are built on the heap
    private const int MaxStackChars = 512;

    /// <summary>
    /// Transforms Latin digits (0-9) to the specified numbering system.
    /// </summary>
    /// <param name="input">The input string containing Latin digits.</param>
    /// <param name="digits">The 10 digits of the numbering system, from 0 to 9, each one code point.</param>
    /// <returns>The transformed string, or the original if no transformation is needed.</returns>
    public static string Transform(string input, string digits)
    {
        if (string.IsNullOrEmpty(input) || string.IsNullOrEmpty(digits) ||
            input.AsSpan().IndexOfAnyInRange('0', '9') < 0)
        {
            return input;
        }

        // Where each digit starts in the digit string; digits outside the BMP take two UTF-16 units
        Span<int> starts = stackalloc int[DigitCount + 1];
        if (!TryGetDigitStarts(digits, starts))
        {
            return input;
        }

        var length = 0;
        foreach (var c in input)
        {
            length += c >= '0' && c <= '9' ? starts[c - '0' + 1] - starts[c - '0'] : 1;
        }

        Span<char> result = length <= MaxStackChars ? stackalloc char[length] : new char[length];
        var position = 0;
        foreach (var c in input)
        {
            if (c >= '0' && c <= '9')
            {
                var digit = digits.AsSpan(starts[c - '0'], starts[c - '0' + 1] - starts[c - '0']);
                digit.CopyTo(result.Slice(position));
                position += digit.Length;
            }
            else
            {
                result[position++] = c;
            }
        }

        return new string(result);
    }

    /// <summary>
    /// Finds where each of the ten code points of <paramref name="digits"/> starts, with the end of the string
    /// last; false when the string does not have exactly ten code points.
    /// </summary>
    private static bool TryGetDigitStarts(string digits, Span<int> starts)
    {
        var position = 0;
        for (var i = 0; i < DigitCount; i++)
        {
            if (position >= digits.Length)
            {
                return false;
            }

            starts[i] = position;
            position += char.IsHighSurrogate(digits[position]) && position + 1 < digits.Length &&
                        char.IsLowSurrogate(digits[position + 1])
                ? 2
                : 1;
        }

        starts[DigitCount] = position;
        return position == digits.Length;
    }
}
