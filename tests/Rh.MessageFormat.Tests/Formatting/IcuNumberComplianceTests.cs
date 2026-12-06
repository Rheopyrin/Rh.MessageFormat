using System.Collections.Generic;
using Rh.MessageFormat.Exceptions;
using Xunit;

namespace Rh.MessageFormat.Tests.Formatting;

/// <summary>
/// Number formatting that follows ICU, checked against the bundled CLDR data.
/// Values are passed as strings, which are parsed exactly.
/// </summary>
public class IcuNumberComplianceTests
{
    private static string Format(string locale, string pattern, object value)
    {
        var formatter = new MessageFormatter(locale);
        var result = formatter.FormatMessage(pattern, new Dictionary<string, object?> { { "n", value } });

        // CLDR uses no-break spaces; compare them as plain spaces
        return result.Replace(' ', ' ').Replace(' ', ' ');
    }

    [Theory]
    // {n, number}: up to 3 fraction digits, half-even
    [InlineData("en", "{n, number}", "2.5", "2.5")]
    [InlineData("en", "{n, number}", "1.0015", "1.002")]
    [InlineData("en", "{n, number}", "1.0025", "1.002")]
    // integer rounds half-even instead of truncating
    [InlineData("en", "{n, number, integer}", "2.5", "2")]
    [InlineData("en", "{n, number, integer}", "3.5", "4")]
    [InlineData("en", "{n, number, integer}", "2.7", "3")]
    // percent style multiplies by 100 and uses the locale's pattern
    [InlineData("en", "{n, number, percent}", "0.25", "25%")]
    [InlineData("de", "{n, number, percent}", "0.25", "25 %")]
    [InlineData("tr", "{n, number, percent}", "0.25", "%25")]
    public void ArgumentStyles(string locale, string pattern, string value, string expected)
    {
        Assert.Equal(expected, Format(locale, pattern, value));
    }

    [Theory]
    // ::percent shows the value as is; %x100 and scale/100 multiply it
    [InlineData("en", "::percent", "25", "25%")]
    [InlineData("en", "::%", "0.5", "0.5%")]
    [InlineData("en", "::%x100", "0.25", "25%")]
    [InlineData("en", "::percent scale/100", "0.25", "25%")]
    [InlineData("de", "::percent", "25", "25 %")]
    [InlineData("tr", "::percent", "25", "%25")]
    [InlineData("en", "::permille", "5", "5‰")]
    [InlineData("en", "::percent .00", "12.3456", "12.35%")]
    public void Percent(string locale, string skeleton, string value, string expected)
    {
        Assert.Equal(expected, Format(locale, "{n, number, " + skeleton + "}", value));
    }

    [Theory]
    // Default precision of a skeleton: 6 fraction digits
    [InlineData("::", "1.23456789", "1.234568")]
    // Half-even on the decimal value
    [InlineData("::.00", "2.675", "2.68")]
    [InlineData("::.00", "2.665", "2.66")]
    [InlineData("::.00+", "1.23456", "1.23456")]
    [InlineData("::.00+", "1", "1.00")]
    [InlineData("::.00/w", "5", "5")]
    [InlineData("::.00/w", "5.1", "5.10")]
    // Significant digits
    [InlineData("::@@@", "1234.5", "1,230")]
    [InlineData("::@@@", "0.012345", "0.0123")]
    [InlineData("::@@@", "0", "0.00")]
    [InlineData("::@@#", "1", "1.0")]
    [InlineData("::@@+", "1.23456", "1.23456")]
    [InlineData("::.##/@@@+", "0.0012345", "0.00123")]
    [InlineData("::.##/@##", "1.2345", "1.23")]
    [InlineData("::.##/@##", "123.45", "123")]
    // Rounding modes
    [InlineData("::rounding-mode-ceiling .", "1.1", "2")]
    [InlineData("::rounding-mode-floor .", "-1.1", "-2")]
    [InlineData("::rounding-mode-half-up .", "2.5", "3")]
    [InlineData("::rounding-mode-half-down .", "2.5", "2")]
    [InlineData("::rounding-mode-down .", "-2.9", "-2")]
    [InlineData("::rounding-mode-up .", "2.1", "3")]
    // Increments and cash rounding
    [InlineData("::precision-increment/0.05", "1.23", "1.25")]
    [InlineData("::precision-increment/0.50", "1.1", "1.00")]
    [InlineData("::currency/CHF precision-currency-cash", "1.23", "CHF 1.25")]
    [InlineData("::currency/CHF", "1.23", "CHF 1.23")]
    [InlineData("::currency/JPY", "1234.5", "¥1,234")]
    public void Precision(string skeleton, string value, string expected)
    {
        Assert.Equal(expected, Format("en", "{n, number, " + skeleton + "}", value));
    }

    [Fact]
    public void Precision_UnnecessaryRounding_Throws()
    {
        Assert.Equal("1.5", Format("en", "{n, number, ::rounding-mode-unnecessary .0}", "1.5"));
        Assert.Throws<MessageFormatterException>(() => Format("en", "{n, number, ::rounding-mode-unnecessary .0}", "1.25"));
    }

    [Theory]
    [InlineData("en", "::group-min2", "1234", "1234")]
    [InlineData("en", "::group-min2", "12345", "12,345")]
    [InlineData("en", "::group-off", "12345", "12345")]
    [InlineData("hi", "::group-thousands", "1234567", "1,234,567")]
    [InlineData("en", "::integer-width/+000", "5", "005")]
    [InlineData("en", "::integer-width/*000", "5", "005")]
    [InlineData("en", "::integer-width/##0", "1234", "234")]
    [InlineData("en", "::000", "5", "005")]
    [InlineData("en", "::integer-width-trunc .00", "12.5", ".50")]
    [InlineData("en", "::decimal-always", "5", "5.")]
    [InlineData("en", "::scale/0.5", "10", "5")]
    public void GroupingAndWidth(string locale, string skeleton, string value, string expected)
    {
        Assert.Equal(expected, Format(locale, "{n, number, " + skeleton + "}", value));
    }

    [Theory]
    [InlineData("::sign-always", "0", "+0")]
    [InlineData("::sign-always", "5", "+5")]
    [InlineData("::sign-except-zero", "5", "+5")]
    [InlineData("::sign-except-zero .0", "0.01", "0.0")]
    [InlineData("::sign-except-zero .0", "-0.01", "0.0")]
    [InlineData("::sign-negative .0", "-0.01", "0.0")]
    [InlineData("::sign-negative", "-5", "-5")]
    [InlineData("::sign-never", "-5", "5")]
    [InlineData("::sign-accounting", "-5", "-5")]
    [InlineData("::currency/USD sign-accounting", "-5", "($5.00)")]
    [InlineData("::currency/USD sign-accounting-always", "5", "+$5.00")]
    [InlineData("::currency/USD sign-accounting-except-zero", "0", "$0.00")]
    public void Sign(string skeleton, string value, string expected)
    {
        Assert.Equal(expected, Format("en", "{n, number, " + skeleton + "}", value));
    }

    [Theory]
    [InlineData("::currency/EUR sign-accounting", "-5", "-5,00 €")]
    [InlineData("::currency/EUR sign-always", "5", "+5,00 €")]
    public void Sign_German(string skeleton, string value, string expected)
    {
        Assert.Equal(expected, Format("de", "{n, number, " + skeleton + "}", value));
    }

    [Theory]
    [InlineData("en", "::compact-short", "1234", "1.2K")]
    [InlineData("en", "::compact-short", "12345", "12K")]
    [InlineData("en", "::compact-short", "123456", "123K")]
    [InlineData("en", "::compact-short", "999999", "1M")]
    [InlineData("en", "::compact-short", "-1500", "-1.5K")]
    [InlineData("en", "::compact-short", "0.5678", "0.57")]
    [InlineData("en", "::compact-short sign-always", "1500", "+1.5K")]
    [InlineData("en", "::compact-long", "1234", "1.2 thousand")]
    [InlineData("de", "::compact-short", "1234", "1234")]
    [InlineData("de", "::compact-short", "1234567", "1,2 Mio.")]
    [InlineData("de", "::compact-long", "1234567", "1,2 Millionen")]
    [InlineData("de", "::compact-long", "1000000", "1 Million")]
    [InlineData("fr", "::compact-short", "1500", "1,5 k")]
    [InlineData("ja", "::compact-short", "12345", "1.2万")]
    [InlineData("en", "::currency/USD compact-short", "1500", "$1.5K")]
    [InlineData("en", "::currency/USD unit-width-iso-code compact-short", "1500", "USD 1.5K")]
    [InlineData("de", "::currency/EUR compact-short", "1500000", "1,5 Mio. €")]
    public void Compact(string locale, string skeleton, string value, string expected)
    {
        Assert.Equal(expected, Format(locale, "{n, number, " + skeleton + "}", value));
    }

    [Theory]
    [InlineData("::scientific", "12345", "1.2345E4")]
    [InlineData("::scientific", "123456789", "1.234568E8")]
    [InlineData("::scientific", "0.00012", "1.2E-4")]
    [InlineData("::scientific", "-12345", "-1.2345E4")]
    [InlineData("::scientific .00", "9.999", "1.00E1")]
    [InlineData("::scientific sign-always", "12345", "+1.2345E4")]
    [InlineData("::scientific/*ee", "12345", "1.2345E04")]
    [InlineData("::scientific/sign-always", "12345", "1.2345E+4")]
    [InlineData("::engineering", "12345", "12.345E3")]
    [InlineData("::engineering", "0.0001", "100E-6")]
    [InlineData("::engineering", "0", "0E0")]
    [InlineData("::E0", "12345", "1.2345E4")]
    [InlineData("::EE0", "12345", "12.345E3")]
    [InlineData("::E00", "12345", "1.2345E04")]
    [InlineData("::E+!0", "12345", "1.2345E+4")]
    public void Scientific(string skeleton, string value, string expected)
    {
        Assert.Equal(expected, Format("en", "{n, number, " + skeleton + "}", value));
    }

    [Fact]
    public void Precision_LongAndDecimalKeepAllDigits()
    {
        Assert.Equal("1,234,567,890,123,456,789", Format("en", "{n, number}", 1234567890123456789L));
        Assert.Equal("12,345,678,901,234,567.89", Format("en", "{n, number, ::.00}", 12345678901234567.89m));
        Assert.Equal("0.1", Format("en", "{n, number}", 0.1));
        Assert.Equal("0.1", Format("en", "{n, number}", 0.1f));
    }

    [Theory]
    [InlineData("fa", "{n, number}", "1234.5", "۱٬۲۳۴٫۵")]
    [InlineData("fa", "{n, number, ::latin}", "123", "123")]
    [InlineData("fa", "{n, plural, other {# items}}", "5", "۵ items")]
    [InlineData("en", "{n, number, ::numbering-system/arab}", "123", "١٢٣")]
    public void NumberingSystems(string locale, string pattern, string value, string expected)
    {
        Assert.Equal(expected, Format(locale, pattern, value));
    }

    [Theory]
    [InlineData("::foo")]
    [InlineData("::scale/1,5")]
    [InlineData("::currency/US")]
    [InlineData("::.0#0")]
    [InlineData("::integer-width/0#")]
    [InlineData("::precision-increment/-1")]
    [InlineData("::rounding-mode-sideways")]
    public void InvalidSkeleton_ThrowsAtParse(string skeleton)
    {
        var formatter = new MessageFormatter("en");
        Assert.Throws<MessageFormatterException>(() => formatter.FormatMessage("{n, number, " + skeleton + "}", new Dictionary<string, object?>()));
    }

    [Theory]
    // CLDR "two" and "zero" currency names
    [InlineData("sl", "2", "2 evra")]
    [InlineData("sl", "1", "1 evro")]
    [InlineData("sl", "5", "5 evrov")]
    public void CurrencyNames_AllPluralCategories(string locale, string value, string expected)
    {
        Assert.Equal(expected, Format(locale, "{n, number, ::currency/EUR unit-width-full-name precision-integer}", value));
    }

    [Fact]
    public void CurrencyNames_ArabicDual()
    {
        Assert.Equal("2 جنيهان مصريان", Format("ar", "{n, number, ::currency/EGP unit-width-full-name precision-integer}", "2"));
    }

    [Theory]
    // The separator comes from the CLDR range pattern of the locale
    [InlineData("en", "{min, numberRange, max}", "3", "5", "3–5")]
    [InlineData("en", "{min, numberRange, max}", "1000", "5000", "1,000–5,000")]
    [InlineData("es", "{min, numberRange, max}", "3", "5", "3-5")]
    [InlineData("ja", "{min, numberRange, max}", "3", "5", "3～5")]
    [InlineData("ko", "{min, numberRange, max}", "3", "5", "3~5")]
    [InlineData("bg", "{min, numberRange, max}", "3", "5", "3 – 5")]
    [InlineData("pt-AO", "{min, numberRange, max}", "3", "5", "3 - 5")]
    [InlineData("fa", "{min, numberRange, max}", "3", "5", "۳–۵")]
    [InlineData("en", "{min, numberRange, max, ::.00}", "1.5", "3.75", "1.50–3.75")]
    // An affix of the first number that is not shared adds spaces around the separator
    [InlineData("en", "{min, numberRange, max}", "-10", "10", "-10 – 10")]
    [InlineData("en", "{min, numberRange, max, ::currency/USD}", "100", "500", "$100.00 – $500.00")]
    [InlineData("en", "{min, numberRange, max}", "-5", "-3", "-5 – -3")]
    [InlineData("en", "{min, numberRange, max, ::compact-short}", "1000", "5000", "1K – 5K")]
    [InlineData("en", "{min, numberRange, max, ::compact-short}", "1000", "5000000", "1K – 5M")]
    [InlineData("en", "{min, numberRange, max, ::scientific}", "1000", "5000", "1E3 – 5E3")]
    [InlineData("en", "{min, numberRange, max, ::ordinal}", "4", "5", "4th – 5th")]
    // One-character symbols stay on both numbers
    [InlineData("en", "{min, numberRange, max, ::currency/EUR}", "3", "5", "€3.00 – €5.00")]
    [InlineData("en", "{min, numberRange, max, ::percent}", "3", "5", "3% – 5%")]
    [InlineData("ja", "{min, numberRange, max, ::currency/JPY}", "300", "500", "￥300 ～ ￥500")]
    // Longer shared affixes and units are written once
    [InlineData("de", "{min, numberRange, max, ::currency/EUR}", "3", "5", "3,00–5,00 €")]
    [InlineData("es", "{min, numberRange, max, ::currency/EUR}", "3", "5", "3,00-5,00 €")]
    [InlineData("de", "{min, numberRange, max, ::percent}", "3", "5", "3–5 %")]
    [InlineData("en", "{min, numberRange, max, ::compact-long}", "1000", "5000", "1–5 thousand")]
    [InlineData("en", "{min, numberRange, max, ::unit/kilometer}", "3", "5", "3–5 km")]
    [InlineData("en", "{min, numberRange, max, ::unit/kilometer per-measure-unit/hour}", "3", "5", "3–5 km/h")]
    [InlineData("en", "{min, numberRange, max, ::unit/kilometer unit-width-full-name}", "2", "5", "2–5 kilometers")]
    [InlineData("en", "{min, numberRange, max, ::currency/USD unit-width-full-name}", "3", "5", "3.00–5.00 US dollars")]
    // A shared unit takes the plural form of the range from CLDR plural ranges
    [InlineData("en", "{min, numberRange, max, ::unit/kilometer unit-width-full-name}", "1", "5", "1–5 kilometers")]
    [InlineData("en", "{min, numberRange, max, ::unit/kilometer unit-width-full-name}", "0", "1", "0–1 kilometers")]
    [InlineData("ru", "{min, numberRange, max, ::unit/kilometer unit-width-full-name}", "1", "2", "1–2 километра")]
    [InlineData("ru", "{min, numberRange, max, ::unit/kilometer unit-width-full-name}", "1", "5", "1–5 километров")]
    [InlineData("ru", "{min, numberRange, max, ::unit/kilometer unit-width-full-name}", "2", "21", "2–21 километр")]
    [InlineData("fr", "{min, numberRange, max, ::unit/kilometer unit-width-full-name}", "0", "1", "0–1 kilomètre")]
    [InlineData("en", "{min, numberRange, max, ::unit/kilometer per-measure-unit/hour unit-width-full-name}", "1", "5", "1–5 kilometers per hour")]
    [InlineData("ru", "{min, numberRange, max, ::currency/RUB unit-width-full-name precision-integer}", "1", "3", "1–3 российских рубля")]
    // Numbers that are equal after rounding are one number with the approximately sign where the sign goes
    [InlineData("en", "{min, numberRange, max}", "5", "5", "~5")]
    [InlineData("en", "{min, numberRange, max}", "4.6", "5", "~5")]
    [InlineData("en", "{min, numberRange, max, ::.0}", "4.6", "5", "4.6–5.0")]
    [InlineData("en", "{min, numberRange, max}", "-5", "-5", "~-5")]
    [InlineData("en", "{min, numberRange, max, ::sign-always}", "5", "5", "~+5")]
    [InlineData("en", "{min, numberRange, max, ::currency/USD}", "-5", "-5", "~-$5.00")]
    [InlineData("de", "{min, numberRange, max, ::currency/EUR}", "5", "5", "≈5,00 €")]
    [InlineData("en", "{min, numberRange, max, ::percent}", "5", "5", "~5%")]
    [InlineData("en", "{min, numberRange, max, ::unit/kilometer}", "5", "5", "~5 km")]
    [InlineData("en", "{min, numberRange, max, ::compact-short}", "1000", "1040", "~1K")]
    [InlineData("en", "{min, numberRange, max, ::compact-short}", "1000", "1000000", "1K – 1M")]
    [InlineData("fr", "{min, numberRange, max}", "5", "5", "≃5")]
    [InlineData("ja", "{min, numberRange, max}", "5", "5", "約5")]
    public void NumberRanges(string locale, string pattern, string min, string max, string expected)
    {
        var formatter = new MessageFormatter(locale);
        var result = formatter.FormatMessage(pattern, new Dictionary<string, object?> { { "min", min }, { "max", max } });
        Assert.Equal(expected, result.Replace('\u00A0', ' ').Replace('\u202F', ' '));
    }
}
