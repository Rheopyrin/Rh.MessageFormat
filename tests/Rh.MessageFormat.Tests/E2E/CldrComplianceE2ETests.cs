using System;
using System.Collections.Generic;
using Rh.MessageFormat.CldrData.Services;
using Rh.MessageFormat.Options;
using Xunit;

namespace Rh.MessageFormat.Tests.E2E;

/// <summary>
/// Formatting with the generated CLDR 49 data, as ICU formats it: spellout, plurals, date skeletons, weeks,
/// locale fallback, regional variants and the optional packages. Expected values were checked against ICU 77.
/// </summary>
public class CldrComplianceE2ETests
{
    private const string Nnbsp = " ";
    private const string SoftHyphen = "­";

    private static readonly CldrDataProvider Provider = new CldrDataProvider()
        .UseSpellout()
        .UseUnits()
        .UseLists()
        .UseRelativeTime()
        .UseDateRange();

    private static string Format(string locale, string pattern, object? value)
    {
        var formatter = new MessageFormatter(locale, new MessageFormatterOptions { CldrDataProvider = Provider });
        return formatter.FormatMessage(pattern, new Dictionary<string, object?> { ["n"] = value });
    }

    #region Spellout

    [Theory]
    [InlineData("uk", 5.3, "пʼять цілих три десятих")]
    [InlineData("ko", 1.5, "일점오")]
    public void Spellout_FractionRules_FormatInsteadOfThrowing(string locale, double value, string expected)
    {
        Assert.Equal(expected, Format(locale, "{n, spellout}", value));
    }

    [Fact]
    public void Spellout_Ewe_FractionRules_WriteWords()
    {
        var result = Format("ee", "{n, spellout}", 2.5);

        Assert.DoesNotContain("2", result);
        Assert.NotEmpty(result);
    }

    [Theory]
    [InlineData("en", -5, "minus five")]
    [InlineData("zh", 20, "二十")]
    [InlineData("ru", 5000, "пять тысяч")]
    [InlineData("fr", 80, "quatre-vingts")]
    [InlineData("fr", 71, "soixante-et-onze")]
    public void Spellout_Rbnf_FormatsAsIcu(string locale, long value, string expected)
    {
        Assert.Equal(expected, Format(locale, "{n, spellout}", value));
    }

    [Fact]
    public void Spellout_German_UsesDefaultRuleSet()
    {
        Assert.Equal("einundzwanzig", Format("de", "{n, spellout}", 21).Replace(SoftHyphen, string.Empty));
    }

    [Fact]
    public void Spellout_German_LargeNumber_IsWords()
    {
        Assert.Equal("zwei Millionen", Format("de", "{n, spellout}", 2000000).Replace(SoftHyphen, string.Empty));
    }

    [Fact]
    public void Spellout_Verbose_KeepsTextAfterApostrophe()
    {
        Assert.Equal("one hundred and one", Format("en", "{n, spellout, verbose}", 101));
    }

    [Fact]
    public void Spellout_Year_UsesYearRules()
    {
        Assert.Equal("nineteen ninety-nine", Format("en", "{n, spellout, year}", 1999));
    }

    #endregion

    #region Plurals

    [Fact]
    public void Plural_NegativeOne_IsOne()
    {
        Assert.Equal("-1 item", Format("en", "{n, plural, one {# item} other {# items}}", -1));
    }

    [Fact]
    public void Plural_NegativeRussian_UsesAbsoluteValue()
    {
        Assert.Equal("one", Format("ru", "{n, plural, one {one} few {few} many {many} other {other}}", -21));
    }

    [Fact]
    public void Plural_LithuanianFraction_IsMany()
    {
        Assert.Equal("many", Format("lt", "{n, plural, one {one} few {few} many {many} other {other}}", 2.5));
    }

    [Fact]
    public void Plural_HugeNumber_DoesNotThrow()
    {
        Assert.Equal("other", Format("en", "{n, plural, one {one} other {other}}", 1.5e21));
    }

    [Fact]
    public void Plural_HashInArgumentValue_IsNotReplaced()
    {
        var formatter = new MessageFormatter("en", new MessageFormatterOptions { CldrDataProvider = Provider });
        var args = new Dictionary<string, object?> { ["n"] = 3, ["s"] = "#tag" };

        Assert.Equal("3 #tag", formatter.FormatMessage("{n, plural, other {# {s}}}", args));
    }

    #endregion

    #region HTML

    [Fact]
    public void FormatHtmlMessage_FormatsNumbersDatesAndEscapesText()
    {
        var formatter = new MessageFormatter("en", new MessageFormatterOptions { CldrDataProvider = Provider });
        var args = new Dictionary<string, object?>
        {
            ["n"] = 1234,
            ["d"] = new DateTime(2024, 1, 15),
            ["s"] = "O'Brien <x>"
        };

        var result = formatter.FormatHtmlMessage("<b>{n, number}</b> {d, date, short} {s}", args);

        Assert.Equal("<b>1,234</b> 1/15/24 O&#39;Brien &lt;x&gt;", result);
    }

    #endregion

    #region Date skeletons

    [Theory]
    [InlineData("en", "yMMMd", "2024-01-15T13:05:07", "Jan 15, 2024")]
    [InlineData("en", "yMd", "2024-01-15T13:05:07", "1/15/2024")]
    [InlineData("de", "yMMMd", "2024-01-15T13:05:07", "15. Jan. 2024")]
    [InlineData("ja", "yMMMd", "2024-01-15T13:05:07", "2024年1月15日")]
    [InlineData("de", "jm", "2024-01-15T13:05:07", "13:05")]
    [InlineData("en-GB", "jm", "2024-01-15T13:05:07", "13:05")]
    [InlineData("es-AR", "jm", "2024-01-15T13:05:07", "13:05")]
    [InlineData("en", "Hm", "2024-01-15T13:05:07", "13:05")]
    [InlineData("en", "k", "2024-01-15T13:05:07", "13")]
    [InlineData("en", "Hmss", "2024-01-15T13:05:07", "13:05:07")]
    [InlineData("en", "EEEE", "2024-01-15T13:05:07", "Monday")]
    [InlineData("en", "EEEEE", "2024-01-15T13:05:07", "M")]
    [InlineData("en", "MMMMM", "2024-01-15T13:05:07", "J")]
    [InlineData("en", "MMMMd", "2024-01-15T13:05:07", "January 15")]
    [InlineData("en", "yMMMMEEEEd", "2024-01-15T13:05:07", "Monday, January 15, 2024")]
    [InlineData("ru", "yMMMMd", "2024-01-15T13:05:07", "15 января 2024 г.")]
    [InlineData("ru", "LLLL", "2024-01-15T13:05:07", "январь")]
    [InlineData("en", "Bh", "2024-01-15T22:00:00", "10 at night")]
    [InlineData("en", "Bhm", "2024-01-15T13:05:07", "1:05 in the afternoon")]
    [InlineData("en", "GGGGy", "2024-01-15T13:05:07", "2024 Anno Domini")]
    [InlineData("en", "QQQ", "2024-05-15T00:00:00", "Q2")]
    [InlineData("en", "yQQQQ", "2024-05-15T00:00:00", "2nd quarter 2024")]
    [InlineData("en", "D", "2024-02-15T00:00:00", "46")]
    [InlineData("zh-TW", "MMMM", "2024-01-15T00:00:00", "1月")]
    [InlineData("zh", "MMMM", "2024-01-15T00:00:00", "一月")]
    [InlineData("sr-Latn", "MMMM", "2024-01-15T00:00:00", "januar")]
    [InlineData("sr", "MMMM", "2024-01-15T00:00:00", "јануар")]
    public void DateSkeleton_UsesAvailableFormats(string locale, string skeleton, string date, string expected)
    {
        var value = DateTime.Parse(date, System.Globalization.CultureInfo.InvariantCulture);

        var result = Format(locale, "{n, date, ::" + skeleton + "}", value);

        Assert.Equal(expected, result.Replace(Nnbsp, " "));
    }

    [Theory]
    [InlineData("jm", "1:05 PM")]
    [InlineData("Cm", "1:05 PM")]
    [InlineData("yMMMdjm", "Jan 15, 2024, 1:05 PM")]
    [InlineData("yMMMMEEEEdjm", "Monday, January 15, 2024, 1:05 PM")]
    public void DateSkeleton_English_TwelveHourClock(string skeleton, string expected)
    {
        var result = Format("en", "{n, date, ::" + skeleton + "}", new DateTime(2024, 1, 15, 13, 5, 0));

        Assert.Equal(expected, result.Replace(Nnbsp, " "));
    }

    [Fact]
    public void DateSkeleton_Noon_UsesDayPeriodName()
    {
        var result = Format("en", "{n, date, ::bhm}", new DateTime(2024, 1, 15, 12, 0, 0));

        Assert.Equal("12:00 noon", result.Replace(Nnbsp, " "));
    }

    [Fact]
    public void DateSkeleton_FractionalSeconds_AreAppendedToSeconds()
    {
        var result = Format("en", "{n, date, ::HmsSSS}", new DateTime(2024, 1, 15, 13, 5, 7, 123));

        Assert.Equal("13:05:07.123", result);
    }

    [Theory]
    [InlineData("ar-EG", "١٥‏/١‏/٢٠٢٤")]
    [InlineData("fa", "۲۰۲۴/۱/۱۵")]
    public void DateSkeleton_UsesLocaleDigits(string locale, string expected)
    {
        Assert.Equal(expected, Format(locale, "{n, date, ::yMd}", new DateTime(2024, 1, 15)));
    }

    [Theory]
    [InlineData("XXX", "+01:00")]
    [InlineData("ZZZZZ", "+01:00")]
    [InlineData("Z", "+0100")]
    [InlineData("O", "GMT+1")]
    [InlineData("OOOO", "GMT+01:00")]
    public void DateSkeleton_TimeZone_UsesOffsetOfValue(string skeleton, string expected)
    {
        var value = new DateTimeOffset(2024, 1, 15, 13, 5, 0, TimeSpan.FromHours(1));

        Assert.Equal(expected, Format("en", "{n, date, ::" + skeleton + "}", value));
    }

    [Fact]
    public void DateSkeleton_LocalDateTime_UsesLocalOffset()
    {
        var value = new DateTime(2024, 7, 15, 13, 5, 0, DateTimeKind.Local);
        var offset = TimeZoneInfo.Local.GetUtcOffset(value);
        var expected = offset == TimeSpan.Zero
            ? "Z"
            : (offset < TimeSpan.Zero ? "-" : "+") + offset.Duration().ToString(@"hh\:mm");

        Assert.Equal(expected, Format("en", "{n, date, ::XXX}", value));
        Assert.Equal("Z", Format("en", "{n, date, ::XXX}", value.ToUniversalTime()));
    }

    [Fact]
    public void DateSkeleton_UtcTimeZone_IsZ()
    {
        var value = new DateTimeOffset(2024, 1, 15, 13, 5, 0, TimeSpan.Zero);

        Assert.Equal("Z", Format("en", "{n, date, ::XXX}", value));
    }

    [Fact]
    public void DateStyles_UseCldrPatterns()
    {
        var value = new DateTime(2024, 1, 15, 13, 5, 7);

        Assert.Equal("1/15/24", Format("en", "{n, date, short}", value));
        Assert.Equal("Monday, January 15, 2024", Format("en", "{n, date, full}", value));
        Assert.Equal("1:05 PM", Format("en", "{n, time, short}", value).Replace(Nnbsp, " "));
        Assert.Equal("1/15/24, 1:05 PM", Format("en", "{n, datetime, short}", value).Replace(Nnbsp, " "));
        Assert.Equal("15.01.2024, 13:05:07", Format("de", "{n, datetime, medium}", value));
    }

    [Fact]
    public void DateStyles_QuotedText_IsKept()
    {
        Assert.Equal("2024. gada 15. janvāris", Format("lv", "{n, date, long}", new DateTime(2024, 1, 15)));
    }

    #endregion

    #region Weeks

    [Theory]
    [InlineData("en", 2024, 12, 29, "1")]
    [InlineData("de", 2024, 12, 29, "52")]
    [InlineData("de", 2024, 12, 31, "1")]
    [InlineData("de", 2021, 1, 1, "53")]
    [InlineData("en", 2021, 1, 1, "1")]
    public void WeekOfYear_FollowsRegionWeekData(string locale, int year, int month, int day, string expected)
    {
        Assert.Equal(expected, Format(locale, "{n, date, ::w}", new DateTime(year, month, day)));
    }

    [Fact]
    public void WeekOfYear_WithYear_UsesWeekYear()
    {
        Assert.Equal("week 1 of 2025", Format("en", "{n, date, ::yw}", new DateTime(2024, 12, 29)));
    }

    [Theory]
    [InlineData("en", "1")]
    [InlineData("de", "7")]
    public void LocalDayOfWeek_CountsFromRegionFirstDay(string locale, string expected)
    {
        // 2024-01-14 is a Sunday: the first day in the US, the seventh in Germany
        Assert.Equal(expected, Format(locale, "{n, date, ::e}", new DateTime(2024, 1, 14)));
    }

    #endregion

    #region Locale fallback and regional variants

    [Theory]
    [InlineData("en_GB", "15/01/2024")]
    [InlineData("en-AU", "15/1/24")]
    public void LocaleFallback_RegionalEnglish_UsesItsOwnData(string locale, string expected)
    {
        Assert.Equal(expected, Format(locale, "{n, date, short}", new DateTime(2024, 1, 15)));
    }

    [Fact]
    public void LocaleFallback_TraditionalChinese_NeverUsesSimplified()
    {
        var candidates = CldrLocaleFallback.GetCandidates("zh_TW");

        Assert.Equal(new[] { "zh-Hant-TW", "zh-Hant" }, candidates);
    }

    [Fact]
    public void LocaleFallback_EnglishAustralia_GoesThroughWorldEnglish()
    {
        Assert.Equal(new[] { "en-AU", "en-001", "en" }, CldrLocaleFallback.GetCandidates("en-AU"));
    }

    [Fact]
    public void RegionalVariant_KeepsOwnCurrencySymbol()
    {
        Assert.EndsWith("FC", Format("fr-CD", "{n, number, ::currency/CDF}", 5));
        Assert.EndsWith("CDF", Format("fr", "{n, number, ::currency/CDF}", 5));
    }

    #endregion

    #region Reused buffers

    [Fact]
    public void NumberingSystem_OutsideTheBmp_WritesSurrogatePairs()
    {
        Assert.Equal("\U0001E951,\U0001E952\U0001E953\U0001E954.\U0001E955",
            Format("en", "{n, number, ::numbering-system/adlm}", 1234.5));
    }

    [Fact]
    public void List_FourItems_UsesStartMiddleAndEndPatterns()
    {
        var formatter = new MessageFormatter("en", new MessageFormatterOptions { CldrDataProvider = Provider });
        var args = new Dictionary<string, object?> { ["l"] = new[] { "a", "b", "c", "d" } };

        Assert.Equal("a, b, c, and d", formatter.FormatMessage("{l, list}", args));
    }

    [Theory]
    [InlineData("{n, duration}", 3725, "1 hour, 2 minutes, 5 seconds")]
    [InlineData("{n, duration, timer}", 3725, "1:02:05")]
    [InlineData("{n, duration, timer}", -3600, "-1:00:00")]
    [InlineData("{n, duration, timer}", 360000, "100:00:00")]
    public void Duration_FormatsUnitsAndTimer(string pattern, int seconds, string expected)
    {
        Assert.Equal(expected, Format("en", pattern, seconds));
    }

    [Fact]
    public void NumberRange_RepeatedCalls_KeepBothValues()
    {
        var formatter = new MessageFormatter("en", new MessageFormatterOptions { CldrDataProvider = Provider });
        var args = new Dictionary<string, object?> { ["a"] = 3, ["b"] = 5 };

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal("3–5 km", formatter.FormatMessage("{a, numberRange, b, ::unit/kilometer}", args));
            Assert.Equal("1,234.5", formatter.FormatMessage("{a, number}", new Dictionary<string, object?> { ["a"] = 1234.5 }));
        }
    }

    #endregion

    #region Optional packages

    [Fact]
    public void UseExtensions_ReturnTheSameProvider()
    {
        var provider = new CldrDataProvider();

        Assert.Same(provider, provider.UseSpellout());
        Assert.Same(provider, provider.UseUnits());
        Assert.Same(provider, provider.UseLists());
        Assert.Same(provider, provider.UseRelativeTime());
        Assert.Same(provider, provider.UseDateRange());
    }

    [Fact]
    public void UseExtensions_RegisterPackages()
    {
        Assert.Equal("twenty-one", Format("en", "{n, spellout}", 21));
        Assert.Equal("5 kilometers", Format("en", "{n, number, ::unit/kilometer unit-width-full-name}", 5));
    }

    #endregion
}
