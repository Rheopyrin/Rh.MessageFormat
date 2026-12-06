using System;
using System.Globalization;

namespace Rh.MessageFormat.Abstractions.Models;

/// <summary>
/// Writes numbers in plain invariant notation, without an exponent, into caller-provided buffers.
/// </summary>
internal static class InvariantNumber
{
    /// <summary>Room for the shortest round-trip form of any double ("-1.7976931348623157E+308").</summary>
    public const int RoundTripCapacity = 32;

    /// <summary>Room for any double written without an exponent (309 integer or 324 fraction digits).</summary>
    public const int PlainCapacity = 352;

    /// <summary>
    /// Writes the shortest round-trip form of <paramref name="number"/> without an exponent ("0.000015")
    /// and returns its length. NaN and infinity are written as "0".
    /// </summary>
    public static int Format(double number, Span<char> destination)
    {
        if (double.IsNaN(number) || double.IsInfinity(number))
        {
            destination[0] = '0';
            return 1;
        }

        Span<char> roundTrip = stackalloc char[RoundTripCapacity];
        number.TryFormat(roundTrip, out var written, "R", CultureInfo.InvariantCulture);
        return Expand(roundTrip.Slice(0, written), destination);
    }

    /// <summary>
    /// Copies <paramref name="number"/> to <paramref name="destination"/>, writing "1.5E-05" as "0.000015"
    /// and "1.5E+21" as "1500000000000000000000"; returns the length written.
    /// </summary>
    public static int Expand(ReadOnlySpan<char> number, Span<char> destination)
    {
        var e = number.IndexOfAny('E', 'e');
        if (e == -1)
        {
            number.CopyTo(destination);
            return number.Length;
        }

        var exponent = int.Parse(number.Slice(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        var mantissa = number.Slice(0, e);
        var length = 0;
        if (mantissa.Length > 0 && (mantissa[0] == '-' || mantissa[0] == '+'))
        {
            if (mantissa[0] == '-')
            {
                destination[length++] = '-';
            }

            mantissa = mantissa.Slice(1);
        }

        // The mantissa's digits and where the decimal point goes among them
        var dot = mantissa.IndexOf('.');
        var digitCount = dot == -1 ? mantissa.Length : mantissa.Length - 1;
        var point = (dot == -1 ? mantissa.Length : dot) + exponent;

        if (point <= 0)
        {
            destination[length++] = '0';
            destination[length++] = '.';
            for (var i = 0; i < -point; i++)
            {
                destination[length++] = '0';
            }
        }

        for (var i = 0; i < digitCount; i++)
        {
            if (i == point && point > 0)
            {
                destination[length++] = '.';
            }

            destination[length++] = mantissa[dot != -1 && i >= dot ? i + 1 : i];
        }

        for (var i = digitCount; i < point; i++)
        {
            destination[length++] = '0';
        }

        return length;
    }
}
