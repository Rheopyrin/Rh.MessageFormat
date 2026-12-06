using System;
using System.Collections.Generic;
using Rh.MessageFormat.Tests.Mocks;
using Xunit;

namespace Rh.MessageFormat.Tests.Ast;

/// <summary>
/// Tests for ICU skeleton support (number and datetime).
/// </summary>
public class SkeletonTests
{
    private readonly MessageFormatter _formatter = new("en", TestOptions.WithEnglish());

    #region Number Skeleton Tests

    [Fact]
    public void NumberSkeleton_Percent()
    {
        var args = new Dictionary<string, object?> { { "n", 0.5 } };

        var result = _formatter.FormatMessage("{n, number, ::percent}", args);

        // As in ICU, ::percent does not multiply the value
        Assert.Equal("0.5%", result);
    }

    [Fact]
    public void NumberSkeleton_PercentWithConciseSyntax()
    {
        var args = new Dictionary<string, object?> { { "n", 75 } };

        var result = _formatter.FormatMessage("{n, number, ::%}", args);

        Assert.Equal("75%", result);
    }

    [Fact]
    public void NumberSkeleton_Currency()
    {
        var args = new Dictionary<string, object?> { { "n", 99.99 } };

        var result = _formatter.FormatMessage("{n, number, ::currency/USD}", args);

        Assert.Contains("$", result);
        Assert.Contains("99.99", result);
    }

    [Fact]
    public void NumberSkeleton_CurrencyEUR()
    {
        var args = new Dictionary<string, object?> { { "n", 50.00 } };

        var result = _formatter.FormatMessage("{n, number, ::currency/EUR}", args);

        Assert.Contains("\u20AC", result); // Euro sign
    }

    [Fact]
    public void NumberSkeleton_CompactShort()
    {
        var args = new Dictionary<string, object?> { { "n", 1500 } };

        var result = _formatter.FormatMessage("{n, number, ::compact-short}", args);

        Assert.Contains("K", result);
    }

    [Fact]
    public void NumberSkeleton_CompactShortConcise()
    {
        var args = new Dictionary<string, object?> { { "n", 2500000 } };

        var result = _formatter.FormatMessage("{n, number, ::K}", args);

        Assert.Contains("M", result);
    }

    [Fact]
    public void NumberSkeleton_CompactLong()
    {
        var args = new Dictionary<string, object?> { { "n", 1000000 } };

        var result = _formatter.FormatMessage("{n, number, ::compact-long}", args);

        Assert.Contains("million", result);
    }

    [Fact]
    public void NumberSkeleton_FractionDigits()
    {
        var args = new Dictionary<string, object?> { { "n", 3.14159 } };

        var result = _formatter.FormatMessage("{n, number, ::.00}", args);

        Assert.Equal("3.14", result);
    }

    [Fact]
    public void NumberSkeleton_FractionDigitsOptional()
    {
        var args = new Dictionary<string, object?> { { "n", 3.1 } };

        var result = _formatter.FormatMessage("{n, number, ::.0#}", args);

        Assert.Equal("3.1", result);

        args["n"] = 3.14;
        result = _formatter.FormatMessage("{n, number, ::.0#}", args);
        Assert.Equal("3.14", result);
    }

    [Fact]
    public void NumberSkeleton_Scale()
    {
        var args = new Dictionary<string, object?> { { "n", 0.5 } };

        var result = _formatter.FormatMessage("{n, number, ::scale/100}", args);

        Assert.Equal("50", result);
    }

    [Fact]
    public void NumberSkeleton_SignAlways()
    {
        var args = new Dictionary<string, object?> { { "n", 42 } };

        var result = _formatter.FormatMessage("{n, number, ::sign-always}", args);

        Assert.StartsWith("+", result);
    }

    [Fact]
    public void NumberSkeleton_SignAlwaysConcise()
    {
        var args = new Dictionary<string, object?> { { "n", 100 } };

        var result = _formatter.FormatMessage("{n, number, ::+!}", args);

        Assert.StartsWith("+", result);
    }

    [Fact]
    public void NumberSkeleton_GroupOff()
    {
        var args = new Dictionary<string, object?> { { "n", 1000000 } };

        var result = _formatter.FormatMessage("{n, number, ::group-off}", args);

        Assert.DoesNotContain(",", result);
    }

    [Fact]
    public void NumberSkeleton_Scientific()
    {
        var args = new Dictionary<string, object?> { { "n", 12345 } };

        var result = _formatter.FormatMessage("{n, number, ::scientific}", args);

        Assert.Contains("E", result);
    }

    [Fact]
    public void NumberSkeleton_CombinedOptions()
    {
        var args = new Dictionary<string, object?> { { "n", 0.1234 } };

        // Percent with 2 decimal places; %x100 multiplies by 100
        var result = _formatter.FormatMessage("{n, number, ::%x100 .00}", args);

        Assert.Equal("12.34%", result);
    }

    [Fact]
    public void NumberSkeleton_IntegerDigits()
    {
        var args = new Dictionary<string, object?> { { "n", 5 } };

        var result = _formatter.FormatMessage("{n, number, ::000}", args);

        Assert.Equal("005", result);
    }

    [Fact]
    public void NumberSkeleton_Engineering()
    {
        var args = new Dictionary<string, object?> { { "n", 12345 } };

        var result = _formatter.FormatMessage("{n, number, ::engineering}", args);

        // Engineering notation uses exponents that are multiples of 3
        Assert.Contains("E", result);
        Assert.True(result.Contains("E+3") || result.Contains("E3"),
            $"Expected engineering notation with E+3 but got: {result}");
    }

    [Fact]
    public void NumberSkeleton_Permille()
    {
        var args = new Dictionary<string, object?> { { "n", 0.5 } };

        var result = _formatter.FormatMessage("{n, number, ::permille}", args);

        Assert.Contains("0.5", result);
        Assert.Contains("\u2030", result); // Permille sign ‰
    }

    [Fact]
    public void NumberSkeleton_SignNever()
    {
        var args = new Dictionary<string, object?> { { "n", -42 } };

        var result = _formatter.FormatMessage("{n, number, ::sign-never}", args);

        Assert.DoesNotContain("-", result);
        Assert.Contains("42", result);
    }

    [Fact]
    public void NumberSkeleton_SignExceptZero_Positive()
    {
        var args = new Dictionary<string, object?> { { "n", 42 } };

        var result = _formatter.FormatMessage("{n, number, ::sign-except-zero}", args);

        Assert.StartsWith("+", result);
    }

    [Fact]
    public void NumberSkeleton_SignExceptZero_Zero()
    {
        var args = new Dictionary<string, object?> { { "n", 0 } };

        var result = _formatter.FormatMessage("{n, number, ::sign-except-zero}", args);

        Assert.DoesNotContain("+", result);
        Assert.DoesNotContain("-", result);
    }

    [Fact]
    public void NumberSkeleton_SignAccounting_Negative()
    {
        var args = new Dictionary<string, object?> { { "n", -100 } };

        var result = _formatter.FormatMessage("{n, number, ::sign-accounting}", args);

        // As in ICU, the accounting format applies to currencies; plain numbers keep the minus sign
        Assert.Equal("-100", result);
    }

    [Fact]
    public void NumberSkeleton_GroupMin2()
    {
        var args = new Dictionary<string, object?> { { "n", 1000 } };

        var result = _formatter.FormatMessage("{n, number, ::group-min2}", args);

        // Groups only when the first group has 2+ digits
        Assert.Equal("1000", result);
        Assert.Equal("10,000", _formatter.FormatMessage("{n, number, ::group-min2}", new Dictionary<string, object?> { { "n", 10000 } }));
    }

    [Fact]
    public void NumberSkeleton_UnitMeter()
    {
        var args = new Dictionary<string, object?> { { "n", 5 } };

        var result = _formatter.FormatMessage("{n, number, ::unit/meter}", args);

        Assert.Contains("5", result);
    }

    [Fact]
    public void NumberSkeleton_UnitWithWidthLong()
    {
        var args = new Dictionary<string, object?> { { "n", 5 } };

        var result = _formatter.FormatMessage("{n, number, ::unit/kilometer unit-width-full-name}", args);

        Assert.Contains("5", result);
    }

    [Fact]
    public void NumberSkeleton_IntegerWidth()
    {
        var args = new Dictionary<string, object?> { { "n", 42 } };

        var result = _formatter.FormatMessage("{n, number, ::integer-width/*0000 group-off}", args);

        Assert.Equal("0042", result);
    }

    [Fact]
    public void NumberSkeleton_ConciseGroupOff()
    {
        var args = new Dictionary<string, object?> { { "n", 1000000 } };

        var result = _formatter.FormatMessage("{n, number, ::,_}", args);

        Assert.DoesNotContain(",", result);
    }

    [Fact]
    public void NumberSkeleton_ConciseGroupAlways()
    {
        var args = new Dictionary<string, object?> { { "n", 1000 } };

        var result = _formatter.FormatMessage("{n, number, ::,!}", args);

        Assert.Contains(",", result);
    }

    #endregion

    #region DateTime Skeleton Tests

    [Fact]
    public void DateSkeleton_yMMMd()
    {
        var date = new DateTime(2026, 1, 15);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::yMMMd}", args);

        Assert.Contains("Jan", result);
        Assert.Contains("15", result);
        Assert.Contains("2026", result);
    }

    [Fact]
    public void DateSkeleton_yMMMMd()
    {
        var date = new DateTime(2026, 1, 15);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::yMMMMd}", args);

        Assert.Contains("January", result);
        Assert.Contains("15", result);
        Assert.Contains("2026", result);
    }

    [Fact]
    public void DateSkeleton_EEEE()
    {
        var date = new DateTime(2026, 1, 15); // Thursday
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::EEEE}", args);

        Assert.Equal("Thursday", result);
    }

    [Fact]
    public void DateSkeleton_EEE()
    {
        var date = new DateTime(2026, 1, 15); // Thursday
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::EEE}", args);

        Assert.Equal("Thu", result);
    }

    [Fact]
    public void TimeSkeleton_Hms()
    {
        var time = new DateTime(2026, 1, 15, 14, 30, 45);
        var args = new Dictionary<string, object?> { { "t", time } };

        var result = _formatter.FormatMessage("{t, time, ::Hms}", args);

        Assert.Equal("14:30:45", result);
    }

    [Fact]
    public void TimeSkeleton_hmmss()
    {
        var time = new DateTime(2026, 1, 15, 14, 30, 45);
        var args = new Dictionary<string, object?> { { "t", time } };

        var result = _formatter.FormatMessage("{t, time, ::hmmss}", args);

        Assert.Contains("2", result); // 2 PM
        Assert.Contains("30", result);
        Assert.Contains("45", result);
    }

    [Fact]
    public void TimeSkeleton_jmm()
    {
        var time = new DateTime(2026, 1, 15, 14, 30, 0);
        var args = new Dictionary<string, object?> { { "t", time } };

        // j is locale-aware (12h for en-US)
        var result = _formatter.FormatMessage("{t, time, ::jmm}", args);

        Assert.Contains("30", result);
    }

    [Fact]
    public void DateTimeSkeleton_yMdHms()
    {
        var dt = new DateTime(2026, 1, 15, 14, 30, 45);
        var args = new Dictionary<string, object?> { { "dt", dt } };

        var result = _formatter.FormatMessage("{dt, datetime, ::yMdHms}", args);

        Assert.Contains("2026", result);
        Assert.Contains("1", result);
        Assert.Contains("15", result);
        Assert.Contains("14", result);
        Assert.Contains("30", result);
        Assert.Contains("45", result);
    }

    [Fact]
    public void DateTimeSkeleton_FullDateWithTime()
    {
        var dt = new DateTime(2026, 1, 15, 14, 30, 0);
        var args = new Dictionary<string, object?> { { "dt", dt } };

        var result = _formatter.FormatMessage("{dt, datetime, ::EEEEyMMMMdHmm}", args);

        Assert.Contains("Thursday", result);
        Assert.Contains("January", result);
        Assert.Contains("14", result);
        Assert.Contains("30", result);
    }

    [Fact]
    public void DateSkeleton_Quarter_Abbreviated_Q1()
    {
        var date = new DateTime(2026, 1, 15);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::Q}", args);

        Assert.Equal("Q1", result);
    }

    [Fact]
    public void DateSkeleton_Quarter_Abbreviated_Q2()
    {
        var date = new DateTime(2026, 4, 15);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::Q}", args);

        Assert.Equal("Q2", result);
    }

    [Fact]
    public void DateSkeleton_Quarter_Abbreviated_Q3()
    {
        var date = new DateTime(2026, 7, 15);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::Q}", args);

        Assert.Equal("Q3", result);
    }

    [Fact]
    public void DateSkeleton_Quarter_Abbreviated_Q4()
    {
        var date = new DateTime(2026, 10, 15);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::Q}", args);

        Assert.Equal("Q4", result);
    }

    [Fact]
    public void DateSkeleton_Quarter_Wide()
    {
        var date = new DateTime(2026, 1, 15);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::QQQQ}", args);

        Assert.Equal("1st quarter", result);
    }

    [Fact]
    public void DateSkeleton_Quarter_Narrow()
    {
        var date = new DateTime(2026, 1, 15);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::QQQQQ}", args);

        Assert.Equal("1", result);
    }

    [Fact]
    public void DateSkeleton_StandaloneQuarter_Abbreviated()
    {
        var date = new DateTime(2026, 7, 15);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::q}", args);

        Assert.Equal("Q3", result);
    }

    [Fact]
    public void DateSkeleton_Quarter_BoundaryMarchEnd()
    {
        // March 31 should be Q1
        var date = new DateTime(2026, 3, 31);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::Q}", args);

        Assert.Equal("Q1", result);
    }

    [Fact]
    public void DateSkeleton_Quarter_BoundaryAprilStart()
    {
        // April 1 should be Q2
        var date = new DateTime(2026, 4, 1);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::Q}", args);

        Assert.Equal("Q2", result);
    }

    [Fact]
    public void DateSkeleton_Quarter_WithYear()
    {
        var date = new DateTime(2026, 7, 15);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::yQ}", args);

        Assert.Contains("2026", result);
        Assert.Contains("Q3", result);
    }

    [Fact]
    public void DateSkeleton_WeekOfYear_SingleW()
    {
        // 2026-01-15: ISO 8601 week 3 (Monday first, minDays 4)
        var date = new DateTime(2026, 1, 15);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::w}", args);

        Assert.Equal("3", result);
    }

    [Fact]
    public void DateSkeleton_WeekOfYear_DoubleW_Padded()
    {
        // 2026-01-15: ISO 8601 week 3, padded to 2 digits
        var date = new DateTime(2026, 1, 15);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::ww}", args);

        Assert.Equal("03", result);
    }

    [Fact]
    public void DateSkeleton_WeekOfYear_FirstWeekOfYear()
    {
        // 2026-01-01 is Thursday, which is in week 1 for ISO 8601
        var date = new DateTime(2026, 1, 1);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::w}", args);

        Assert.Equal("1", result);
    }

    [Fact]
    public void DateSkeleton_WeekOfYear_LastWeekOfYear()
    {
        // 2026-12-31 is Thursday, ISO 8601 week 53
        var date = new DateTime(2026, 12, 31);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::w}", args);

        Assert.Equal("53", result);
    }

    [Fact]
    public void DateSkeleton_WeekOfYear_WithYear()
    {
        var date = new DateTime(2026, 6, 15);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::yw}", args);

        Assert.Contains("2026", result);
        Assert.Contains("25", result); // Week 25 in June
    }

    [Fact]
    public void DateSkeleton_DayOfYear_SingleD()
    {
        var date = new DateTime(2026, 1, 15);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::D}", args);

        // Day 15 of January should be "15"
        Assert.Equal("15", result);
    }

    [Fact]
    public void DateSkeleton_DayOfYear_DoubleD_Padded()
    {
        var date = new DateTime(2026, 1, 5);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::DD}", args);

        // Day 5 of January with 2-digit padding should be "05"
        Assert.Equal("05", result);
    }

    [Fact]
    public void DateSkeleton_DayOfYear_TripleD_Padded()
    {
        var date = new DateTime(2026, 1, 5);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::DDD}", args);

        // Day 5 of January with 3-digit padding should be "005"
        Assert.Equal("005", result);
    }

    [Fact]
    public void DateSkeleton_DayOfYear_LastDayOfYear()
    {
        var date = new DateTime(2026, 12, 31);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::D}", args);

        // Day 365 of 2026 (non-leap year)
        Assert.Equal("365", result);
    }

    [Fact]
    public void DateSkeleton_DayOfYear_LeapYear()
    {
        var date = new DateTime(2024, 12, 31);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::D}", args);

        // Day 366 of 2024 (leap year)
        Assert.Equal("366", result);
    }

    [Fact]
    public void DateSkeleton_DayOfYear_WithOtherComponents()
    {
        var date = new DateTime(2026, 6, 15);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::yD}", args);

        // Day 166 of June 15, 2026
        Assert.Contains("2026", result);
        Assert.Contains("166", result);
    }

    [Fact]
    public void DateTimeSkeleton_DayOfYear_WithTime()
    {
        var dt = new DateTime(2026, 3, 1, 14, 30, 0);
        var args = new Dictionary<string, object?> { { "dt", dt } };

        var result = _formatter.FormatMessage("{dt, datetime, ::DHm}", args);

        // Day 60 of March 1, 2026 (non-leap year)
        Assert.Contains("60", result);
        Assert.Contains("14", result);
        Assert.Contains("30", result);
    }

    [Fact]
    public void TimeSkeleton_FractionalSeconds()
    {
        var time = new DateTime(2026, 1, 15, 14, 30, 45, 123);
        var args = new Dictionary<string, object?> { { "t", time } };

        var result = _formatter.FormatMessage("{t, time, ::HmmssSSS}", args);

        Assert.Contains("14", result);
        Assert.Contains("30", result);
        Assert.Contains("45", result);
        Assert.Contains("123", result);
    }

    [Fact]
    public void DateSkeleton_Era()
    {
        var date = new DateTime(2026, 1, 15);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::yG}", args);

        // Should contain era (AD or A.D.)
        Assert.True(result.Contains("AD") || result.Contains("A.D.") || result.Contains("A.D"),
            $"Expected era in result but got: {result}");
    }

    [Fact]
    public void DateSkeleton_StandaloneMonth()
    {
        var date = new DateTime(2026, 1, 15);
        var args = new Dictionary<string, object?> { { "d", date } };

        var result = _formatter.FormatMessage("{d, date, ::LLLL}", args);

        Assert.Contains("January", result);
    }

    [Fact]
    public void TimeSkeleton_AmPm()
    {
        var time = new DateTime(2026, 1, 15, 14, 30, 0);
        var args = new Dictionary<string, object?> { { "t", time } };

        var result = _formatter.FormatMessage("{t, time, ::hmma}", args);

        Assert.Contains("PM", result);
    }

    [Fact]
    public void TimeSkeleton_24Hour_Midnight()
    {
        var time = new DateTime(2026, 1, 15, 0, 0, 0);
        var args = new Dictionary<string, object?> { { "t", time } };

        var result = _formatter.FormatMessage("{t, time, ::HHmm}", args);

        Assert.Equal("00:00", result);
    }

    [Fact]
    public void TimeSkeleton_24Hour_Noon()
    {
        var time = new DateTime(2026, 1, 15, 12, 0, 0);
        var args = new Dictionary<string, object?> { { "t", time } };

        var result = _formatter.FormatMessage("{t, time, ::HHmm}", args);

        Assert.Equal("12:00", result);
    }

    #endregion

    #region Integration Tests

    [Fact]
    public void Skeleton_InComplexMessage()
    {
        var dt = new DateTime(2026, 1, 15);
        var args = new Dictionary<string, object?>
        {
            { "name", "Alice" },
            { "amount", 1234.56 },
            { "date", dt }
        };

        var result = _formatter.FormatMessage(
            "Hello {name}, your balance is {amount, number, ::currency/USD} as of {date, date, ::yMMMd}.",
            args);

        Assert.Contains("Alice", result);
        Assert.Contains("$", result);
        Assert.Contains("Jan", result);
        Assert.Contains("15", result);
        Assert.Contains("2026", result);
    }

    [Fact]
    public void Skeleton_WithLocale()
    {
        var formatter = new MessageFormatter("de-DE", TestOptions.WithGerman());
        var args = new Dictionary<string, object?> { { "n", 1234.56 } };

        var result = formatter.FormatMessage("{n, number, ::currency/EUR}", args);

        Assert.Contains("\u20AC", result); // Euro sign
    }

    #endregion
}