using System.Collections.Generic;
using Xunit;

namespace Rh.MessageFormat.Tests.Formatting;

/// <summary>
/// Unit and list formatting that follows ICU, checked against the bundled CLDR data.
/// </summary>
public class IcuUnitsAndListsComplianceTests
{
    private static string Format(string locale, string pattern, object value)
    {
        var formatter = new MessageFormatter(locale);
        var result = formatter.FormatMessage(pattern, new Dictionary<string, object?> { { "n", value } });
        return result.Replace(' ', ' ').Replace(' ', ' ');
    }

    [Theory]
    // Short names resolve in every CLDR category, including the power units
    [InlineData("en", "::unit/percent", "5", "5%")]
    [InlineData("en", "::unit/watt", "5", "5 W")]
    [InlineData("en", "::unit/horsepower unit-width-full-name", "5", "5 horsepower")]
    [InlineData("en", "::unit/kilowatt-hour", "5", "5 kWh")]
    [InlineData("en", "::measure-unit/power-kilowatt", "5", "5 kW")]
    [InlineData("en", "::measure-unit/length-meter .0", "1", "1.0 m")]
    // per-measure-unit
    [InlineData("en", "::unit/kilometer per-measure-unit/hour", "12", "12 km/h")]
    [InlineData("en", "::unit/liter per-measure-unit/hour", "12", "12 L/h")]
    [InlineData("en", "::unit/liter per-measure-unit/hour unit-width-full-name", "1", "1 liter per hour")]
    [InlineData("en", "::unit/kilogram per-measure-unit/square-meter", "3", "3 kg/m²")]
    [InlineData("en", "::unit/meter per-measure-unit/fortnight", "5", "5 m/fw")]
    [InlineData("de", "::unit/kilometer per-measure-unit/hour unit-width-full-name", "5", "5 Kilometer pro Stunde")]
    public void Units(string locale, string skeleton, string value, string expected)
    {
        Assert.Equal(expected, Format(locale, "{n, number, " + skeleton + "}", value));
    }

    [Theory]
    // CLDR patterns as they are: ICU's contextual Spanish and Hebrew connectors are not applied
    [InlineData("es", "{n, list}", new[] { "Juan", "Isabel" }, "Juan y Isabel")]
    [InlineData("es", "{n, list}", new[] { "a", "b", "c" }, "a, b y c")]
    [InlineData("es", "{n, list, disjunction}", new[] { "siete", "ocho" }, "siete o ocho")]
    [InlineData("he", "{n, list}", new[] { "אבא", "אמא" }, "אבא ואמא")]
    [InlineData("en", "{n, list}", new[] { "a", "b", "c" }, "a, b, and c")]
    [InlineData("en", "{n, list, disjunction}", new[] { "a", "b", "c", "d" }, "a, b, c, or d")]
    [InlineData("ja", "{n, list}", new[] { "a", "b", "c" }, "a、b、c")]
    public void Lists(string locale, string pattern, string[] items, string expected)
    {
        Assert.Equal(expected, Format(locale, pattern, items));
    }

    [Theory]
    [InlineData("en", "{n, relativeTime, day long auto}", "-1", "yesterday")]
    [InlineData("en", "{n, relativeTime, day long auto}", "-2", "2 days ago")]
    [InlineData("de", "{n, relativeTime, day long auto}", "-2", "vorgestern")]
    [InlineData("de", "{n, relativeTime, day long auto}", "2", "übermorgen")]
    [InlineData("en", "{n, relativeTime, day}", "1000", "in 1,000 days")]
    [InlineData("de", "{n, relativeTime, day}", "1234.5", "in 1.234,5 Tagen")]
    [InlineData("en", "{n, relativeTime, hour}", "1.5", "in 1.5 hours")]
    [InlineData("fa", "{n, relativeTime, day}", "5", "۵ روز دیگر")]
    public void RelativeTime(string locale, string pattern, string value, string expected)
    {
        Assert.Equal(expected, Format(locale, pattern, value));
    }

    [Fact]
    public void RelativeTime_NegativeZero_IsPast()
    {
        Assert.Equal("0 days ago", Format("en", "{n, relativeTime, day}", -0.0));
    }

    [Theory]
    [InlineData("en", 3661L, "1 hour, 1 minute, 1 second")]
    [InlineData("en", -3661L, "-1 hour, 1 minute, 1 second")]
    [InlineData("de", 3661L, "1 Stunde, 1 Minute und 1 Sekunde")]
    [InlineData("en", 0L, "0 seconds")]
    public void Durations(string locale, long seconds, string expected)
    {
        Assert.Equal(expected, Format(locale, "{n, duration}", seconds));
    }
}
