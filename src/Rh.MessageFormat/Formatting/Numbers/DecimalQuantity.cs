using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using Rh.MessageFormat.Abstractions.Models;
using Rh.MessageFormat.Exceptions;

namespace Rh.MessageFormat.Formatting.Numbers;

/// <summary>
/// ICU rounding modes (<c>rounding-mode-*</c> skeleton tokens).
/// </summary>
internal enum RoundingMode
{
    Ceiling,
    Floor,
    Down,
    Up,
    HalfEven,
    HalfOdd,
    HalfCeiling,
    HalfFloor,
    HalfDown,
    HalfUp,
    Unnecessary
}

/// <summary>
/// An exact decimal number used while formatting: a sign, a run of decimal digits and the power of ten
/// of the last digit. Rounding works on the decimal digits, so 2.675 rounds as the decimal 2.675
/// that was given, and <see cref="decimal"/> and <see cref="long"/> values keep every digit.
/// Instances are mutable and owned by one formatting call, which can <see cref="Release"/> them for reuse.
/// </summary>
internal sealed class DecimalQuantity
{
    // A formatting call needs at most a few quantities at once (a range has two, rounding adds one)
    private const int MaxPooled = 8;

    // Longer digit buffers (big decimals and BigIntegers) are left to the GC
    private const int MaxPooledCapacity = 64;

    // Room for the shortest round-trip form of a double ("-1.2345678901234567E-308")
    private const int DoubleCharCapacity = 32;

    private const int MinCapacity = 4;

    [ThreadStatic] private static DecimalQuantity? _pool;
    [ThreadStatic] private static int _pooledCount;

    // Digits from the most significant one; no leading or trailing zeros. Zero has no digits.
    private byte[] _digits;
    private int _count;

    // Power of ten of the last digit
    private int _exponent;

    // The next free quantity while this one is in the pool
    private DecimalQuantity? _nextFree;
    private bool _inPool;

    private DecimalQuantity(int capacity)
    {
        _digits = new byte[Math.Max(capacity, MinCapacity)];
    }

    /// <summary>A zero quantity with room for <paramref name="capacity"/> digits, from this thread's pool when it has one.</summary>
    private static DecimalQuantity Create(int capacity)
    {
        var q = _pool;
        if (q == null)
        {
            return new DecimalQuantity(capacity);
        }

        _pool = q._nextFree;
        _pooledCount--;
        q._nextFree = null;
        q._inPool = false;
        q._count = 0;
        q._exponent = 0;
        q.IsNegative = false;
        q.IsNaN = false;
        q.IsInfinity = false;
        q.EnsureCapacity(capacity);
        return q;
    }

    /// <summary>
    /// Gives the quantity back for reuse by later formatting on this thread. The caller must own it (it came from
    /// a factory method in the same formatting call and is not kept in options) and must not use it afterwards.
    /// A quantity that is not released is simply collected.
    /// </summary>
    public void Release()
    {
        if (_inPool || _pooledCount >= MaxPooled || _digits.Length > MaxPooledCapacity)
        {
            return;
        }

        _inPool = true;
        _nextFree = _pool;
        _pool = this;
        _pooledCount++;
    }

    /// <summary>True for a negative number, including negative zero.</summary>
    public bool IsNegative { get; private set; }

    public bool IsNaN { get; private set; }

    public bool IsInfinity { get; private set; }

    public bool IsSpecial => IsNaN || IsInfinity;

    public bool IsZero => _count == 0 && !IsSpecial;

    /// <summary>True when the number has no fraction digits.</summary>
    public bool IsInteger => _count == 0 || _exponent >= 0;

    /// <summary>Power of ten of the first digit (0 for zero), e.g. 2 for 123.4 and -2 for 0.05.</summary>
    public int Magnitude => _count == 0 ? 0 : _exponent + _count - 1;

    /// <summary>Power of ten of the last non-zero digit (0 for zero).</summary>
    public int LowestPower => _count == 0 ? 0 : _exponent;

    /// <summary>The digit at the given power of ten.</summary>
    public int GetDigit(int power)
    {
        var index = Magnitude - power;
        return _count == 0 || index < 0 || index >= _count ? 0 : _digits[index];
    }

    #region Construction

    public static DecimalQuantity FromDouble(double value)
    {
        if (double.IsNaN(value))
        {
            var nan = Create(1);
            nan.IsNaN = true;
            return nan;
        }

        if (double.IsInfinity(value))
        {
            var infinity = Create(1);
            infinity.IsInfinity = true;
            infinity.IsNegative = value < 0;
            return infinity;
        }

        // Whole numbers that a long holds exactly skip the round-trip string
        if (value == Math.Floor(value) && Math.Abs(value) < 1e15)
        {
            var q = FromLong((long)value);
            q.IsNegative = double.IsNegative(value);
            return q;
        }

        // The shortest round-trip form is the decimal the double was written as (0.1, not 0.1000000000000000055)
        Span<char> text = stackalloc char[DoubleCharCapacity];
        if (value.TryFormat(text, out var length, Constants.Numbers.Patterns.RoundTrip, CultureInfo.InvariantCulture))
        {
            return ParseExact(text.Slice(0, length));
        }

        return ParseExact(value.ToString(Constants.Numbers.Patterns.RoundTrip, CultureInfo.InvariantCulture));
    }

    public static DecimalQuantity FromFloat(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            return FromDouble(value);
        }

        Span<char> text = stackalloc char[DoubleCharCapacity];
        if (value.TryFormat(text, out var length, Constants.Numbers.Patterns.RoundTrip, CultureInfo.InvariantCulture))
        {
            return ParseExact(text.Slice(0, length));
        }

        return ParseExact(value.ToString(Constants.Numbers.Patterns.RoundTrip, CultureInfo.InvariantCulture));
    }

    public static DecimalQuantity FromDecimal(decimal value)
    {
        // A decimal has at most 29 digits, a sign and a point
        Span<char> text = stackalloc char[DoubleCharCapacity];
        if (value.TryFormat(text, out var length, provider: CultureInfo.InvariantCulture))
        {
            return ParseExact(text.Slice(0, length));
        }

        return ParseExact(value.ToString(CultureInfo.InvariantCulture));
    }

    public static DecimalQuantity FromLong(long value)
    {
        var q = value == long.MinValue
            ? FromUnsigned(9223372036854775808UL)
            : FromUnsigned((ulong)Math.Abs(value));
        q.IsNegative = value < 0;
        return q;
    }

    public static DecimalQuantity FromUnsigned(ulong value)
    {
        var q = Create(20);
        if (value == 0)
        {
            return q;
        }

        Span<byte> buffer = stackalloc byte[20];
        var length = 0;
        while (value > 0)
        {
            buffer[length++] = (byte)(value % 10);
            value /= 10;
        }

        for (var i = 0; i < length; i++)
        {
            q._digits[i] = buffer[length - 1 - i];
        }

        q._count = length;
        q._exponent = 0;
        q.Normalize();
        return q;
    }

    public static DecimalQuantity FromBigInteger(BigInteger value)
    {
        return ParseExact(value.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Parses a plain or exponent decimal string (<c>-12.5</c>, <c>1.5E-7</c>) exactly, or the
    /// invariant forms of NaN and infinity.
    /// </summary>
    public static bool TryParse(string text, out DecimalQuantity result)
    {
        if (TryParseDecimal(text.AsSpan().Trim(), out result))
        {
            return true;
        }

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && !IsFinite(parsed))
        {
            result = FromDouble(parsed);
            return true;
        }

        result = null!;
        return false;
    }

    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

    private static DecimalQuantity ParseExact(ReadOnlySpan<char> text)
    {
        if (!TryParseDecimal(text, out var q))
        {
            throw new MessageFormatterException($"'{text.ToString()}' is not a decimal number.");
        }

        return q;
    }

    private static bool TryParseDecimal(ReadOnlySpan<char> s, out DecimalQuantity result)
    {
        result = null!;
        var pos = 0;
        var negative = false;

        if (pos < s.Length && (s[pos] == '-' || s[pos] == '+'))
        {
            negative = s[pos] == '-';
            pos++;
        }

        var q = Create(s.Length);
        var count = 0;
        var fractionDigits = 0;
        var sawDigit = false;
        var sawPoint = false;

        for (; pos < s.Length; pos++)
        {
            var c = s[pos];
            if (c >= '0' && c <= '9')
            {
                sawDigit = true;
                if (count == 0 && c == '0')
                {
                    // Leading zeros carry no digit, but still count as fraction digits
                    if (sawPoint)
                    {
                        fractionDigits++;
                    }

                    continue;
                }

                q._digits[count++] = (byte)(c - '0');
                if (sawPoint)
                {
                    fractionDigits++;
                }
            }
            else if (c == '.' && !sawPoint)
            {
                sawPoint = true;
            }
            else
            {
                break;
            }
        }

        if (!sawDigit)
        {
            q.Release();
            return false;
        }

        var exponent = 0;
        if (pos < s.Length)
        {
            if (s[pos] != 'e' && s[pos] != 'E')
            {
                q.Release();
                return false;
            }

            pos++;
            var expNegative = false;
            if (pos < s.Length && (s[pos] == '-' || s[pos] == '+'))
            {
                expNegative = s[pos] == '-';
                pos++;
            }

            if (pos >= s.Length)
            {
                q.Release();
                return false;
            }

            for (; pos < s.Length; pos++)
            {
                var c = s[pos];
                if (c < '0' || c > '9' || exponent > 100_000)
                {
                    q.Release();
                    return false;
                }

                exponent = exponent * 10 + (c - '0');
            }

            if (expNegative)
            {
                exponent = -exponent;
            }
        }

        q._count = count;
        q._exponent = exponent - fractionDigits;
        q.IsNegative = negative;
        q.Normalize();
        result = q;
        return true;
    }

    /// <summary>True when both are the same number, with the same sign.</summary>
    public bool ValueEquals(DecimalQuantity other)
    {
        if (IsNegative != other.IsNegative || IsNaN != other.IsNaN || IsInfinity != other.IsInfinity ||
            _count != other._count || _exponent != other._exponent)
        {
            return false;
        }

        return _digits.AsSpan(0, _count).SequenceEqual(other._digits.AsSpan(0, other._count));
    }

    public DecimalQuantity Clone()
    {
        var q = Create(_count);
        q._count = _count;
        q._exponent = _exponent;
        q.IsNegative = IsNegative;
        q.IsNaN = IsNaN;
        q.IsInfinity = IsInfinity;
        Array.Copy(_digits, q._digits, _count);
        return q;
    }

    #endregion

    #region Arithmetic

    public void Negate()
    {
        IsNegative = !IsNegative;
    }

    /// <summary>Multiplies by 10^power.</summary>
    public void MultiplyByPowerOfTen(int power)
    {
        if (_count > 0)
        {
            _exponent += power;
        }
    }

    /// <summary>Multiplies by another exact decimal (the <c>scale/</c> factor).</summary>
    public void Multiply(DecimalQuantity factor)
    {
        if (IsSpecial || factor.IsSpecial)
        {
            var negative = IsNegative != factor.IsNegative;
            IsNaN = IsNaN || factor.IsNaN || (factor.IsInfinity && IsZero) || (IsInfinity && factor.IsZero);
            IsInfinity = !IsNaN;
            _count = 0;
            IsNegative = negative;
            return;
        }

        var product = ToBigInteger() * factor.ToBigInteger();
        var exponent = _exponent + factor._exponent;
        var negativeResult = IsNegative != factor.IsNegative;

        SetFromBigInteger(product, exponent);
        IsNegative = negativeResult;
    }

    /// <summary>Removes digits at and above the given power of ten (integer-width truncation).</summary>
    public void TruncateAtOrAbove(int power)
    {
        if (_count == 0 || Magnitude < power)
        {
            return;
        }

        var drop = Magnitude - power + 1;
        if (drop >= _count)
        {
            _count = 0;
            return;
        }

        Array.Copy(_digits, drop, _digits, 0, _count - drop);
        _count -= drop;
        Normalize();
    }

    /// <summary>
    /// Rounds to the given power of ten: <c>RoundToMagnitude(-2, …)</c> keeps two fraction digits.
    /// </summary>
    public void RoundToMagnitude(int magnitude, RoundingMode mode)
    {
        if (_count == 0 || IsSpecial || _exponent >= magnitude)
        {
            return;
        }

        // Digits at or above the rounding magnitude are kept; there is at least one non-zero digit below it
        var keep = Magnitude - magnitude + 1;
        int comparedToHalf;
        if (keep < 0)
        {
            comparedToHalf = -1;
        }
        else
        {
            var first = _digits[keep];
            comparedToHalf = first > 5 ? 1
                : first < 5 ? -1
                : keep + 1 < _count ? 1 : 0;
        }

        var lastKept = keep > 0 ? _digits[keep - 1] : 0;
        var roundUp = ShouldRoundUp(mode, comparedToHalf, lastKept % 2 == 1);

        _count = Math.Max(keep, 0);
        _exponent = magnitude;

        if (roundUp)
        {
            IncrementLastDigit();
        }

        Normalize();
    }

    /// <summary>Rounds to a multiple of the increment (<c>precision-increment/0.05</c>, cash rounding).</summary>
    public void RoundToIncrement(DecimalQuantity increment, RoundingMode mode)
    {
        if (_count == 0 || IsSpecial || increment._count == 0)
        {
            return;
        }

        var exponent = Math.Min(_exponent, increment._exponent);
        var value = ToBigInteger() * BigInteger.Pow(10, _exponent - exponent);
        var step = increment.ToBigInteger() * BigInteger.Pow(10, increment._exponent - exponent);

        var quotient = BigInteger.DivRem(value, step, out var remainder);
        if (remainder.IsZero)
        {
            return;
        }

        var comparedToHalf = (remainder * 2).CompareTo(step);
        if (ShouldRoundUp(mode, comparedToHalf, !quotient.IsEven))
        {
            quotient += 1;
        }

        var negative = IsNegative;
        SetFromBigInteger(quotient * step, exponent);
        IsNegative = negative;
    }

    private bool ShouldRoundUp(RoundingMode mode, int comparedToHalf, bool lastKeptIsOdd)
    {
        switch (mode)
        {
            case RoundingMode.Up: return true;
            case RoundingMode.Down: return false;
            case RoundingMode.Ceiling: return !IsNegative;
            case RoundingMode.Floor: return IsNegative;
            case RoundingMode.Unnecessary:
                throw new MessageFormatterException("Rounding is required but the rounding mode is 'unnecessary'.");
        }

        if (comparedToHalf != 0)
        {
            return comparedToHalf > 0;
        }

        return mode switch
        {
            RoundingMode.HalfUp => true,
            RoundingMode.HalfDown => false,
            RoundingMode.HalfOdd => !lastKeptIsOdd,
            RoundingMode.HalfCeiling => !IsNegative,
            RoundingMode.HalfFloor => IsNegative,
            _ => lastKeptIsOdd // HalfEven
        };
    }

    private void IncrementLastDigit()
    {
        if (_count == 0)
        {
            _digits[0] = 1;
            _count = 1;
            return;
        }

        var i = _count - 1;
        while (i >= 0 && _digits[i] == 9)
        {
            _digits[i] = 0;
            i--;
        }

        if (i >= 0)
        {
            _digits[i]++;
            return;
        }

        // 999 -> 1000: shift right to make room for the carry
        EnsureCapacity(_count + 1);
        Array.Copy(_digits, 0, _digits, 1, _count);
        _digits[0] = 1;
        _count++;
    }

    private BigInteger ToBigInteger()
    {
        if (_count == 0)
        {
            return BigInteger.Zero;
        }

        if (_count <= 18)
        {
            long value = 0;
            for (var i = 0; i < _count; i++)
            {
                value = value * 10 + _digits[i];
            }
            return value;
        }

        var sb = new StringBuilder(_count);
        for (var i = 0; i < _count; i++)
        {
            sb.Append((char)('0' + _digits[i]));
        }
        return BigInteger.Parse(sb.ToString(), CultureInfo.InvariantCulture);
    }

    private void SetFromBigInteger(BigInteger value, int exponent)
    {
        IsNaN = false;
        IsInfinity = false;
        var text = BigInteger.Abs(value).ToString(CultureInfo.InvariantCulture);
        _count = 0;
        _exponent = exponent;

        if (value.IsZero)
        {
            return;
        }

        EnsureCapacity(text.Length);
        foreach (var c in text)
        {
            _digits[_count++] = (byte)(c - '0');
        }

        Normalize();
    }

    private void EnsureCapacity(int capacity)
    {
        if (_digits.Length < capacity)
        {
            Array.Resize(ref _digits, Math.Max(capacity, _digits.Length * 2));
        }
    }

    /// <summary>Strips leading and trailing zeros.</summary>
    private void Normalize()
    {
        var leading = 0;
        while (leading < _count && _digits[leading] == 0)
        {
            leading++;
        }

        if (leading == _count)
        {
            _count = 0;
            _exponent = 0;
            return;
        }

        if (leading > 0)
        {
            Array.Copy(_digits, leading, _digits, 0, _count - leading);
            _count -= leading;
        }

        while (_digits[_count - 1] == 0)
        {
            _count--;
            _exponent++;
        }
    }

    #endregion

    #region Output

    /// <summary>
    /// CLDR plural operands of the absolute value as displayed with at least <paramref name="minFraction"/>
    /// fraction digits (1 shown as "1.00" has v = 2).
    /// </summary>
    public PluralContext ToPluralOperands(int minFraction)
    {
        if (IsSpecial)
        {
            // NaN and infinity have no digits to count
            return new PluralContext(0);
        }

        var fraction = Math.Max(minFraction, _count == 0 ? 0 : Math.Max(-_exponent, 0));

        // Whole numbers without visible fraction digits
        if (fraction == 0 && Magnitude < 9)
        {
            var integer = 0;
            for (var p = Magnitude; p >= 0; p--)
            {
                integer = integer * 10 + GetDigit(p);
            }
            return new PluralContext(integer);
        }

        // PluralContext keeps the fraction digits in a long
        if (fraction > 18)
        {
            return new PluralContext(Math.Abs(ToDouble()));
        }

        return new PluralContext(ToPlainString(fraction, absolute: true));
    }

    /// <summary>Invariant plain form, e.g. "-1234.50" for minFraction 2.</summary>
    public string ToPlainString(int minFraction = 0, bool absolute = false)
    {
        if (IsNaN)
        {
            return Constants.Numbers.Special.NaN;
        }

        if (IsInfinity)
        {
            return IsNegative && !absolute ? Constants.Numbers.Special.NegativeInfinity : Constants.Numbers.Special.Infinity;
        }

        var sb = new StringBuilder();
        if (IsNegative && !absolute && _count > 0)
        {
            sb.Append('-');
        }

        var top = Math.Max(Magnitude, 0);
        for (var p = top; p >= 0; p--)
        {
            sb.Append((char)('0' + GetDigit(p)));
        }

        var fraction = Math.Max(minFraction, _count == 0 ? 0 : Math.Max(-_exponent, 0));
        if (fraction > 0)
        {
            sb.Append('.');
            for (var p = -1; p >= -fraction; p--)
            {
                sb.Append((char)('0' + GetDigit(p)));
            }
        }

        return sb.ToString();
    }

    public double ToDouble()
    {
        if (IsNaN)
        {
            return double.NaN;
        }

        if (IsInfinity)
        {
            return IsNegative ? double.NegativeInfinity : double.PositiveInfinity;
        }

        var text = _count == 0
            ? Constants.Numbers.Symbols.RequiredDigit.ToString()
            : string.Concat(ToDigitString(), Constants.Numbers.Symbols.Exponent.ToString(), _exponent.ToString(CultureInfo.InvariantCulture));
        var value = double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
        return IsNegative ? -value : value;
    }

    private string ToDigitString()
    {
        var chars = new char[_count];
        for (var i = 0; i < _count; i++)
        {
            chars[i] = (char)('0' + _digits[i]);
        }
        return new string(chars);
    }

    public override string ToString() => ToPlainString();

    #endregion
}
