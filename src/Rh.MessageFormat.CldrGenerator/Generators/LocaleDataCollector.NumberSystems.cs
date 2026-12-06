namespace Rh.MessageFormat.CldrGenerator.Generators;

/// <summary>
/// Number systems data collection.
/// </summary>
public partial class LocaleDataCollector
{
    private Dictionary<string, string>? _numberSystemDigits;
    private Dictionary<string, int>? _currencyFractionDigits;
    private Dictionary<string, (int Digits, int Rounding)>? _currencyCashRounding;

    /// <summary>
    /// Gets the cash rounding of currencies that round cash amounts differently from their
    /// standard digits (CLDR <c>_cashDigits</c> and <c>_cashRounding</c>), e.g. CHF -> (2, 5).
    /// The rounding is an increment in units of the last digit.
    /// </summary>
    public IReadOnlyDictionary<string, (int Digits, int Rounding)> CurrencyCashRounding =>
        _currencyCashRounding ?? new Dictionary<string, (int Digits, int Rounding)>();

    /// <summary>
    /// Gets the ISO 4217 fraction digits per currency code from CLDR supplemental currency data
    /// (e.g. JPY -> 0, KWD -> 3), including the "DEFAULT" entry.
    /// </summary>
    public IReadOnlyDictionary<string, int> CurrencyFractionDigits =>
        _currencyFractionDigits ?? new Dictionary<string, int>();

    /// <summary>
    /// Loads currency fraction digits from <c>supplemental/currencyData.json</c> (<c>fractions</c>).
    /// </summary>
    private async Task LoadCurrencyFractionDigitsAsync(CancellationToken ct)
    {
        _currencyFractionDigits = new Dictionary<string, int>(StringComparer.Ordinal);
        _currencyCashRounding = new Dictionary<string, (int Digits, int Rounding)>(StringComparer.Ordinal);

        if (string.IsNullOrEmpty(_config.Paths.CurrencyDataJson))
        {
            return;
        }

        using var doc = await ReadJsonFileOptionalAsync(Path.Combine(_cldrExtractedDir, _config.Paths.CurrencyDataJson), ct);
        if (doc == null)
        {
            return;
        }

        if (doc.RootElement.TryGetProperty("supplemental", out var supplemental) &&
            supplemental.TryGetProperty("currencyData", out var currencyData) &&
            currencyData.TryGetProperty("fractions", out var fractions))
        {
            foreach (var currency in fractions.EnumerateObject())
            {
                var digits = 2;
                if (currency.Value.TryGetProperty("_digits", out var digitsElement) &&
                    int.TryParse(digitsElement.GetString(), out digits))
                {
                    _currencyFractionDigits[currency.Name] = digits;
                }

                var hasCashDigits = currency.Value.TryGetProperty("_cashDigits", out var cashDigitsElement);
                var hasCashRounding = currency.Value.TryGetProperty("_cashRounding", out var cashRoundingElement);
                if (hasCashDigits || hasCashRounding)
                {
                    var cashDigits = hasCashDigits && int.TryParse(cashDigitsElement.GetString(), out var cd) ? cd : digits;
                    var cashRounding = hasCashRounding && int.TryParse(cashRoundingElement.GetString(), out var cr) ? cr : 0;
                    if (cashDigits != digits || cashRounding > 1)
                    {
                        _currencyCashRounding[currency.Name] = (cashDigits, cashRounding);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Gets the collected number system digits mapping (system id -> 10 digit characters).
    /// </summary>
    public IReadOnlyDictionary<string, string> NumberSystemDigits =>
        _numberSystemDigits ?? new Dictionary<string, string>();

    /// <summary>
    /// Loads numbering system digit data from CLDR supplemental data.
    /// </summary>
    private async Task LoadNumberSystemDigitsAsync(CancellationToken ct)
    {
        _numberSystemDigits = new Dictionary<string, string>(StringComparer.Ordinal);

        var numberSystemsPath = Path.Combine(_cldrExtractedDir, _config.Paths.NumberSystemsJson);

        using var doc = await ReadJsonFileOptionalAsync(numberSystemsPath, ct);
        if (doc == null)
        {
            return;
        }

        // Structure: supplemental.numberingSystems.{system}._digits or supplemental.numberingSystems.{system}.digits
        if (doc.RootElement.TryGetProperty("supplemental", out var supplemental) &&
            supplemental.TryGetProperty("numberingSystems", out var numberingSystems))
        {
            foreach (var systemProperty in numberingSystems.EnumerateObject())
            {
                var systemId = systemProperty.Name;
                var systemData = systemProperty.Value;

                // Get the digits string - try both _digits and digits
                string? digits = null;
                if (systemData.TryGetProperty("_digits", out var digitsElement))
                {
                    digits = digitsElement.GetString();
                }
                else if (systemData.TryGetProperty("digits", out digitsElement))
                {
                    digits = digitsElement.GetString();
                }

                // Only include numeric systems (those with 10 digits)
                // Skip algorithmic systems like "roman" which don't have digit strings
                if (!string.IsNullOrEmpty(digits))
                {
                    // Verify it has exactly 10 characters (digits 0-9)
                    // Note: Some systems use surrogate pairs, so we check grapheme count
                    var graphemeCount = CountGraphemes(digits);
                    if (graphemeCount == 10)
                    {
                        _numberSystemDigits[systemId] = digits;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Counts the number of grapheme clusters (user-perceived characters) in a string.
    /// </summary>
    private static int CountGraphemes(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        var enumerator = System.Globalization.StringInfo.GetTextElementEnumerator(text);
        var count = 0;
        while (enumerator.MoveNext())
        {
            count++;
        }
        return count;
    }

    /// <summary>
    /// Collects default numbering system for each locale from numbers.json files.
    /// </summary>
    private async Task CollectNumberSystemsAsync(Dictionary<string, LocaleData> locales, CancellationToken ct)
    {
        // Load supplemental digit data first
        await LoadNumberSystemDigitsAsync(ct);
        await LoadCurrencyFractionDigitsAsync(ct);

        var numbersFolder = Path.Combine(_cldrExtractedDir, _config.Paths.NumbersFolder);
        if (!Directory.Exists(numbersFolder))
        {
            return;
        }

        foreach (var localeDir in GetSupportedLocaleDirectories(numbersFolder))
        {
            var localeName = Path.GetFileName(localeDir);
            var normalizedLocale = LocaleFilter.Normalize(localeName);
            var numbersPath = Path.Combine(localeDir, _config.Paths.NumbersFile);

            using var doc = await ReadJsonFileOptionalAsync(numbersPath, ct);
            if (doc == null)
            {
                continue;
            }

            var localeData = GetOrCreateLocaleData(locales, normalizedLocale);

            // Path: main.{locale}.numbers.defaultNumberingSystem
            if (doc.RootElement.TryGetProperty("main", out var main))
            {
                foreach (var localeProperty in main.EnumerateObject())
                {
                    if (!localeProperty.Value.TryGetProperty("numbers", out var numbers))
                    {
                        continue;
                    }

                    var numberingSystem = "latn";
                    if (numbers.TryGetProperty("defaultNumberingSystem", out var defaultNs))
                    {
                        numberingSystem = defaultNs.GetString() ?? "latn";
                        // Only store if it's not "latn" (the default) to save space
                        if (!string.IsNullOrEmpty(numberingSystem) && numberingSystem != "latn")
                        {
                            localeData.DefaultNumberingSystem = numberingSystem;
                        }
                    }

                    CollectCurrencyUnitPatterns(numbers, numberingSystem, localeData);
                }
            }
        }
    }

    /// <summary>
    /// Collects the percent pattern, the number range pattern, the approximately sign and the compact
    /// decimal and currency patterns of the locale's default numbering system, falling back to "latn".
    /// </summary>
    private static void CollectNumberPatterns(System.Text.Json.JsonElement numbers, string numberingSystem,
        System.Text.Json.JsonElement currencyFormats, LocaleData localeData)
    {
        if ((numbers.TryGetProperty($"percentFormats-numberSystem-{numberingSystem}", out var percentFormats) ||
             numbers.TryGetProperty("percentFormats-numberSystem-latn", out percentFormats)) &&
            percentFormats.TryGetProperty("standard", out var percentStandard) &&
            percentStandard.ValueKind == System.Text.Json.JsonValueKind.String &&
            !string.IsNullOrEmpty(percentStandard.GetString()))
        {
            localeData.PercentPattern = percentStandard.GetString();
        }

        if ((numbers.TryGetProperty($"miscPatterns-numberSystem-{numberingSystem}", out var miscPatterns) ||
             numbers.TryGetProperty("miscPatterns-numberSystem-latn", out miscPatterns)) &&
            miscPatterns.TryGetProperty("range", out var range) &&
            range.ValueKind == System.Text.Json.JsonValueKind.String &&
            !string.IsNullOrEmpty(range.GetString()))
        {
            localeData.NumberRangePattern = range.GetString();
        }

        if ((numbers.TryGetProperty($"symbols-numberSystem-{numberingSystem}", out var symbols) ||
             numbers.TryGetProperty("symbols-numberSystem-latn", out symbols)) &&
            symbols.TryGetProperty("approximatelySign", out var approximatelySign) &&
            approximatelySign.ValueKind == System.Text.Json.JsonValueKind.String &&
            !string.IsNullOrEmpty(approximatelySign.GetString()))
        {
            localeData.ApproximatelySign = approximatelySign.GetString();
        }

        if (numbers.TryGetProperty($"decimalFormats-numberSystem-{numberingSystem}", out var decimalFormats) ||
            numbers.TryGetProperty("decimalFormats-numberSystem-latn", out decimalFormats))
        {
            CollectCompactPatterns(decimalFormats, "short", "decimalFormat", "s", null, localeData);
            CollectCompactPatterns(decimalFormats, "long", "decimalFormat", "l", null, localeData);
        }

        CollectCompactPatterns(currencyFormats, "short", "standard", "c", "a", localeData);
    }

    /// <summary>
    /// Collects compact patterns such as <c>"1000-count-one": "0K"</c> from
    /// <c>{width}.{format}</c> into <see cref="LocaleData.CompactPatterns"/>.
    /// </summary>
    private static void CollectCompactPatterns(System.Text.Json.JsonElement formats, string width, string format,
        string type, string? alphaType, LocaleData localeData)
    {
        if (!formats.TryGetProperty(width, out var widthElement) ||
            !widthElement.TryGetProperty(format, out var patterns) ||
            patterns.ValueKind != System.Text.Json.JsonValueKind.Object)
        {
            return;
        }

        const string countMarker = "-count-";
        const string alphaSuffix = "-alt-alphaNextToNumber";

        foreach (var property in patterns.EnumerateObject())
        {
            var value = property.Value.GetString();
            var name = property.Name;
            var marker = name.IndexOf(countMarker, StringComparison.Ordinal);
            if (string.IsNullOrEmpty(value) || marker <= 0 || !char.IsDigit(name[0]))
            {
                continue;
            }

            var key = type;
            if (name.EndsWith(alphaSuffix, StringComparison.Ordinal))
            {
                if (alphaType == null)
                {
                    continue;
                }

                key = alphaType;
                name = name.Substring(0, name.Length - alphaSuffix.Length);
            }
            else if (name.IndexOf("-alt-", StringComparison.Ordinal) >= 0)
            {
                continue;
            }

            var power = name.Substring(0, marker);
            var category = name.Substring(marker + countMarker.Length);
            if (category.Length == 0 || char.IsDigit(category[0]))
            {
                continue;
            }

            localeData.CompactPatterns[$"{key}:{power}:{category}"] = value;
        }
    }

    /// <summary>
    /// Collects the currency unit patterns (<c>unitPattern-count-*</c>) from the locale's
    /// currency formats for its default numbering system, falling back to "latn".
    /// These patterns place the long currency name relative to the number, e.g. "{0} {1}".
    /// </summary>
    private static void CollectCurrencyUnitPatterns(System.Text.Json.JsonElement numbers, string numberingSystem, LocaleData localeData)
    {
        const string prefix = "unitPattern-count-";

        if (!numbers.TryGetProperty($"currencyFormats-numberSystem-{numberingSystem}", out var currencyFormats) &&
            !numbers.TryGetProperty("currencyFormats-numberSystem-latn", out currencyFormats))
        {
            return;
        }

        if (currencyFormats.TryGetProperty("standard", out var standard) &&
            standard.ValueKind == System.Text.Json.JsonValueKind.String &&
            !string.IsNullOrEmpty(standard.GetString()))
        {
            localeData.CurrencyPattern = standard.GetString();
        }

        if (currencyFormats.TryGetProperty("accounting", out var accounting) &&
            accounting.ValueKind == System.Text.Json.JsonValueKind.String &&
            !string.IsNullOrEmpty(accounting.GetString()))
        {
            localeData.AccountingPattern = accounting.GetString();
        }

        CollectNumberPatterns(numbers, numberingSystem, currencyFormats, localeData);

        foreach (var property in currencyFormats.EnumerateObject())
        {
            if (!property.Name.StartsWith(prefix, StringComparison.Ordinal) ||
                property.Value.ValueKind != System.Text.Json.JsonValueKind.String)
            {
                continue;
            }

            // Skip explicit-number keys such as "unitPattern-count-0"; keep plural categories only
            var category = property.Name.Substring(prefix.Length);
            if (category.Length == 0 || char.IsDigit(category[0]) || category.Contains('-'))
            {
                continue;
            }

            var pattern = property.Value.GetString();
            if (!string.IsNullOrEmpty(pattern))
            {
                localeData.CurrencyUnitPatterns[category] = pattern;
            }
        }
    }
}
