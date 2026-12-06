using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using Rh.MessageFormat.Abstractions.Interfaces;
using Rh.MessageFormat.Abstractions.Models;
using Rh.MessageFormat.Custom;
using Rh.MessageFormat.Exceptions;
using Rh.MessageFormat.Formatting;
using Rh.MessageFormat.Formatting.Numbers;

namespace Rh.MessageFormat.Ast.Elements;

/// <summary>
/// Delegate for pluralization rules. Matches the ContextPluralizer signature.
/// </summary>
/// <param name="context">The plural context.</param>
/// <returns>The plural category (zero, one, two, few, many, other).</returns>
internal delegate string PluralRuleDelegate(PluralContext context);

/// <summary>
/// Delegate for ordinal rules. Same signature as plural rules.
/// </summary>
/// <param name="context">The plural context.</param>
/// <returns>The ordinal category (one, two, few, many, other).</returns>
internal delegate string OrdinalRuleDelegate(PluralContext context);

/// <summary>
/// Context for formatting messages. Uses ref struct for zero heap allocation.
/// </summary>
internal ref struct FormatterContext
{
    private readonly IReadOnlyDictionary<string, object?> _args;
    private readonly CultureInfo _culture;
    private readonly PluralRuleDelegate _pluralizer;
    private readonly OrdinalRuleDelegate _ordinalizer;
    private readonly string _locale;
    private readonly string? _fallbackLocale;
    private readonly ICldrDataProvider _cldrDataProvider;
    private readonly IReadOnlyDictionary<string, CustomFormatterDelegate>? _customFormatters;
    private readonly IReadOnlyDictionary<string, TagHandler>? _tagHandlers;
    private readonly bool _requireAllVariables;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public FormatterContext(
        IReadOnlyDictionary<string, object?> args,
        CultureInfo culture,
        string locale,
        string? fallbackLocale,
        ICldrDataProvider cldrDataProvider,
        PluralRuleDelegate pluralizer,
        OrdinalRuleDelegate ordinalizer,
        IReadOnlyDictionary<string, CustomFormatterDelegate>? customFormatters = null,
        IReadOnlyDictionary<string, TagHandler>? tagHandlers = null,
        bool requireAllVariables = false)
    {
        _args = args;
        _culture = culture;
        _locale = locale;
        _fallbackLocale = fallbackLocale;
        _cldrDataProvider = cldrDataProvider;
        _pluralizer = pluralizer;
        _ordinalizer = ordinalizer;
        _customFormatters = customFormatters;
        _tagHandlers = tagHandlers;
        _requireAllVariables = requireAllVariables;
    }

    /// <summary>
    /// The number of the closest enclosing plural or selectordinal case (value minus offset),
    /// used to format <c>#</c>. Null outside plural content.
    /// </summary>
    public double? PluralNumber { get; set; }

    /// <summary>
    /// True when formatting with <c>FormatHtmlMessage</c>. String values are escaped up front;
    /// other values that are printed as text are escaped when they are formatted.
    /// </summary>
    public bool HtmlMode { get; set; }

    public CultureInfo Culture
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _culture;
    }

    public string Locale
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _locale;
    }

    public string? FallbackLocale
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _fallbackLocale;
    }

    public ICldrDataProvider CldrDataProvider
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _cldrDataProvider;
    }

    public bool RequireAllVariables
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _requireAllVariables;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public object? GetValue(string variable)
    {
        if (_args.TryGetValue(variable, out var v))
        {
            return v;
        }

        if (_requireAllVariables)
        {
            throw new MessageFormatterException($"Missing required variable '{variable}'.");
        }

        return null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetValue(string variable, out object? value)
    {
        return _args.TryGetValue(variable, out value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string GetPluralForm(double n)
    {
        var ctx = new PluralContext(n);
        return _pluralizer(ctx);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string GetPluralForm(PluralContext ctx)
    {
        return _pluralizer(ctx);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string GetOrdinalForm(double n)
    {
        var ctx = new PluralContext(n);
        return _ordinalizer(ctx);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string GetOrdinalForm(PluralContext ctx)
    {
        return _ordinalizer(ctx);
    }

    /// <summary>
    /// Gets a double value from the arguments, optimized to avoid boxing where possible.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double GetDoubleValue(string variable)
    {
        if (!_args.TryGetValue(variable, out var value))
        {
            if (_requireAllVariables)
            {
                throw new MessageFormatterException($"Missing required variable '{variable}'.");
            }
            return 0;
        }

        if (value == null)
        {
            return 0;
        }

        switch (value)
        {
            case int i: return i;
            case long l: return l;
            case double d: return d;
            case float f: return f;
            case decimal m: return (double)m;
            case short s: return s;
            case byte b: return b;
            case string str:
                if (double.TryParse(str, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
                {
                    return parsed;
                }

                throw new MessageFormatterException($"The value '{str}' of variable '{variable}' is not a number.");
        }

        try
        {
            return Convert.ToDouble(value, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is not MessageFormatterException)
        {
            throw new MessageFormatterException(
                $"The value of variable '{variable}' ({value.GetType().Name}) cannot be used as a number.", ex);
        }
    }

    /// <summary>
    /// Gets a numeric argument as an exact decimal: <see cref="decimal"/>, integer and numeric string values
    /// keep every digit, doubles use their shortest round-trip form.
    /// </summary>
    public DecimalQuantity GetNumber(string variable)
    {
        if (!_args.TryGetValue(variable, out var value) || value == null)
        {
            return DecimalQuantity.FromDouble(GetDoubleValue(variable));
        }

        switch (value)
        {
            case double d: return DecimalQuantity.FromDouble(d);
            case int i: return DecimalQuantity.FromLong(i);
            case long l: return DecimalQuantity.FromLong(l);
            case decimal m: return DecimalQuantity.FromDecimal(m);
            case float f: return DecimalQuantity.FromFloat(f);
            case short s: return DecimalQuantity.FromLong(s);
            case byte b: return DecimalQuantity.FromLong(b);
            case sbyte sb: return DecimalQuantity.FromLong(sb);
            case ushort us: return DecimalQuantity.FromLong(us);
            case uint ui: return DecimalQuantity.FromLong(ui);
            case ulong ul: return DecimalQuantity.FromUnsigned(ul);
            case BigInteger bi: return DecimalQuantity.FromBigInteger(bi);
            case string str:
                if (DecimalQuantity.TryParse(str, out var parsed))
                {
                    return parsed;
                }

                throw new MessageFormatterException($"The value '{str}' of variable '{variable}' is not a number.");
            default:
                return DecimalQuantity.FromDouble(GetDoubleValue(variable));
        }
    }

    /// <summary>
    /// Tries to get a custom formatter by name.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetCustomFormatter(string name, out CustomFormatterDelegate formatter)
    {
        if (_customFormatters != null && _customFormatters.TryGetValue(name, out var f))
        {
            formatter = f;
            return true;
        }

        formatter = null!;
        return false;
    }

    /// <summary>
    /// Tries to get a tag handler by name.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetTagHandler(string tagName, out TagHandler handler)
    {
        if (_tagHandlers != null && _tagHandlers.TryGetValue(tagName, out var h))
        {
            handler = h;
            return true;
        }

        handler = null!;
        return false;
    }

    /// <summary>
    /// Transforms Latin digits in the input to the locale's default numbering system.
    /// </summary>
    /// <param name="input">The input string containing Latin digits.</param>
    /// <returns>The transformed string, or the original if no transformation is needed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string TransformDigits(string input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return input;
        }

        // Try to get numbering system with locale fallback
        var numberingSystem = GetNumberingSystemWithFallback();
        if (string.IsNullOrEmpty(numberingSystem) || numberingSystem == Constants.NumberingSystems.Latin)
        {
            return input;
        }

        // Get digits for the numbering system
        if (!_cldrDataProvider.TryGetNumberSystemDigits(numberingSystem, out var digits))
        {
            return input;
        }

        return NumberSystemTransformer.Transform(input, digits);
    }

    /// <summary>
    /// Transforms Latin digits in the input to the given numbering system (e.g. "arab", "deva").
    /// </summary>
    public string TransformDigits(string input, string numberingSystem)
    {
        if (string.IsNullOrEmpty(input) || numberingSystem == Constants.NumberingSystems.Latin ||
            !_cldrDataProvider.TryGetNumberSystemDigits(numberingSystem, out var digits))
        {
            return input;
        }

        return NumberSystemTransformer.Transform(input, digits);
    }

    /// <summary>
    /// Gets the numbering system for the locale with fallback to base locale.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private string? GetNumberingSystemWithFallback()
    {
        // Try exact locale
        if (_cldrDataProvider.TryGetLocaleData(_locale, out var localeData) && localeData != null)
        {
            var ns = localeData.DefaultNumberingSystem;
            if (!string.IsNullOrEmpty(ns) && ns != Constants.NumberingSystems.Latin)
            {
                return ns;
            }
        }

        // Try base locale (e.g., "bn" from "bn-BD")
        var baseLocale = LocaleHelper.GetBaseLocale(_locale);
        if (baseLocale != null && _cldrDataProvider.TryGetLocaleData(baseLocale, out localeData) && localeData != null)
        {
            var ns = localeData.DefaultNumberingSystem;
            if (!string.IsNullOrEmpty(ns) && ns != Constants.NumberingSystems.Latin)
            {
                return ns;
            }
        }

        // Try fallback locale
        if (!string.IsNullOrEmpty(_fallbackLocale) &&
            !string.Equals(_locale, _fallbackLocale, StringComparison.OrdinalIgnoreCase))
        {
            if (_cldrDataProvider.TryGetLocaleData(_fallbackLocale, out localeData) && localeData != null)
            {
                return localeData.DefaultNumberingSystem;
            }
        }

        return null;
    }
}