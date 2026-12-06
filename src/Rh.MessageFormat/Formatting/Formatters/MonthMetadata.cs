using System;
using Rh.MessageFormat.Abstractions.Models;
using Rh.MessageFormat.Ast;
using Rh.MessageFormat.Ast.Elements;

namespace Rh.MessageFormat.Formatting.Formatters;

/// <summary>
/// Month names from CLDR data, with the .NET culture's names as fallback.
/// </summary>
internal static class MonthMetadata
{
    /// <summary>
    /// Gets a month name for the given date.
    /// </summary>
    /// <param name="ctx">The formatter context.</param>
    /// <param name="dateTime">The date whose month to name.</param>
    /// <param name="wide">True for wide names ("MMMM"), false for abbreviated names ("MMM").</param>
    /// <param name="standAlone">True for stand-alone context ("LLL"/"LLLL"), false for format context.</param>
    public static string GetName(ref FormatterContext ctx, DateTime dateTime, bool wide, bool standAlone)
    {
        var month = dateTime.Month;

        if (LocaleHelper.TryGetLocaleData(ref ctx,
                static data => data.Months,
                static months => months.HasData,
                out var monthData))
        {
            var name = monthData.GetMonth(month, wide, standAlone);
            if (!string.IsNullOrEmpty(name))
            {
                return name!;
            }
        }

        // Fallback: the .NET culture's names (genitive forms for format context)
        var dtf = ctx.Culture.DateTimeFormat;
        if (!standAlone)
        {
            var genitive = wide ? dtf.MonthGenitiveNames : dtf.AbbreviatedMonthGenitiveNames;
            if (genitive.Length >= month && !string.IsNullOrEmpty(genitive[month - 1]))
            {
                return genitive[month - 1];
            }
        }

        return wide ? dtf.GetMonthName(month) : dtf.GetAbbreviatedMonthName(month);
    }
}
