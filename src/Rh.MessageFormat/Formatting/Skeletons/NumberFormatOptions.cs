using Rh.MessageFormat.Formatting.Numbers;

namespace Rh.MessageFormat.Formatting.Skeletons;

/// <summary>
/// Notation style for number formatting.
/// </summary>
internal enum NumberNotation
{
    Standard,
    Scientific,
    Engineering,
    CompactShort,
    CompactLong
}

/// <summary>
/// Sign display options for number formatting.
/// </summary>
internal enum SignDisplay
{
    Auto,
    Always,
    ExceptZero,
    Never,
    Negative,
    Accounting,
    AccountingAlways,
    AccountingExceptZero,
    AccountingNegative
}

/// <summary>
/// Unit display options.
/// </summary>
internal enum UnitDisplay
{
    Short,
    Narrow,
    Long
}

/// <summary>
/// Currency display options.
/// </summary>
internal enum CurrencyDisplay
{
    Symbol,
    Code,
    Name,
    NarrowSymbol
}

/// <summary>
/// Grouping options for number formatting.
/// </summary>
internal enum GroupingStrategy
{
    Auto,
    Always,
    Min2,
    Off,
    Thousands
}

/// <summary>
/// How the number is rounded (the precision stem of a skeleton).
/// </summary>
internal enum PrecisionKind
{
    /// <summary>No precision stem: the default of the notation and unit applies.</summary>
    Default,

    /// <summary><c>precision-unlimited</c>: no rounding.</summary>
    Unlimited,

    /// <summary><c>.00##</c>, <c>precision-integer</c>.</summary>
    Fraction,

    /// <summary><c>@@##</c>.</summary>
    Significant,

    /// <summary><c>.##/@@@+</c> (relaxed) or <c>.##/@##</c> (strict).</summary>
    FractionSignificant,

    /// <summary><c>precision-increment/0.05</c>.</summary>
    Increment,

    /// <summary><c>precision-currency-standard</c>.</summary>
    CurrencyStandard,

    /// <summary><c>precision-currency-cash</c>.</summary>
    CurrencyCash
}

/// <summary>
/// The rounding settings of a number skeleton.
/// </summary>
internal sealed class NumberPrecision
{
    public PrecisionKind Kind { get; set; } = PrecisionKind.Default;

    public int MinFraction { get; set; }

    /// <summary>-1 for no maximum.</summary>
    public int MaxFraction { get; set; } = -1;

    public int MinSignificant { get; set; }

    /// <summary>-1 for no maximum.</summary>
    public int MaxSignificant { get; set; } = -1;

    /// <summary>
    /// For <see cref="PrecisionKind.FractionSignificant"/>: true when the rounding that keeps more digits wins
    /// (<c>.##/@@@+</c>), false when the one that keeps fewer digits wins (<c>.##/@##</c>).
    /// </summary>
    public bool Relaxed { get; set; }

    /// <summary>For <see cref="PrecisionKind.Increment"/>.</summary>
    public DecimalQuantity? Increment { get; set; }

    /// <summary><c>/w</c>: hide the fraction digits when the rounded number is whole.</summary>
    public bool HideIfWhole { get; set; }
}

/// <summary>
/// Options for number skeleton formatting.
/// Represents parsed ICU number skeleton tokens. Instances are shared by cached messages and not
/// changed after parsing.
/// </summary>
internal sealed class NumberFormatOptions
{
    public NumberNotation Notation { get; set; } = NumberNotation.Standard;

    /// <summary>Minimum exponent digits for scientific notation (<c>E00</c>, <c>scientific/*ee</c>).</summary>
    public int MinExponentDigits { get; set; } = 1;

    /// <summary>Sign display of the exponent (<c>E+!0</c>, <c>scientific/sign-always</c>).</summary>
    public SignDisplay ExponentSignDisplay { get; set; } = SignDisplay.Auto;

    /// <summary>Currency code (e.g., "USD", "EUR", "GBP").</summary>
    public string? CurrencyCode { get; set; }

    public CurrencyDisplay CurrencyDisplay { get; set; } = CurrencyDisplay.Symbol;

    /// <summary>Unit for measurement (e.g., "kilometer", "celsius").</summary>
    public string? Unit { get; set; }

    /// <summary>Denominator unit (<c>per-measure-unit/hour</c>).</summary>
    public string? PerUnit { get; set; }

    /// <summary>The CLDR unit IDs of <see cref="Unit"/> and <see cref="PerUnit"/>, set at the first format.</summary>
    internal string? ResolvedUnit;
    internal string? ResolvedPerUnit;

    public UnitDisplay UnitDisplay { get; set; } = UnitDisplay.Short;

    /// <summary><c>unit-width-hidden</c>: show the number without its unit or currency.</summary>
    public bool UnitHidden { get; set; }

    /// <summary>
    /// Shows the number with the locale's percent sign. As in ICU, the value is not multiplied
    /// (<c>::percent</c> shows 0.5 as "0.5%"); <c>%x100</c> and <c>scale/100</c> multiply it.
    /// </summary>
    public bool IsPercent { get; set; }

    /// <summary>Shows the number with the per mille sign, without multiplying it.</summary>
    public bool IsPermille { get; set; }

    /// <summary>Formats as an ordinal with the locale's suffix (1 -> "1st"); an extension of this library.</summary>
    public bool IsOrdinal { get; set; }

    /// <summary>Factor applied to the value before formatting (<c>scale/100</c>), or null.</summary>
    public DecimalQuantity? Scale { get; set; }

    public NumberPrecision Precision { get; set; } = new();

    public RoundingMode RoundingMode { get; set; } = RoundingMode.HalfEven;

    public int MinimumIntegerDigits { get; set; } = 1;

    /// <summary>-1 for no maximum; larger digits are truncated (<c>integer-width/##0</c>).</summary>
    public int MaximumIntegerDigits { get; set; } = -1;

    public SignDisplay SignDisplay { get; set; } = SignDisplay.Auto;

    public GroupingStrategy Grouping { get; set; } = GroupingStrategy.Auto;

    /// <summary><c>decimal-always</c>: show the decimal separator even without fraction digits.</summary>
    public bool DecimalAlways { get; set; }

    /// <summary>
    /// Numbering system from <c>numbering-system/xxx</c> or <c>latin</c>; null for the locale's default.
    /// </summary>
    public string? NumberingSystem { get; set; }

    public bool UseGrouping => Grouping != GroupingStrategy.Off;
}
