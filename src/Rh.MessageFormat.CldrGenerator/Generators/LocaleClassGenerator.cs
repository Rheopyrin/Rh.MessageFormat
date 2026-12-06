using System.Text;
using Rh.MessageFormat.CldrGenerator.Plural.Parsing;
using Rh.MessageFormat.CldrGenerator.Plural.Parsing.AST;
using Rh.MessageFormat.CldrGenerator.Plural.SourceGeneration;
using Rh.MessageFormat.CldrGenerator.Templates;

namespace Rh.MessageFormat.CldrGenerator.Generators;

/// <summary>
/// Generates a C# class file for a single locale using T4 templates.
/// </summary>
public class LocaleClassGenerator
{
    private readonly LocaleData _data;

    public LocaleClassGenerator(LocaleData data)
    {
        _data = data;
    }

    /// <summary>
    /// Prepares the template data for generation.
    /// </summary>
    public LocaleTemplateData PrepareTemplateData()
    {
        return new LocaleTemplateData
        {
            ClassName = GetClassName(_data.Locale),
            PluralRuleCode = GeneratePluralRuleCode(_data.PluralRules),
            OrdinalRuleCode = GeneratePluralRuleCode(_data.OrdinalRules),
            HasOrdinalSuffixes = _data.OrdinalSuffixes != null && _data.OrdinalSuffixes.Count > 0,
            OrdinalSuffixesCode = GenerateOrdinalSuffixesCode(),
            HasPluralRanges = _data.PluralRanges.Count > 0,
            PluralRangesCode = GeneratePluralRangesCode(),
            HasCurrencies = _data.Currencies.Count > 0,
            CurrencyArrayCode = GenerateCurrencyArrayCode(),
            HasCurrencyUnitPatterns = _data.CurrencyUnitPatterns.Count > 0,
            CurrencyUnitPatternsCode = GenerateCurrencyUnitPatternsCode(),
            HasCurrencyPattern = !string.IsNullOrEmpty(_data.CurrencyPattern),
            CurrencyPattern = EscapeString(_data.CurrencyPattern ?? string.Empty),
            HasAccountingPattern = !string.IsNullOrEmpty(_data.AccountingPattern),
            AccountingPattern = EscapeString(_data.AccountingPattern ?? string.Empty),
            HasPercentPattern = !string.IsNullOrEmpty(_data.PercentPattern),
            PercentPattern = EscapeString(_data.PercentPattern ?? string.Empty),
            HasNumberRangePattern = !string.IsNullOrEmpty(_data.NumberRangePattern),
            NumberRangePattern = EscapeString(_data.NumberRangePattern ?? string.Empty),
            HasApproximatelySign = !string.IsNullOrEmpty(_data.ApproximatelySign),
            ApproximatelySign = EscapeString(_data.ApproximatelySign ?? string.Empty),
            HasCompactPatterns = _data.CompactPatterns.Count > 0,
            CompactPatternsCode = GenerateCompactPatternsCode(),
            // Units moved to optional package: Rh.MessageFormat.CldrData.Units
            HasUnits = false,
            UnitDictCode = string.Empty,
            HasDatePatterns = _data.DatePatterns != null,
            DatePatternsCode = GenerateDatePatternsCode(),
            // ListPatterns moved to optional package: Rh.MessageFormat.CldrData.Lists
            HasListPatterns = false,
            ListPatternsCode = string.Empty,
            // RelativeTimeData moved to optional package: Rh.MessageFormat.CldrData.RelativeTime
            HasRelativeTimeData = false,
            RelativeTimeDictCode = string.Empty,
            HasQuarters = _data.Quarters != null,
            QuartersCode = GenerateQuartersCode(),
            HasMonths = _data.Months != null,
            MonthsCode = GenerateMonthsCode(),
            HasWeekInfo = _data.WeekInfo != null,
            WeekInfoCode = GenerateWeekInfoCode(),
            HasCalendar = _data.Calendar != null,
            CalendarCode = GenerateCalendarCode(),
            // IntervalFormats moved to optional package: Rh.MessageFormat.CldrData.DateRange
            HasIntervalFormats = false,
            IntervalFormatsCode = string.Empty,
            HasNumberingSystem = !string.IsNullOrEmpty(_data.DefaultNumberingSystem)
                                 && _data.DefaultNumberingSystem != "latn",
            DefaultNumberingSystem = EscapeString(_data.DefaultNumberingSystem ?? "latn")
        };
    }

    /// <summary>
    /// Parses a CLDR rule string and returns a PluralRule.
    /// </summary>
    private static PluralRule ParseRule(string count, string ruleText)
    {
        var parser = new RuleParser(ruleText);
        var orConditions = parser.ParseRuleContent();
        var condition = new Condition(count, ruleText, orConditions);
        return new PluralRule(Array.Empty<string>(), new[] { condition });
    }

    private string GeneratePluralRuleCode(Dictionary<string, string> rules)
    {
        if (rules.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        foreach (var (count, rule) in rules.Where(r => r.Key != "other"))
        {
            try
            {
                var parsed = ParseRule(count, rule);
                var generator = new RuleGenerator(parsed);
                var ruleCode = new StringBuilder();
                generator.WriteTo(ruleCode, 0);

                // Remove the final "return \"other\";" since we add it in the template
                var code = ruleCode.ToString().TrimEnd();
                if (code.EndsWith("return \"other\";"))
                {
                    code = code.Substring(0, code.Length - "return \"other\";".Length).TrimEnd();
                }

                // Indent each line properly (8 spaces base + preserve relative indentation)
                var lines = code.Split('\n');
                foreach (var line in lines)
                {
                    var lineContent = line.TrimEnd('\r');
                    if (string.IsNullOrWhiteSpace(lineContent))
                    {
                        continue;
                    }

                    // Count leading spaces to preserve relative indentation
                    var leadingSpaces = lineContent.Length - lineContent.TrimStart().Length;
                    sb.Append("        "); // 8 spaces base indent
                    sb.Append(' ', leadingSpaces); // Preserve relative indent
                    sb.AppendLine(lineContent.TrimStart());
                }
            }
            catch
            {
                // If parsing fails, skip this rule
            }
        }

        return sb.ToString().TrimEnd();
    }

    private string GeneratePluralRangesCode()
    {
        var sb = new StringBuilder();
        foreach (var (key, category) in _data.PluralRanges.OrderBy(r => r.Key, StringComparer.Ordinal))
        {
            var separator = key.IndexOf(':');
            var start = key.Substring(0, separator);
            var end = key.Substring(separator + 1);
            sb.AppendLine($"            (\"{EscapeString(start)}\", \"{EscapeString(end)}\") => \"{EscapeString(category)}\",");
        }

        return sb.ToString().TrimEnd();
    }

    private string GenerateOrdinalSuffixesCode()
    {
        if (_data.OrdinalSuffixes == null || _data.OrdinalSuffixes.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        foreach (var (category, suffix) in _data.OrdinalSuffixes)
        {
            sb.AppendLine($"        {{ \"{EscapeString(category)}\", \"{EscapeString(suffix)}\" }},");
        }

        return sb.ToString().TrimEnd();
    }

    private string GenerateCurrencyArrayCode()
    {
        if (_data.Currencies.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        foreach (var currency in _data.Currencies.Values)
        {
            var code = EscapeString(currency.Code);
            var symbol = EscapeString(currency.Symbol ?? currency.Code);
            var narrow = EscapeString(currency.NarrowSymbol ?? currency.Symbol ?? currency.Code);
            var displayName = EscapeString(currency.DisplayName ?? currency.Code);
            var one = EscapeString(currency.DisplayNameOne ?? currency.DisplayName ?? currency.Code);
            var zero = currency.DisplayNameZero != null ? $"\"{EscapeString(currency.DisplayNameZero)}\"" : "null";
            var two = currency.DisplayNameTwo != null ? $"\"{EscapeString(currency.DisplayNameTwo)}\"" : "null";
            var few = currency.DisplayNameFew != null ? $"\"{EscapeString(currency.DisplayNameFew)}\"" : "null";
            var many = currency.DisplayNameMany != null ? $"\"{EscapeString(currency.DisplayNameMany)}\"" : "null";
            var other = EscapeString(currency.DisplayNameOther ?? currency.DisplayName ?? currency.Code);

            sb.AppendLine(zero == "null" && two == "null"
                ? $"        new CurrencyData(\"{code}\", \"{symbol}\", \"{narrow}\", \"{displayName}\", \"{one}\", {few}, {many}, \"{other}\"),"
                : $"        new CurrencyData(\"{code}\", \"{symbol}\", \"{narrow}\", \"{displayName}\", {zero}, \"{one}\", {two}, {few}, {many}, \"{other}\"),");
        }

        return sb.ToString().TrimEnd();
    }

    private string GenerateCurrencyUnitPatternsCode()
    {
        if (_data.CurrencyUnitPatterns.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        foreach (var (category, pattern) in _data.CurrencyUnitPatterns.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            sb.AppendLine($"        {{ \"{EscapeString(category)}\", \"{EscapeString(pattern)}\" }},");
        }

        return sb.ToString().TrimEnd();
    }

    private string GenerateCompactPatternsCode()
    {
        if (_data.CompactPatterns.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        foreach (var (key, pattern) in _data.CompactPatterns.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            sb.AppendLine($"            {{ \"{EscapeString(key)}\", \"{EscapeString(pattern)}\" }},");
        }

        return sb.ToString().TrimEnd();
    }

    private string GenerateUnitDictCode()
    {
        if (_data.Units.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        foreach (var unit in _data.Units.Values)
        {
            var id = EscapeString(unit.Id);
            if (unit.Patterns.Count == 0)
            {
                // No patterns - use parameterless overload (displayNames defaults to null)
                sb.AppendLine($"            dict[\"{id}\"] = new UnitData(\"{id}\");");
            }
            else
            {
                sb.AppendLine($"            dict[\"{id}\"] = new UnitData(\"{id}\", new Dictionary<string, string>");
                sb.AppendLine("            {");
                foreach (var (key, pattern) in unit.Patterns)
                {
                    sb.AppendLine($"                {{ \"{EscapeString(key)}\", \"{EscapeString(pattern)}\" }},");
                }
                sb.AppendLine("            });");
            }
        }

        return sb.ToString().TrimEnd();
    }

    private string GenerateDatePatternsCode()
    {
        if (_data.DatePatterns == null)
        {
            return "default";
        }

        var dp = _data.DatePatterns;

        var dateFormats = dp.DateFormats != null
            ? $"new DateFormats(\"{EscapeString(dp.DateFormats.Full ?? "")}\", \"{EscapeString(dp.DateFormats.Long ?? "")}\", \"{EscapeString(dp.DateFormats.Medium ?? "")}\", \"{EscapeString(dp.DateFormats.Short ?? "")}\")"
            : "default";

        var timeFormats = dp.TimeFormats != null
            ? $"new TimeFormats(\"{EscapeString(dp.TimeFormats.Full ?? "")}\", \"{EscapeString(dp.TimeFormats.Long ?? "")}\", \"{EscapeString(dp.TimeFormats.Medium ?? "")}\", \"{EscapeString(dp.TimeFormats.Short ?? "")}\")"
            : "default";

        var dateTimeFormats = dp.DateTimeFormats != null
            ? $"new DateTimeFormats(\"{EscapeString(dp.DateTimeFormats.Full ?? "")}\", \"{EscapeString(dp.DateTimeFormats.Long ?? "")}\", \"{EscapeString(dp.DateTimeFormats.Medium ?? "")}\", \"{EscapeString(dp.DateTimeFormats.Short ?? "")}\")"
            : "default";

        return $"new DatePatternData({dateFormats}, {timeFormats}, {dateTimeFormats})";
    }

    private string GenerateListPatternsCode()
    {
        if (_data.ListPatterns.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        foreach (var pattern in _data.ListPatterns.Values)
        {
            var type = EscapeString(pattern.Type);
            var start = EscapeString(pattern.Start ?? "{0}, {1}");
            var middle = EscapeString(pattern.Middle ?? "{0}, {1}");
            var end = EscapeString(pattern.End ?? "{0}, {1}");
            var two = EscapeString(pattern.Two ?? "{0}, {1}");

            sb.AppendLine($"        {{ \"{type}\", new ListPatternData(\"{type}\", \"{start}\", \"{middle}\", \"{end}\", \"{two}\") }},");
        }

        return sb.ToString().TrimEnd();
    }

    private string GenerateRelativeTimeDictCode()
    {
        if (_data.RelativeTimeData.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        foreach (var rtData in _data.RelativeTimeData.Values)
        {
            var key = $"{EscapeString(rtData.Field)}:{EscapeString(rtData.Width)}";
            var displayName = rtData.DisplayName != null ? $"\"{EscapeString(rtData.DisplayName)}\"" : "null";

            // Generate relative types dictionary
            var relativeTypes = "null";
            if (rtData.RelativeTypes.Count > 0)
            {
                var entries = string.Join(", ", rtData.RelativeTypes.Select(kv =>
                    $"{{ \"{EscapeString(kv.Key)}\", \"{EscapeString(kv.Value)}\" }}"));
                relativeTypes = $"new Dictionary<string, string> {{ {entries} }}";
            }

            // Generate future patterns dictionary
            var futurePatterns = "null";
            if (rtData.FuturePatterns.Count > 0)
            {
                var entries = string.Join(", ", rtData.FuturePatterns.Select(kv =>
                    $"{{ \"{EscapeString(kv.Key)}\", \"{EscapeString(kv.Value)}\" }}"));
                futurePatterns = $"new Dictionary<string, string> {{ {entries} }}";
            }

            // Generate past patterns dictionary
            var pastPatterns = "null";
            if (rtData.PastPatterns.Count > 0)
            {
                var entries = string.Join(", ", rtData.PastPatterns.Select(kv =>
                    $"{{ \"{EscapeString(kv.Key)}\", \"{EscapeString(kv.Value)}\" }}"));
                pastPatterns = $"new Dictionary<string, string> {{ {entries} }}";
            }

            sb.AppendLine($"            dict[\"{key}\"] = new RelativeTimeData(\"{EscapeString(rtData.Field)}\", {displayName}, {relativeTypes}, {futurePatterns}, {pastPatterns});");
        }

        return sb.ToString().TrimEnd();
    }

    private string GenerateQuartersCode()
    {
        if (_data.Quarters == null)
        {
            return "default";
        }

        var q = _data.Quarters;

        string FormatQuarterFormats(LocaleQuarterFormats? formats, string context)
        {
            if (formats == null)
            {
                return "default";
            }

            var abbreviated = $"new[] {{ \"{EscapeString(formats.Abbreviated[0])}\", \"{EscapeString(formats.Abbreviated[1])}\", \"{EscapeString(formats.Abbreviated[2])}\", \"{EscapeString(formats.Abbreviated[3])}\" }}";
            var wide = $"new[] {{ \"{EscapeString(formats.Wide[0])}\", \"{EscapeString(formats.Wide[1])}\", \"{EscapeString(formats.Wide[2])}\", \"{EscapeString(formats.Wide[3])}\" }}";
            var narrow = $"new[] {{ \"{EscapeString(formats.Narrow[0])}\", \"{EscapeString(formats.Narrow[1])}\", \"{EscapeString(formats.Narrow[2])}\", \"{EscapeString(formats.Narrow[3])}\" }}";

            return $"new QuarterFormats({abbreviated}, {wide}, {narrow})";
        }

        var formatCode = FormatQuarterFormats(q.Format, "format");
        var standAloneCode = FormatQuarterFormats(q.StandAlone, "stand-alone");

        return $"new QuarterData({formatCode}, {standAloneCode})";
    }

    private string GenerateMonthsCode()
    {
        if (_data.Months == null)
        {
            return "default";
        }

        static string Array(string[]? names) => names == null
            ? "null"
            : "new[] { " + string.Join(", ", names.Select(n => $"\"{EscapeString(n)}\"")) + " }";

        var m = _data.Months;
        return $"new MonthData({Array(m.FormatAbbreviated)}, {Array(m.FormatWide)}, {Array(m.StandAloneAbbreviated)}, {Array(m.StandAloneWide)})";
    }

    private string GenerateCalendarCode()
    {
        var c = _data.Calendar;
        if (c == null)
        {
            return "null!";
        }

        const string Indent = "            ";

        static string Literal(string? value) => value == null ? "null" : $"\"{EscapeString(value)}\"";

        static string Strings(IEnumerable<string?> values) =>
            "new[] { " + string.Join(", ", values.Select(Literal)) + " }";

        static string NullableStrings(IEnumerable<string?> values) =>
            "new string?[] { " + string.Join(", ", values.Select(Literal)) + " }";

        static string Table(string?[]?[] rows) =>
            "new string?[]?[]\n" + Indent + "{\n" +
            string.Join(",\n", rows.Select(row => Indent + "    " + (row == null ? "null" : NullableStrings(row)))) +
            "\n" + Indent + "}";

        var sb = new StringBuilder();
        sb.AppendLine("new CalendarData(");
        sb.Append(Indent).Append(Table(c.Months)).AppendLine(",");
        sb.Append(Indent).Append(Table(c.Days)).AppendLine(",");
        sb.Append(Indent).Append(Table(c.Quarters)).AppendLine(",");
        sb.Append(Indent).Append(Table(c.DayPeriods)).AppendLine(",");
        sb.Append(Indent).Append(Table(c.Eras)).AppendLine(",");
        sb.Append(Indent).Append(Strings(c.DateFormats)).AppendLine(",");
        sb.Append(Indent).Append(Strings(c.TimeFormats)).AppendLine(",");
        sb.Append(Indent).Append(Strings(c.DateTimeFormats)).AppendLine(",");
        sb.Append(Indent).Append($"new Dictionary<string, string>({c.AvailableFormats.Count}, StringComparer.Ordinal)\n");
        sb.Append(Indent).AppendLine("{");
        sb.Append(string.Join(",\n", c.AvailableFormats.Select(kv => $"{Indent}    [{Literal(kv.Key)}] = {Literal(kv.Value)}")));
        sb.AppendLine();
        sb.Append(Indent).AppendLine("},");
        sb.Append(Indent).Append(NullableStrings(c.AppendItems)).AppendLine(",");
        sb.Append(Indent).Append(NullableStrings(c.FieldNames)).AppendLine(",");
        sb.Append(Indent).Append($"'{c.PreferredHour[0]}'").AppendLine(",");
        sb.Append(Indent).Append(Strings(c.AllowedHours)).AppendLine(",");
        sb.Append(Indent).Append("new DayPeriodRule[] { ");
        sb.Append(string.Join(", ", c.DayPeriodRules.Select(r => $"new((DayPeriod){r.Period}, {r.From}, {r.Before})")));
        sb.AppendLine(" },");
        sb.Append(Indent).Append(Literal(c.GmtFormat)).AppendLine(",");
        sb.Append(Indent).Append(Literal(c.GmtZeroFormat)).AppendLine(",");
        sb.Append(Indent).Append(Literal(c.HourFormat)).Append(')');
        return sb.ToString();
    }

    private string GenerateWeekInfoCode()
    {
        if (_data.WeekInfo == null)
        {
            return "default";
        }

        return $"new WeekData((DayOfWeek){_data.WeekInfo.FirstDay}, {_data.WeekInfo.MinDays})";
    }

    private string GenerateIntervalFormatsCode()
    {
        if (_data.IntervalFormats == null || _data.IntervalFormats.Skeletons.Count == 0)
        {
            return "default";
        }

        var sb = new StringBuilder();
        sb.AppendLine("new IntervalFormatData(");
        sb.AppendLine($"            \"{EscapeString(_data.IntervalFormats.FallbackPattern)}\",");
        sb.AppendLine("            new Dictionary<string, IntervalPatterns>");
        sb.AppendLine("            {");

        foreach (var (skeleton, patterns) in _data.IntervalFormats.Skeletons)
        {
            var patternEntries = string.Join(", ", patterns.Select(kv =>
                $"{{ '{kv.Key}', \"{EscapeString(kv.Value)}\" }}"));
            sb.AppendLine($"                {{ \"{EscapeString(skeleton)}\", new IntervalPatterns(new Dictionary<char, string> {{ {patternEntries} }}) }},");
        }

        sb.Append("            })");

        return sb.ToString();
    }

    private static string EscapeString(string? value)
    {
        if (value == null)
        {
            return "";
        }

        return value
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\n", "\\n")
            .Replace("\r", "\\r")
            .Replace("\t", "\\t");
    }

    public static string GetClassName(string locale)
    {
        // Convert locale to valid C# identifier
        // e.g., "en-US" -> "CldrLocaleData_en_US"
        var safeName = locale.Replace("-", "_").Replace(".", "_");
        return $"CldrLocaleData_{safeName}";
    }
}
