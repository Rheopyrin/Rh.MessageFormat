using System;
using System.Collections.Generic;
using Xunit;

namespace Rh.MessageFormat.Tests.E2E;

/// <summary>
/// End-to-end tests for the optional CLDR data packages (Units, Lists, RelativeTime, DateRange)
/// through the real CldrDataProvider. The test project references these packages without using
/// any of their types, like an application that only adds the package references, so these tests
/// also cover that the packages register themselves without any configuration.
/// </summary>
public class OptionalCldrPackagesE2ETests
{
    private static string Format(string locale, string message, object? value, object? end = null) =>
        new MessageFormatter(locale).FormatMessage(message, new Dictionary<string, object?>
        {
            ["n"] = value,
            ["end"] = end
        });

    [Theory]
    [InlineData("en", "{n, number, ::unit/meter}", 5, "5 m")]
    [InlineData("en", "{n, number, ::unit/meter unit-width-full-name}", 5, "5 meters")]
    [InlineData("en", "{n, number, ::unit/meter unit-width-full-name}", 1, "1 meter")]
    [InlineData("ru", "{n, number, ::unit/meter unit-width-full-name}", 5, "5 метров")]
    [InlineData("en-GB", "{n, number, ::unit/kilometer unit-width-full-name}", 2, "2 kilometres")]
    public void Units_UseUnitsPackageData(string locale, string message, double value, string expected)
    {
        Assert.Equal(expected, Format(locale, message, value));
    }

    [Fact]
    public void Units_PluralFormFollowsFormattedNumber()
    {
        // "1.00" has visible fraction digits (v = 2), so English uses "other"
        Assert.Equal("1.00 meters", Format("en", "{n, number, ::unit/meter unit-width-full-name .00}", 1));
    }

    [Fact]
    public void Lists_UseListsPackageData()
    {
        Assert.Equal("a, b и c", Format("ru", "{n, list}", new[] { "a", "b", "c" }));
    }

    [Fact]
    public void RelativeTime_UsesRelativeTimePackageData()
    {
        Assert.Equal("через 3 дня", Format("ru", "{n, relativeTime, day}", 3));
    }

    [Fact]
    public void DateRange_UsesDateRangePackageData()
    {
        var result = Format("en", "{n, daterange, end, ::yMMMd}", new DateTime(2026, 6, 15), new DateTime(2026, 6, 20));

        Assert.Equal("Jun 15 – 20, 2026", result);
    }

    // ICU: the start date covers the pattern up to the first repeated field; month names come from CLDR.
    // CLDR 48 separates the dates with an en dash, CLDR 49 with an em dash.
    [Theory]
    [InlineData(6, 20, "15\u201420 июн. 2026\u202Fг.")]
    [InlineData(7, 20, "15 июн. \u2014 20 июл. 2026\u202Fг.")]
    public void DateRange_Russian_UsesCldrIntervalPatternAndMonthNames(int endMonth, int endDay, string expected)
    {
        var result = Format("ru", "{n, daterange, end, ::yMMMd}", new DateTime(2026, 6, 15), new DateTime(2026, endMonth, endDay));

        Assert.Equal(expected, result.Replace('\u2013', '\u2014'));
    }

    // CLDR month names are Gregorian: a culture with another calendar keeps its own month names
    [Fact]
    public void DateRange_NonGregorianCalendar_KeepsCultureMonthNames()
    {
        var start = new DateTime(2026, 6, 15);
        var end = new DateTime(2026, 7, 20);
        var culture = new System.Globalization.CultureInfo("ar-SA");

        // ar-SA defaults to the Um Al-Qura calendar with NLS (Windows) and macOS ICU data,
        // but to the Gregorian calendar with the ICU data of some Linux distributions
        if (culture.DateTimeFormat.Calendar is System.Globalization.GregorianCalendar)
        {
            return;
        }

        var result = Format("ar-SA", "{n, daterange, end, ::yMMMd}", start, end);

        Assert.Contains(culture.DateTimeFormat.GetAbbreviatedMonthName(culture.DateTimeFormat.Calendar.GetMonth(start)), result);
    }
}
