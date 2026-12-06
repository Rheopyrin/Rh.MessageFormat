using System;
using System.Collections.Generic;
using System.Globalization;
using Xunit;

namespace Rh.MessageFormat.Tests.Formatting;

/// <summary>
/// Date ranges that follow ICU's DateIntervalFormat, checked against the bundled CLDR data.
/// </summary>
public class IcuDateRangeComplianceTests
{
    private static string Format(string locale, string pattern, string start, string end)
    {
        var formatter = new MessageFormatter(locale);
        var result = formatter.FormatMessage(pattern, new Dictionary<string, object?>
        {
            { "a", DateTime.Parse(start, CultureInfo.InvariantCulture) },
            { "b", DateTime.Parse(end, CultureInfo.InvariantCulture) }
        });

        // CLDR uses thin and no-break spaces; compare them as plain spaces
        return result.Replace(' ', ' ').Replace(' ', ' ').Replace(' ', ' ');
    }

    [Theory]
    // 12-hour skeletons pick the 'a' or 'h' pattern, so AM/PM is shown
    [InlineData("en", "::hm", "2024-01-05T10:00", "2024-01-05T14:30", "10:00 AM – 2:30 PM")]
    [InlineData("en", "::hm", "2024-01-05T10:00", "2024-01-05T11:30", "10:00 – 11:30 AM")]
    [InlineData("en", "::hm", "2024-01-05T10:00", "2024-01-05T10:30", "10:00 – 10:30 AM")]
    [InlineData("en", "::h", "2024-01-05T10:00", "2024-01-05T14:30", "10 AM – 2 PM")]
    [InlineData("en", "::jm", "2024-01-05T10:00", "2024-01-05T14:30", "10:00 AM – 2:30 PM")]
    [InlineData("en", "::Hm", "2024-01-05T10:00", "2024-01-05T14:30", "10:00 – 14:30")]
    [InlineData("de", "::Hm", "2024-01-05T10:00", "2024-01-05T14:30", "10:00–14:30 Uhr")]
    // A time-only skeleton shows the dates when the days differ
    [InlineData("en", "::hm", "2024-01-05T22:00", "2024-01-06T01:30", "1/5/2024, 10:00 PM – 1/6/2024, 1:30 AM")]
    public void Times(string locale, string skeleton, string start, string end, string expected)
    {
        Assert.Equal(expected, Format(locale, "{a, daterange, b, " + skeleton + "}", start, end));
    }

    [Theory]
    // Dates that differ only in fields the skeleton does not show are one date
    [InlineData("en", "::yMMMd", "2024-01-05T10:00", "2024-01-05T14:30", "Jan 5, 2024")]
    [InlineData("en", "::yMMM", "2024-01-05T10:00", "2024-01-20T14:30", "Jan 2024")]
    [InlineData("en", "::hm", "2024-01-05T10:00:00", "2024-01-05T10:00:30", "10:00 AM")]
    [InlineData("en", "short", "2024-01-05T10:00", "2024-01-05T14:30", "1/5/2024")]
    public void SameDay_Collapses(string locale, string style, string start, string end, string expected)
    {
        Assert.Equal(expected, Format(locale, "{a, daterange, b, " + style + "}", start, end));
    }

    [Theory]
    [InlineData("en", "::yMMMd", "2024-01-05", "2024-01-10", "Jan 5 – 10, 2024")]
    [InlineData("en", "::yMMMd", "2024-01-05", "2024-02-10", "Jan 5 – Feb 10, 2024")]
    [InlineData("en", "::yMMMEd", "2024-01-05", "2024-01-10", "Fri, Jan 5 – Wed, Jan 10, 2024")]
    [InlineData("en", "::GyMMMd", "2024-01-05", "2024-01-10", "Jan 5 – 10, 2024 AD")]
    [InlineData("es", "::yMMMd", "2024-01-05", "2024-02-10", "5 ene – 10 feb 2024")]
    public void Dates(string locale, string skeleton, string start, string end, string expected)
    {
        Assert.Equal(expected, Format(locale, "{a, daterange, b, " + skeleton + "}", start, end));
    }

    [Fact]
    public void Digits_FollowTheLocale()
    {
        var result = Format("fa", "{a, daterange, b, ::yMd}", "2024-01-05", "2024-01-10");
        Assert.DoesNotMatch("[0-9]", result);
        Assert.Contains("۱۴۰۲", result);
    }
}
