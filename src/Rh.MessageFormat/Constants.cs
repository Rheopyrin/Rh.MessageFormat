namespace Rh.MessageFormat;

/// <summary>
/// Constants used throughout the MessageFormat library.
/// Use with: using static Rh.MessageFormat.Constants;
/// </summary>
internal static class Constants
{
    /// <summary>
    /// Formatter type names used in message patterns.
    /// </summary>
    public static class Formatters
    {
        public const string Number = "number";
        public const string Date = "date";
        public const string Time = "time";
        public const string DateTime = "datetime";
        public const string DateRange = "daterange";
        public const string Plural = "plural";
        public const string Select = "select";
        public const string SelectOrdinal = "selectordinal";
        public const string List = "list";
        public const string RelativeTime = "relativeTime";
        public const string Duration = "duration";
        public const string NumberRange = "numberRange";
        public const string Spellout = "spellout";
    }

    /// <summary>
    /// Style names for date, time, and number formatting.
    /// </summary>
    public static class Styles
    {
        public const string Short = "short";
        public const string Medium = "medium";
        public const string Long = "long";
        public const string Full = "full";
        public const string Narrow = "narrow";
        public const string Integer = "integer";
        public const string Currency = "currency";
        public const string Percent = "percent";
    }

    /// <summary>
    /// Plural category names from CLDR.
    /// </summary>
    public static class Plurals
    {
        public const string Zero = "zero";
        public const string One = "one";
        public const string Two = "two";
        public const string Few = "few";
        public const string Many = "many";
        public const string Other = "other";

        /// <summary>
        /// Common interned keys for faster string comparisons.
        /// </summary>
        public static readonly string[] CommonKeys = { Zero, One, Two, Few, Many, Other };
    }

    /// <summary>
    /// Number formatting constants.
    /// </summary>
    public static class Numbers
    {
        /// <summary>
        /// Multipliers for percent and permille.
        /// </summary>
        public static class Multipliers
        {
            public const int Percent = 100;
            public const int Permille = 1000;
            public const int CompactThreshold = 1000;
        }

        /// <summary>
        /// Standard .NET format strings.
        /// </summary>
        public static class Formats
        {
            public const string Integer = "N0";
            public const string Currency = "C";
            public const string Percent = "P";
            public const string Default = "#,##0.###";
            public const string DefaultWithDecimals = ".###";
            public const string Grouped = "#,##0";
            public const string TwoDecimals = "N2";
        }

        /// <summary>
        /// ICU number skeleton tokens.
        /// </summary>
        public static class Skeleton
        {
            // Base types
            public const string Percent = "percent";
            public const string PercentX100 = "%x100";
            public const string Permille = "permille";
            public const string BaseUnit = "base-unit";
            public const string Ordinal = "ordinal";

            // Notation
            public const string CompactShort = "compact-short";
            public const string CompactLong = "compact-long";
            public const string Scientific = "scientific";
            public const string Engineering = "engineering";
            public const string NotationSimple = "notation-simple";

            // Precision
            public const string PrecisionInteger = "precision-integer";
            public const string PrecisionUnlimited = "precision-unlimited";
            public const string PrecisionCurrencyStandard = "precision-currency-standard";
            public const string PrecisionCurrencyCash = "precision-currency-cash";
            public const string PrecisionIncrement = "precision-increment";
            public const string HideIfWhole = "w";

            // Rounding modes
            public const string RoundingCeiling = "rounding-mode-ceiling";
            public const string RoundingFloor = "rounding-mode-floor";
            public const string RoundingDown = "rounding-mode-down";
            public const string RoundingUp = "rounding-mode-up";
            public const string RoundingHalfEven = "rounding-mode-half-even";
            public const string RoundingHalfOdd = "rounding-mode-half-odd";
            public const string RoundingHalfCeiling = "rounding-mode-half-ceiling";
            public const string RoundingHalfFloor = "rounding-mode-half-floor";
            public const string RoundingHalfDown = "rounding-mode-half-down";
            public const string RoundingHalfUp = "rounding-mode-half-up";
            public const string RoundingUnnecessary = "rounding-mode-unnecessary";

            // Integer width
            public const string IntegerWidthTrunc = "integer-width-trunc";

            // Grouping
            public const string GroupOff = "group-off";
            public const string GroupMin2 = "group-min2";
            public const string GroupAuto = "group-auto";
            public const string GroupOnAligned = "group-on-aligned";
            public const string GroupAlways = "group-always";
            public const string GroupThousands = "group-thousands";

            // Numbering system
            public const string Latin = "latin";

            // Sign display
            public const string SignAuto = "sign-auto";
            public const string SignAlways = "sign-always";
            public const string SignNever = "sign-never";
            public const string SignExceptZero = "sign-except-zero";
            public const string SignNegative = "sign-negative";
            public const string SignAccounting = "sign-accounting";
            public const string SignAccountingAlways = "sign-accounting-always";
            public const string SignAccountingExceptZero = "sign-accounting-except-zero";
            public const string SignAccountingNegative = "sign-accounting-negative";

            // Unit width
            public const string UnitWidthShort = "unit-width-short";
            public const string UnitWidthNarrow = "unit-width-narrow";
            public const string UnitWidthFormal = "unit-width-formal";
            public const string UnitWidthVariant = "unit-width-variant";
            public const string UnitWidthFullName = "unit-width-full-name";
            public const string UnitWidthIsoCode = "unit-width-iso-code";
            public const string UnitWidthHidden = "unit-width-hidden";

            // Currency display
            public const string CurrencySymbol = "currency-symbol";
            public const string CurrencyNarrowSymbol = "currency-narrow-symbol";

            // Decimal separator
            public const string DecimalAuto = "decimal-auto";
            public const string DecimalAlways = "decimal-always";

            // Stems (used with / separator)
            public const string CurrencyStem = "currency";
            public const string ScaleStem = "scale";
            public const string UnitStem = "unit";
            public const string MeasureUnitStem = "measure-unit";
            public const string PerMeasureUnitStem = "per-measure-unit";
            public const string IntegerWidthStem = "integer-width";
            public const string NumberingSystemStem = "numbering-system";

            // Concise tokens
            public const string PercentToken = "%";
            public const string CompactShortToken = "K";
            public const string CompactLongToken = "KK";
            public const string SignAlwaysToken = "+!";
            public const string SignNeverToken = "+_";
            public const string SignExceptZeroToken = "+?";
            public const string SignNegativeToken = "+-";
            public const string AccountingToken = "()";
            public const string AccountingAlwaysToken = "()!";
            public const string AccountingExceptZeroToken = "()?";
            public const string AccountingNegativeToken = "()-";
            public const string GroupOffToken = ",_";
            public const string GroupMin2Token = ",?";
            public const string GroupAlwaysToken = ",!";
            public const string GroupThousandsToken = ",=";
        }

        /// <summary>
        /// Text of the values that are not finite numbers.
        /// </summary>
        public static class Special
        {
            public const string NaN = "NaN";
            public const string Infinity = "Infinity";
            public const string NegativeInfinity = "-Infinity";

            /// <summary>The infinity sign of CLDR number symbols.</summary>
            public const string InfinitySign = "\u221E";
        }

        /// <summary>
        /// .NET format strings and CLDR pattern parts used to build number patterns.
        /// </summary>
        public static class Patterns
        {
            /// <summary>Round-trip format of a double: its shortest exact text.</summary>
            public const string RoundTrip = "R";

            /// <summary>The number part of a currency pattern built from a .NET culture.</summary>
            public const string CurrencyNumber = "#,##0.00";

            /// <summary>The value formatted to find where a .NET culture puts the number in a currency pattern.</summary>
            public const string SampleDigit = "1";

            /// <summary>Separates the positive and negative subpatterns.</summary>
            public const char SubpatternSeparator = ';';

            public const char AccountingOpen = '(';
            public const char AccountingClose = ')';

            /// <summary>A CLDR compact pattern of "0" means the number has no compact form.</summary>
            public const string NoCompactForm = "0";

            /// <summary>Separates the parts of a compact pattern key: "s:1000:one".</summary>
            public const char CompactKeySeparator = ':';
        }

        /// <summary>
        /// English ordinal suffixes, used when the locale has no ordinal data.
        /// </summary>
        public static class EnglishOrdinalSuffixes
        {
            public const string One = "st";
            public const string Two = "nd";
            public const string Few = "rd";
            public const string Other = "th";
        }

        /// <summary>
        /// Compact notation suffixes.
        /// </summary>
        public static class CompactSuffixes
        {
            public static readonly string[] Short = { "", "K", "M", "B", "T" };
            public static readonly string[] Long = { "", " thousand", " million", " billion", " trillion" };
        }

        /// <summary>
        /// Symbols used in number formatting.
        /// </summary>
        public static class Symbols
        {
            public const char FractionStart = '.';
            public const char SignificantDigit = '@';
            public const char OptionalDigit = '#';
            public const char RequiredDigit = '0';
            public const char Wildcard = '*';
            public const char Plus = '+';
            public const char Minus = '-';
            public const string Permille = "\u2030";
            public const string PercentSymbol = "%";
            public const char Exponent = 'E';
            public const char NoBreakSpace = '\u00A0';

            /// <summary>The CLDR root approximately sign, used when the locale has none.</summary>
            public const string Approximately = "~";
        }
    }

    /// <summary>
    /// The pattern placeholders of CLDR: "{0}" and "{1}".
    /// </summary>
    public static class PatternPlaceholders
    {
        public const string First = "{0}";
        public const string Second = "{1}";
    }

    /// <summary>
    /// Locale identifiers the formatter falls back to.
    /// </summary>
    public static class Locales
    {
        public const string English = "en";
    }

    /// <summary>
    /// CLDR numbering systems.
    /// </summary>
    public static class NumberingSystems
    {
        /// <summary>Latin digits 0-9: no digit transform.</summary>
        public const string Latin = "latn";
    }

    /// <summary>
    /// DateTime formatting constants.
    /// </summary>
    public static class DateTime
    {
        /// <summary>
        /// Marker characters for skeleton post-processing.
        /// These are private use area characters that get replaced after .NET formatting.
        /// </summary>
        public static class SkeletonMarkers
        {
            /// <summary>Day of year (1-366), no padding.</summary>
            public const char DayOfYear = '\uE001';

            /// <summary>Day of year (01-366), 2-digit minimum padding.</summary>
            public const char DayOfYearPadded2 = '\uE002';

            /// <summary>Day of year (001-366), 3-digit padding.</summary>
            public const char DayOfYearPadded3 = '\uE003';

            /// <summary>Quarter abbreviated (Q1-Q4).</summary>
            public const char QuarterAbbreviated = '\uE004';

            /// <summary>Quarter wide (1st quarter, etc.).</summary>
            public const char QuarterWide = '\uE005';

            /// <summary>Quarter narrow (1-4).</summary>
            public const char QuarterNarrow = '\uE006';

            /// <summary>Standalone quarter abbreviated.</summary>
            public const char StandaloneQuarterAbbreviated = '\uE007';

            /// <summary>Standalone quarter wide.</summary>
            public const char StandaloneQuarterWide = '\uE008';

            /// <summary>Standalone quarter narrow.</summary>
            public const char StandaloneQuarterNarrow = '\uE009';

            /// <summary>Week of year (1-53), no padding.</summary>
            public const char WeekOfYear = '\uE00A';

            /// <summary>Week of year (01-53), 2-digit padding.</summary>
            public const char WeekOfYearPadded = '\uE00B';

            /// <summary>Month abbreviated, format context (ICU "MMM"), from CLDR.</summary>
            public const char MonthAbbreviated = '\uE00C';

            /// <summary>Month wide, format context (ICU "MMMM"), from CLDR.</summary>
            public const char MonthWide = '\uE00D';

            /// <summary>Month abbreviated, stand-alone context (ICU "LLL"), from CLDR.</summary>
            public const char StandaloneMonthAbbreviated = '\uE00E';

            /// <summary>Month wide, stand-alone context (ICU "LLLL"), from CLDR.</summary>
            public const char StandaloneMonthWide = '\uE00F';
        }

        /// <summary>
        /// ICU skeleton field characters.
        /// </summary>
        public static class SkeletonChars
        {
            public const char Year = 'y';
            public const char Month = 'M';
            public const char StandaloneMonth = 'L';
            public const char Day = 'd';
            public const char DayOfWeek = 'E';
            public const char StandaloneDayOfWeek = 'c';
            public const char HourLocale = 'j';
            public const char HourLocaleNoAmPm = 'J';
            public const char Hour12 = 'h';
            public const char Hour24 = 'H';
            public const char Hour1To24 = 'k';
            public const char Hour0To11 = 'K';
            public const char Minute = 'm';
            public const char Second = 's';
            public const char FractionalSecond = 'S';
            public const char AmPm = 'a';
            public const char Era = 'G';
            public const char Quarter = 'Q';
            public const char StandaloneQuarter = 'q';
            public const char WeekOfYear = 'w';
            public const char DayOfYear = 'D';
            public const char TimezoneAbbr = 'z';
            public const char TimezoneOffset = 'Z';
            public const char TimezoneOffsetZ = 'X';
            public const char TimezoneOffsetNoZ = 'x';
            public const char TimezoneId = 'V';
        }

        /// <summary>
        /// .NET format strings for datetime.
        /// </summary>
        public static class Formats
        {
            public const string General = "G";
            public const string YearFull = "yyyy";
            public const string YearShort = "yy";
            public const string MonthNumeric = "M";
            public const string MonthPadded = "MM";
            public const string MonthAbbr = "MMM";
            public const string MonthFull = "MMMM";
            public const string MonthNarrow = "MMMMM";
            public const string DayNumeric = "d";
            public const string DayPadded = "dd";
            public const string DayOfWeekAbbr = "ddd";
            public const string DayOfWeekFull = "dddd";
            public const string Hour12Numeric = "h";
            public const string Hour12Padded = "hh";
            public const string Hour24Numeric = "H";
            public const string Hour24Padded = "HH";
            public const string MinuteNumeric = "m";
            public const string MinutePadded = "mm";
            public const string SecondNumeric = "s";
            public const string SecondPadded = "ss";
            public const string AmPm = "tt";
            public const string EraShort = "g";
            public const string EraLong = "gg";
            public const string Timezone = "zzz";
            public const string TimezoneLong = "zzzz";
            public const string TimezoneOffset = "K";
        }

        /// <summary>
        /// Fallback date patterns (English).
        /// </summary>
        public static class FallbackPatterns
        {
            public const string DateShort = "M/d/yy";
            public const string DateMedium = "MMM d, y";
            public const string DateLong = "MMMM d, y";
            public const string DateFull = "EEEE, MMMM d, y";

            public const string TimeShort = "h:mm a";
            public const string TimeMedium = "h:mm:ss a";
            public const string TimeLong = "h:mm:ss a z";
            public const string TimeFull = "h:mm:ss a zzzz";

            public const string DateTimeCombination = "{1}, {0}";
        }

        /// <summary>
        /// Separator characters.
        /// </summary>
        public static class Separators
        {
            public const char Colon = ':';
            public const char Space = ' ';
            public const char Comma = ',';
            public const char Dot = '.';
            public const char Dash = '-';
            public const char Slash = '/';
            public const char T = 'T';
        }
    }

    /// <summary>
    /// List formatting constants.
    /// </summary>
    public static class List
    {
        /// <summary>
        /// CLDR list style types.
        /// </summary>
        public static class StyleTypes
        {
            public const string Conjunction = "conjunction";
            public const string Disjunction = "disjunction";
            public const string Unit = "unit";
            public const string Standard = "standard";
            public const string Or = "or";
        }

        /// <summary>
        /// CLDR list width types.
        /// </summary>
        public static class WidthTypes
        {
            public const string Long = "long";
            public const string Short = "short";
            public const string Narrow = "narrow";
        }

        /// <summary>
        /// Fallback connectors (English).
        /// </summary>
        public static class FallbackConnectors
        {
            public const string Separator = ", ";
            public const string ConjunctionLast = ", and ";
            public const string ConjunctionPair = " and ";
            public const string DisjunctionLast = ", or ";
            public const string DisjunctionPair = " or ";
        }

        /// <summary>
        /// Pattern placeholder format.
        /// </summary>
        public static class Placeholders
        {
            public const string First = PatternPlaceholders.First;
            public const string Second = PatternPlaceholders.Second;
            public const int PlaceholderLength = 3;
        }

        /// <summary>
        /// English list patterns, used when the locale has no list data.
        /// </summary>
        public static class FallbackPatterns
        {
            public const string Middle = "{0}, {1}";
            public const string ConjunctionEnd = "{0}, and {1}";
            public const string ConjunctionTwo = "{0} and {1}";
            public const string DisjunctionEnd = "{0}, or {1}";
            public const string DisjunctionTwo = "{0} or {1}";
        }
    }

    /// <summary>
    /// Parser-related constants.
    /// </summary>
    public static class Parser
    {
        /// <summary>
        /// Special characters used in message patterns.
        /// </summary>
        public static class Chars
        {
            public const char OpenBrace = '{';
            public const char CloseBrace = '}';
            public const char Hash = '#';
            public const char Comma = ',';
            public const char Quote = '\'';
            public const char LessThan = '<';
            public const char GreaterThan = '>';
            public const char Slash = '/';
            public const char Underscore = '_';
            public const char Dash = '-';
            public const char Newline = '\n';
            public const char EqualsSign = '=';
            public const char Dot = '.';
        }

        /// <summary>
        /// The default maximum nesting depth of arguments and tags in a message.
        /// </summary>
        public const int DefaultMaxNestingDepth = 100;

        /// <summary>
        /// Special sequences used in parsing.
        /// </summary>
        public static class Sequences
        {
            public const string SkeletonPrefix = "::";
            public const string OffsetKeyword = "offset:";
            public const string CloseTag = "</";
        }
    }

    /// <summary>
    /// Unit formatting constants.
    /// </summary>
    public static class Units
    {
        /// <summary>
        /// CLDR unit category prefixes.
        /// </summary>
        public static readonly string[] CategoryPrefixes =
        {
            "length-", "temperature-", "mass-", "volume-", "duration-",
            "digital-", "speed-", "area-", "pressure-", "energy-",
            "acceleration-", "angle-", "concentr-", "consumption-",
            "electric-", "frequency-", "force-", "graphics-", "light-",
            "magnetic-", "power-", "torque-"
        };

        /// <summary>The category prefix of duration units ("duration-hour").</summary>
        public const string DurationPrefix = "duration-";

        /// <summary>Joins the two units of a built-in per unit ("kilometer-per-hour").</summary>
        public const string PerInfix = "-per-";

        /// <summary>The unit data key of a unit's "per" pattern ("{0}/h").</summary>
        public const string PerKey = "per";

        /// <summary>The pseudo-unit whose "compound" pattern joins a unit and a per unit ("{0}/{1}").</summary>
        public const string CompoundKey = "compound";

        /// <summary>The compound pattern when the locale has none.</summary>
        public const string DefaultCompoundPattern = "{0}/{1}";

        /// <summary>
        /// Unit display width types.
        /// </summary>
        public static class WidthTypes
        {
            public const string Long = "long";
            public const string Short = "short";
            public const string Narrow = "narrow";
        }
    }

    /// <summary>
    /// Relative time formatting constants.
    /// </summary>
    public static class RelativeTime
    {
        /// <summary>
        /// Valid field names for relative time formatting (HashSet for O(1) lookup).
        /// </summary>
        public static readonly System.Collections.Generic.HashSet<string> ValidFieldsSet =
            new(System.StringComparer.OrdinalIgnoreCase)
            {
                Fields.Year, Fields.Quarter, Fields.Month, Fields.Week, Fields.Day,
                Fields.Hour, Fields.Minute, Fields.Second,
                Fields.Sun, Fields.Mon, Fields.Tue, Fields.Wed, Fields.Thu, Fields.Fri, Fields.Sat
            };

        /// <summary>
        /// Valid style values for relative time formatting (HashSet for O(1) lookup).
        /// </summary>
        public static readonly System.Collections.Generic.HashSet<string> ValidStylesSet =
            new(System.StringComparer.OrdinalIgnoreCase) { Styles.Long, Styles.Short, Styles.Narrow };

        /// <summary>
        /// Valid field names for relative time formatting.
        /// </summary>
        public static readonly string[] ValidFields =
        {
            Fields.Year, Fields.Quarter, Fields.Month, Fields.Week, Fields.Day,
            Fields.Hour, Fields.Minute, Fields.Second,
            Fields.Sun, Fields.Mon, Fields.Tue, Fields.Wed, Fields.Thu, Fields.Fri, Fields.Sat
        };

        /// <summary>
        /// Valid style values for relative time formatting.
        /// </summary>
        public static readonly string[] ValidStyles = { Styles.Long, Styles.Short, Styles.Narrow };

        /// <summary>
        /// Relative time field identifiers.
        /// </summary>
        public static class Fields
        {
            public const string Year = "year";
            public const string Quarter = "quarter";
            public const string Month = "month";
            public const string Week = "week";
            public const string Day = "day";
            public const string Hour = "hour";
            public const string Minute = "minute";
            public const string Second = "second";

            // Weekday fields
            public const string Sun = "sun";
            public const string Mon = "mon";
            public const string Tue = "tue";
            public const string Wed = "wed";
            public const string Thu = "thu";
            public const string Fri = "fri";
            public const string Sat = "sat";
        }

        /// <summary>
        /// Numeric mode values for relative time formatting.
        /// </summary>
        public static class NumericMode
        {
            /// <summary>
            /// Always use numeric format: "in 1 day"
            /// </summary>
            public const string Always = "always";

            /// <summary>
            /// Use relative strings when available: "tomorrow"
            /// </summary>
            public const string Auto = "auto";
        }

        /// <summary>
        /// Fallback patterns for relative time formatting (English).
        /// </summary>
        public static class FallbackPatterns
        {
            public const string Past = "{0} {1} ago";
            public const string Future = "in {0} {1}";
            public const string Present = "this {0}";
        }

        /// <summary>
        /// Pattern placeholder.
        /// </summary>
        public const string Placeholder = "{0}";

        /// <summary>
        /// Tolerance for comparing floating point numbers to integers.
        /// </summary>
        public const double IntegerTolerance = 0.0001;
    }

    /// <summary>
    /// Common string constants.
    /// </summary>
    public static class Common
    {
        public const string Empty = "";
        public const string Space = " ";
        public const char SpaceChar = ' ';
        public const char DashChar = '-';
        public const char UnderscoreChar = '_';
    }

    /// <summary>
    /// HTML special characters and the entities that replace them.
    /// </summary>
    public static class Html
    {
        public const char Ampersand = '&';
        public const char DoubleQuote = '"';
        public const char Apostrophe = '\'';
        public const char LessThan = '<';
        public const char GreaterThan = '>';

        public const string AmpersandEntity = "&amp;";
        public const string DoubleQuoteEntity = "&quot;";
        public const string ApostropheEntity = "&#39;";
        public const string ApostrophePaddedEntity = "&#039;";
        public const string LessThanEntity = "&lt;";
        public const string GreaterThanEntity = "&gt;";
    }

    /// <summary>
    /// Parts of an ISO 8601 duration: "P1Y2M3DT4H5M6S".
    /// </summary>
    public static class Iso8601
    {
        public const string Period = "P";
        public const string NegativePeriod = "-P";
        public const char Time = 'T';
        public const char Years = 'Y';
        public const char Months = 'M';
        public const char Weeks = 'W';
        public const char Days = 'D';
        public const char Hours = 'H';
        public const char Minutes = 'M';
        public const char Seconds = 'S';

        /// <summary>The zero duration.</summary>
        public const string Zero = "PT0S";

        /// <summary>The time part of the zero duration.</summary>
        public const string ZeroTime = "T0S";

        /// <summary>Seconds with a fraction, up to milliseconds.</summary>
        public const string FractionalSecondsFormat = "F3";
    }

    /// <summary>
    /// Spellout formatting constants.
    /// </summary>
    public static class Spellout
    {
        /// <summary>The decimal pattern for a number without spellout data.</summary>
        public const string DigitsPattern = "#,##0.###";

        public const string CardinalRuleSet = "%spellout-cardinal";
        public const string OrdinalRuleSet = "%spellout-ordinal";
        public const string VerboseRuleSet = "%spellout-cardinal-verbose";
        public const string YearRuleSet = "%spellout-numbering-year";
    }

    /// <summary>
    /// Spellout style names of the message syntax: {n, spellout, ordinal}.
    /// </summary>
    public static class SpelloutStyles
    {
        public const string Cardinal = "cardinal";
        public const string Ordinal = "ordinal";
        public const string Verbose = "verbose";
        public const string Year = "year";
    }

    /// <summary>
    /// Number range formatting constants.
    /// </summary>
    public static class NumberRange
    {
        /// <summary>The CLDR root range pattern, used when the locale has none.</summary>
        public const string DefaultPattern = "{0}\u2013{1}";

        /// <summary>The space ICU puts around the separator when the numbers have affixes ("$3 – $5").</summary>
        public const char AffixSpacing = ' ';
    }

    /// <summary>
    /// Duration formatting constants.
    /// </summary>
    public static class Duration
    {
        /// <summary>The style name of {n, duration, timer}.</summary>
        public const string TimerStyle = "timer";

        /// <summary>The template of the timer style.</summary>
        public const string TimerTemplate = "{hours}:{minutes}:{seconds}";

        /// <summary>The separator of the timer style ("1:30:00").</summary>
        public const char TimerSeparator = ':';

        /// <summary>The template of the word styles: every non-zero unit, largest first.</summary>
        public const string DefaultTemplate = "{years} {months} {days} {hours} {minutes} {seconds}";

        /// <summary>Plural unit names accepted in templates.</summary>
        public static class PluralNames
        {
            public const string Years = "years";
            public const string Months = "months";
            public const string Days = "days";
            public const string Hours = "hours";
            public const string Minutes = "minutes";
            public const string Seconds = "seconds";
        }

        /// <summary>
        /// English unit patterns, used when the locale has no unit data.
        /// </summary>
        public static class FallbackPatterns
        {
            public const string NarrowYear = "{0}y";
            public const string NarrowMonth = "{0}m";
            public const string NarrowDay = "{0}d";
            public const string NarrowHour = "{0}h";
            public const string NarrowMinute = "{0}m";
            public const string NarrowSecond = "{0}s";

            public const string ShortYear = "{0} yr";
            public const string ShortYears = "{0} yrs";
            public const string ShortMonth = "{0} mth";
            public const string ShortMonths = "{0} mths";
            public const string ShortDay = "{0} day";
            public const string ShortDays = "{0} days";
            public const string ShortHour = "{0} hr";
            public const string ShortMinute = "{0} min";
            public const string ShortSecond = "{0} sec";

            /// <summary>The long form: the number, a space and the unit name ("{0} hour").</summary>
            public const string LongPrefix = "{0} ";

            /// <summary>Makes a long English unit name plural ("hours").</summary>
            public const string PluralSuffix = "s";
        }

        /// <summary>
        /// Templates and arguments of the DurationUnitFormat API.
        /// </summary>
        public static class UnitFormat
        {
            /// <summary>The argument of the unit messages ("{value, plural, ...}").</summary>
            public const string ValueArgument = "value";

            public const string ValuePlaceholder = "{value}";
            public const string UnitPlaceholder = "{unit}";

            public const string DefaultFormat = "{seconds}";
            public const string DefaultTimerFormat = "{minutes}:{seconds}";
            public const string DefaultDurationFormat = "{value} {unit}";

            /// <summary>The digits of each timer value ("05").</summary>
            public const int TimerDigits = 2;

            public const string YearMessage = "{value, plural, one {year} other {years}}";
            public const string MonthMessage = "{value, plural, one {month} other {months}}";
            public const string DayMessage = "{value, plural, one {day} other {days}}";
            public const string HourMessage = "{value, plural, one {hour} other {hours}}";
            public const string MinuteMessage = "{value, plural, one {minute} other {minutes}}";
            public const string SecondMessage = "{value, plural, one {second} other {seconds}}";
        }

        /// <summary>
        /// English unit names of the DurationUnitFormat short and narrow styles.
        /// </summary>
        public static class EnglishUnitNames
        {
            public const string NarrowYear = "y";
            public const string NarrowMonth = "m";
            public const string NarrowDay = "d";
            public const string NarrowHour = "h";
            public const string NarrowMinute = "m";
            public const string NarrowSecond = "s";

            public const string ShortYear = "yr";
            public const string ShortYears = "yrs";
            public const string ShortMonth = "mo";
            public const string ShortMonths = "mos";
            public const string ShortHour = "hr";
            public const string ShortHours = "hrs";
            public const string ShortMinute = "min";
            public const string ShortMinutes = "mins";
            public const string ShortSecond = "sec";
            public const string ShortSeconds = "secs";
        }
    }

    /// <summary>
    /// Date/time range formatting constants.
    /// </summary>
    public static class DateRange
    {
        /// <summary>
        /// Default fallback pattern for interval formatting.
        /// </summary>
        public const string DefaultFallbackPattern = "{0} – {1}";

        /// <summary>
        /// En dash separator with spaces (most common).
        /// </summary>
        public const string EnDashSeparator = " – ";

        /// <summary>
        /// Hyphen separator with spaces.
        /// </summary>
        public const string HyphenSeparator = " - ";

        /// <summary>
        /// Word separator "to" with spaces.
        /// </summary>
        public const string ToSeparator = " to ";

        /// <summary>
        /// En dash separator without spaces.
        /// </summary>
        public const string EnDashNoSpace = "–";

        /// <summary>
        /// Hyphen separator without spaces.
        /// </summary>
        public const string HyphenNoSpace = "-";

        /// <summary>The short date skeleton a time-only range shows when the days differ.</summary>
        public const string ShortDateSkeleton = "yMd";

        /// <summary>Interval pattern keys from the widest field to the narrowest.</summary>
        public const string KeysWidestFirst = "GyMdBaHhm";

        /// <summary>The localized GMT format's prefix ("GMT+2").</summary>
        public const string Gmt = "GMT";

        /// <summary>The ISO 8601 designator of UTC.</summary>
        public const string UtcDesignator = "Z";

        /// <summary>Marks a lone .NET custom format specifier ("%d"), which alone would be a standard format.</summary>
        public const char SingleSpecifierPrefix = '%';

        /// <summary>Escapes the next character of a .NET custom format.</summary>
        public const char FormatEscape = '\\';

        /// <summary>.NET format of a zero-padded integer; the width follows ("D2").</summary>
        public const string PaddedInteger = "D";

        /// <summary>Two-digit zero-padded integer.</summary>
        public const string TwoDigits = "D2";

        /// <summary>
        /// Standard .NET date format strings.
        /// </summary>
        public static class NetFormats
        {
            /// <summary>Short date pattern (M/d/yyyy).</summary>
            public const string ShortDate = "d";

            /// <summary>Long date pattern (dddd, MMMM d, yyyy).</summary>
            public const string LongDate = "D";

            /// <summary>Full date/time pattern.</summary>
            public const string FullDateTime = "F";

            /// <summary>General date/time pattern (short time).</summary>
            public const string GeneralShortTime = "g";
        }
    }
}
