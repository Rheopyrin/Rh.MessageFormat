using System;
using System.Globalization;
using System.Text;
using Rh.MessageFormat.Abstractions.Models;
using Rh.MessageFormat.Ast.Elements;
using Rh.MessageFormat.Formatting.Formatters;

namespace Rh.MessageFormat.Formatting.Dates;

/// <summary>
/// What the date, time and datetime elements share: reading the argument and formatting it with the CLDR calendar
/// data of the locale.
/// </summary>
internal static class DateFormatting
{
    /// <summary>The style patterns of CLDR, by <c>CalendarData.DateFormats</c> index.</summary>
    public const int FullStyle = 0;
    public const int LongStyle = 1;
    public const int MediumStyle = 2;
    public const int ShortStyle = 3;

    /// <summary>The ICU fields that depend on the locale's week rules: week year, week of year and month, local day.</summary>
    private const string WeekFields = "YwWec";

    /// <summary>
    /// The date and time of an argument and its offset from UTC: a <see cref="DateTimeOffset"/> keeps its own,
    /// a UTC <see cref="DateTime"/> and milliseconds since the Unix epoch (as ICU takes numbers) are UTC, any
    /// other date is in the local time zone.
    /// </summary>
    public static ZonedDateTime ToZoned(object value)
    {
        return value switch
        {
            DateTime dt => dt.Kind == DateTimeKind.Utc ? new ZonedDateTime(dt, TimeSpan.Zero) : Local(dt),
            DateTimeOffset dto => new ZonedDateTime(dto.DateTime, dto.Offset),
            DateOnly d => Local(d.ToDateTime(TimeOnly.MinValue)),
            TimeOnly t => Local(DateTime.Today.Add(t.ToTimeSpan())),
            string s => Parse(s),
            long ms => FromUnixMilliseconds(ms),
            int ms => FromUnixMilliseconds(ms),
            double ms => FromUnixMilliseconds((long)ms),
            _ => Local(Convert.ToDateTime(value, CultureInfo.InvariantCulture))
        };
    }

    /// <summary>The locale's calendar data, from the locale or else the fallback locale.</summary>
    public static bool TryGetCalendar(ref FormatterContext ctx, out CalendarData calendar)
    {
        var provider = ctx.CldrDataProvider;
        if (provider.TryGetLocaleData(ctx.Locale, out var data) && data?.Calendar is { } own)
        {
            calendar = own;
            return true;
        }

        if (ctx.FallbackLocale != null && provider.TryGetLocaleData(ctx.FallbackLocale, out data) &&
            data?.Calendar is { } fallback)
        {
            calendar = fallback;
            return true;
        }

        calendar = null!;
        return false;
    }

    /// <summary>Appends the date formatted with an ICU pattern, in the locale's digits.</summary>
    public static void Append(ref FormatterContext ctx, ZonedDateTime date, string pattern, CalendarData calendar,
        StringBuilder output)
    {
        var start = output.Length;
        // The week rules are looked up only for a pattern that has a week field (or the letter in a literal)
        var week = pattern.AsSpan().IndexOfAny(WeekFields) >= 0 ? WeekMetadata.GetWeekData(ref ctx) : WeekData.Iso8601;
        IcuDateFormatter.Format(date, pattern, calendar, week, output);
        ctx.TransformDigits(output, start);
    }

    private static ZonedDateTime Parse(string s)
    {
        // A number is milliseconds since the Unix epoch
        if (long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ms))
        {
            return FromUnixMilliseconds(ms);
        }

        return ToZoned(DateTime.Parse(s, CultureInfo.InvariantCulture));
    }

    private static ZonedDateTime FromUnixMilliseconds(long ms)
    {
        return new ZonedDateTime(DateTimeOffset.FromUnixTimeMilliseconds(ms).DateTime, TimeSpan.Zero);
    }

    private static ZonedDateTime Local(DateTime value)
    {
        return ZonedDateTime.Local(value);
    }
}
