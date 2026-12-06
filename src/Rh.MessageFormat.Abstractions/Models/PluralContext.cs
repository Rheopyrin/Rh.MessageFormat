using System;
using System.Globalization;

namespace Rh.MessageFormat.Abstractions.Models;

/// <summary>
/// Contains the operands used in CLDR plural rules.
/// Based on Unicode CLDR plural operand definitions: every operand describes the absolute value,
/// so -1 and 1 select the same category.
/// </summary>
public readonly struct PluralContext
{
    // The integer and fraction digits kept in a long, as ICU keeps them
    private const int MaxDigits = 18;

    /// <summary>
    /// Creates a PluralContext from an integer.
    /// </summary>
    public PluralContext(int number)
    {
        Number = number;
        // Use long to avoid overflow for int.MinValue
        N = Math.Abs((long)number);
        I = Math.Abs((long)number);
        V = 0;
        W = 0;
        F = 0;
        T = 0;
        C = 0;
        E = 0;
    }

    /// <summary>
    /// Creates a PluralContext from a decimal; its trailing zeros are visible fraction digits (1.50 has v = 2).
    /// </summary>
    public PluralContext(decimal number)
    {
        Span<char> buffer = stackalloc char[InvariantNumber.RoundTripCapacity];
        number.TryFormat(buffer, out var written, default, CultureInfo.InvariantCulture);
        this = FromDigits(buffer.Slice(0, written), (double)number);
    }

    /// <summary>
    /// Creates a PluralContext from a double, with the fraction digits of its shortest round-trip form.
    /// </summary>
    public PluralContext(double number)
    {
        Span<char> buffer = stackalloc char[InvariantNumber.PlainCapacity];
        var written = InvariantNumber.Format(number, buffer);
        this = FromDigits(buffer.Slice(0, written), number);
    }

    /// <summary>
    /// Creates a PluralContext from an invariant string representation of a number, such as "1.50" or "1.5E-5".
    /// </summary>
    public PluralContext(string number)
    {
        var parsed = double.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture);
        if (number.IndexOfAny(Exponents) < 0)
        {
            this = FromDigits(number.AsSpan(), parsed);
            return;
        }

        Span<char> buffer = stackalloc char[InvariantNumber.PlainCapacity];
        var written = InvariantNumber.Expand(number.AsSpan(), buffer);
        this = FromDigits(buffer.Slice(0, written), parsed);
    }

    private static readonly char[] Exponents = { 'E', 'e' };

    private PluralContext(double number, long i, int v, int w, long f, long t)
    {
        Number = number;
        N = Math.Abs(number);
        I = i;
        V = v;
        W = w;
        F = f;
        T = t;
        C = 0;
        E = 0;
    }

    /// <summary>The operands of a plain number such as "-12.50".</summary>
    private static PluralContext FromDigits(ReadOnlySpan<char> number, double parsed)
    {
        var digits = number.Length > 0 && (number[0] == '-' || number[0] == '+') ? number.Slice(1) : number;
        var dotIndex = digits.IndexOf('.');
        var integerPart = dotIndex == -1 ? digits : digits.Slice(0, dotIndex);
        var i = ParseDigits(integerPart, fromEnd: true);
        if (dotIndex == -1)
        {
            return new PluralContext(parsed, i, 0, 0, 0, 0);
        }

        var fractionPart = digits.Slice(dotIndex + 1);
        var fractionPartTrimmed = fractionPart.TrimEnd('0');
        return new PluralContext(parsed, i, fractionPart.Length, fractionPartTrimmed.Length,
            ParseDigits(fractionPart, fromEnd: false), ParseDigits(fractionPartTrimmed, fromEnd: false));
    }

    /// <summary>
    /// The original number value.
    /// </summary>
    public double Number { get; }

    /// <summary>
    /// n - absolute value of the source number.
    /// </summary>
    public double N { get; }

    /// <summary>
    /// i - integer digits of n (the last 18 of them for larger numbers).
    /// </summary>
    public long I { get; }

    /// <summary>
    /// v - number of visible fraction digits in n, with trailing zeros.
    /// </summary>
    public int V { get; }

    /// <summary>
    /// w - number of visible fraction digits in n, without trailing zeros.
    /// </summary>
    public int W { get; }

    /// <summary>
    /// f - visible fraction digits in n, with trailing zeros (the first 18 of them).
    /// </summary>
    public long F { get; }

    /// <summary>
    /// t - visible fraction digits in n, without trailing zeros (the first 18 of them).
    /// </summary>
    public long T { get; }

    /// <summary>
    /// c/e - compact decimal exponent value (currently always 0).
    /// </summary>
    public int C { get; }

    /// <summary>
    /// e - synonym for c (compact decimal exponent).
    /// </summary>
    public int E { get; }

    /// <summary>
    /// True when <see cref="N"/> is a whole number in [<paramref name="start"/>, <paramref name="end"/>]
    /// after taking it modulo <paramref name="modulus"/> (0 for none). A CLDR range such as "n % 10 = 2..9"
    /// holds for whole numbers only, so 2.5 is not in it.
    /// </summary>
    public bool NInRange(double modulus, double start, double end)
    {
        var value = modulus > 0 ? N % modulus : N;
        return value >= start && value <= end && value == Math.Floor(value);
    }

    private static long ParseDigits(ReadOnlySpan<char> digits, bool fromEnd)
    {
        if (digits.Length > MaxDigits)
        {
            digits = fromEnd ? digits.Slice(digits.Length - MaxDigits) : digits.Slice(0, MaxDigits);
        }

        return digits.Length == 0 ? 0 : long.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);
    }
}
