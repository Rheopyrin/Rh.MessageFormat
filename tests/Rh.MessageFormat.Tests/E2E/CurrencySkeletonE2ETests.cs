using System.Collections.Generic;
using Xunit;

namespace Rh.MessageFormat.Tests.E2E;

/// <summary>
/// End-to-end tests for currency number skeletons against the real CLDR data, compared with ICU output.
/// </summary>
public class CurrencySkeletonE2ETests
{
    private const string Nbsp = " ";

    private static string Format(string locale, string skeleton, double value) =>
        new MessageFormatter(locale).FormatMessage("{n, number, " + skeleton + "}",
            new Dictionary<string, object?> { ["n"] = value });

    [Theory]
    [InlineData("::precision-integer", 3.7, "4")]
    [InlineData("::.", 3.7, "4")]
    [InlineData("::currency/USD precision-integer", 3.7, "$4")]
    [InlineData("::currency/USD .##", 2.25, "$2.25")]
    [InlineData("::currency/USD .##", 2, "$2")]
    [InlineData("::currency/USD .0#", 2.25, "$2.25")]
    [InlineData("::currency/USD .0#", 2.5, "$2.5")]
    [InlineData("::currency/USD .00", 2.5, "$2.50")]
    [InlineData("::currency/USD", 1234.5, "$1,234.50")]
    [InlineData("::currency/USD", -1234.5, "-$1,234.50")]
    [InlineData("::currency/USD group-off", 1234.5, "$1234.50")]
    public void Precision_English(string skeleton, double value, string expected)
    {
        Assert.Equal(expected, Format("en", skeleton, value));
    }

    [Theory]
    [InlineData("en", 15000, "15,000.00 US dollars")]
    [InlineData("en", 1, "1.00 US dollars")]
    [InlineData("en", -2, "-2.00 US dollars")]
    [InlineData("ru", 15000, "15" + Nbsp + "000,00 доллара США")]
    [InlineData("ru", 1, "1,00 доллара США")]
    [InlineData("hy", 1, "1,00 ԱՄՆ դոլար")]
    public void FullName_UsesUnitPatternAndPluralOfFormattedNumber(string locale, double value, string expected)
    {
        Assert.Equal(expected, Format(locale, "::currency/USD unit-width-full-name", value));
    }

    [Theory]
    [InlineData("en", 1, "1 US dollar")]
    [InlineData("ru", 1, "1 доллар США")]
    [InlineData("ru", 3, "3 доллара США")]
    [InlineData("ru", 5, "5 долларов США")]
    public void FullName_WithIntegerPrecision_UsesIntegerPluralForms(string locale, double value, string expected)
    {
        Assert.Equal(expected, Format(locale, "::currency/USD unit-width-full-name precision-integer", value));
    }

    // The CLDR "standard" currency pattern places the code; currency spacing inserts NBSP
    // between a letter code and the digit (ICU: "USD 1.00", "1,00 USD")
    [Theory]
    [InlineData("en", 1, "USD" + Nbsp + "1.00")]
    [InlineData("ru", 1, "1,00" + Nbsp + "USD")]
    public void IsoCode_FollowsLocalePatternWithoutTrailingSpace(string locale, double value, string expected)
    {
        Assert.Equal(expected, Format(locale, "::currency/USD unit-width-iso-code", value));
    }

    // Symbol placement, spacing and negative sign come from the locale's CLDR currency pattern
    [Theory]
    [InlineData("ru", "RUB", -1234.5, "-1" + Nbsp + "234,50" + Nbsp + "₽")]
    [InlineData("en", "CHF", 5, "CHF" + Nbsp + "5.00")]
    [InlineData("de", "EUR", 1234.5, "1.234,50" + Nbsp + "€")]
    [InlineData("de-CH", "CHF", -12.5, "CHF-12.50")]
    [InlineData("ja", "JPY", 5, "￥5")]
    public void Symbol_FollowsCldrCurrencyPattern(string locale, string currency, double value, string expected)
    {
        Assert.Equal(expected, Format(locale, "::currency/" + currency, value));
    }

    // Default fraction digits come from CLDR supplemental currencyData, not the locale's culture
    [Theory]
    [InlineData("en", "::currency/JPY", 5, "¥5")]
    [InlineData("en", "::currency/KWD", 5, "KWD" + Nbsp + "5.000")]
    [InlineData("en", "::currency/USD", 5, "$5.00")]
    [InlineData("ja", "::currency/USD", 5, "$5.00")]
    [InlineData("ja", "::currency/JPY unit-width-full-name", 5, "5円")]
    [InlineData("en", "::currency/JPY .00", 5, "¥5.00")]
    public void FractionDigits_ComeFromCldrCurrencyData(string locale, string skeleton, double value, string expected)
    {
        Assert.Equal(expected, Format(locale, skeleton, value));
    }

    // Sign options apply to the whole currency pattern, including a minus inside it (de-CH "CHF-12.50");
    // negative zero keeps its sign, as in ICU
    [Theory]
    [InlineData("de-CH", "::currency/CHF sign-never", -12.5, "CHF" + Nbsp + "12.50")]
    [InlineData("en", "::currency/USD sign-never", -5, "$5.00")]
    [InlineData("en", "::currency/USD sign-accounting", -5, "($5.00)")]
    [InlineData("en", "::currency/USD sign-always", 5, "+$5.00")]
    [InlineData("en", "::currency/USD", -0.0, "-$0.00")]
    [InlineData("en", "::currency/USD sign-except-zero", -0.0, "$0.00")]
    public void SignDisplay_AppliesToCurrencyPattern(string locale, string skeleton, double value, string expected)
    {
        Assert.Equal(expected, Format(locale, skeleton, value));
    }
}
