namespace Rh.MessageFormat.Formatting.Skeletons;

/// <summary>
/// A formatted number split into the layers of ICU's number modifiers, so that a number range can
/// write what both numbers share once ("3–5 km"):
/// <list type="bullet">
/// <item>the body: the digits, with the exponent of scientific notation ("1.2E3");</item>
/// <item>the middle affixes: the sign, the currency or percent symbol and the compact suffix ("-$", "K");</item>
/// <item>the outer pattern: the unit, the currency long name or the ordinal suffix ("{0} km").</item>
/// </list>
/// </summary>
internal readonly struct NumberParts
{
    public NumberParts(string body, bool hasExponent, string middlePrefix, string middleSuffix, string? outer, bool outerShareable,
        string? pluralCategory)
    {
        Body = body;
        HasExponent = hasExponent;
        MiddlePrefix = middlePrefix;
        MiddleSuffix = middleSuffix;
        Outer = outer;
        OuterShareable = outerShareable;
        PluralCategory = pluralCategory;
    }

    /// <summary>The digits, with the exponent of scientific notation.</summary>
    public string Body { get; }

    /// <summary>True when <see cref="Body"/> ends with an exponent ("E3").</summary>
    public bool HasExponent { get; }

    public string MiddlePrefix { get; }

    public string MiddleSuffix { get; }

    /// <summary>The pattern around the number, with "{0}" for it ("{0} kilometers"), or null.</summary>
    public string? Outer { get; }

    /// <summary>
    /// True when two numbers can share one <see cref="Outer"/> pattern: a unit or a currency long name
    /// ("3–5 km"), but not an ordinal suffix ("4th – 5th").
    /// </summary>
    public bool OuterShareable { get; }

    /// <summary>The plural category of <see cref="Outer"/> when it is a unit or a currency long name.</summary>
    public string? PluralCategory { get; }

    /// <summary>The number with its middle affixes ("-$5.00").</summary>
    public string Middle => MiddlePrefix.Length == 0 && MiddleSuffix.Length == 0
        ? Body
        : string.Concat(MiddlePrefix, Body, MiddleSuffix);

    public override string ToString()
    {
        return Outer == null ? Middle : Outer.Replace(Constants.PatternPlaceholders.First, Middle);
    }
}
