# Rh.MessageFormat for .NET

A high-performance .NET implementation of the [ICU Message Format](https://unicode-org.github.io/icu/userguide/format_parse/messages/) standard with full CLDR support.

[![CI/CD](https://github.com/Rheopyrin/Rh.Messageformat/actions/workflows/ci.yml/badge.svg)](https://github.com/Rheopyrin/Rh.Messageformat/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/Rh.MessageFormat.svg)](https://www.nuget.org/packages/Rh.MessageFormat/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

## Features

- **ICU Message Format** - Full support for pluralization, selection, and nested messages
- **CLDR Data** - Pre-compiled locale data for 200+ locales (plurals, ordinals, currencies, dates)
- **Modular Architecture** - Optional packages for units, lists, relative time, and date ranges to reduce package size
- **Rich Formatting** - Numbers, dates, durations, number ranges, lists, and relative time
- **Spellout** - Number to words conversion (cardinal, ordinal, year) via optional RBNF package
- **Number Skeletons** - ICU number skeleton support including compact notation, ordinals, and currency
- **High Performance** - Hand-written parser, no regex, compiled plural rules, pattern caching
- **Custom Formatters** - Extend with your own formatting functions
- **Rich Text Tags** - Support for HTML/Markdown-style tags in messages
- **AOT Compatible** - Fully trimmable and Native AOT ready
- **Modern .NET** - Targets .NET 8.0, .NET 10.0 and .NET 11.0

## Installation

```bash
dotnet add package Rh.MessageFormat
```

Or via Package Manager:

```
Install-Package Rh.MessageFormat
```

## Upgrading from 1.x

Version 2 formats numbers, units, lists, durations, relative time and date ranges as ICU does. Messages that
relied on the old output need checking:

- **Percent.** The `::percent` and `::%` skeleton tokens no longer multiply the value: `{n, number, ::percent}`
  shows 25 as "25%". Use `::%x100` or `::percent scale/100` for fractions. The `{n, number, percent}`
  argument style still multiplies by 100. The percent sign follows the locale ("25 %" in German).
- **Rounding.** Numbers are rounded half-even on their exact decimal value, as in ICU. `{n, number, integer}`
  rounds instead of truncating (2.7 is "3"). Skeletons without a precision token keep up to 6 fraction digits.
- **Strict skeletons and messages.** Unknown skeleton tokens and invalid ICU syntax (a missing `other` case,
  duplicate cases, unbalanced braces) throw `MessageFormatterException` when the message is parsed.
- **Exceptions.** Every error while parsing or formatting, including one thrown by a custom formatter or a
  tag handler, reaches the caller as `MessageFormatterException` with the original as `InnerException`.
  A `MessageFormatterException` thrown by your code is passed on as it is. A null pattern or null options
  still throw `ArgumentNullException`.
- **Compact notation.** Two significant digits and the locale's CLDR patterns: 1500 is "1.5K", not "2K".
  Currencies always use the short compact forms ("$1M" with `compact-long`).
- **Scientific notation.** ICU output: "1.2345E4" and "12.345E3" instead of "1.23E+4".
- **Accounting.** `sign-accounting` uses the locale's accounting pattern, so only currencies get parentheses.
- **Durations.** Units come from CLDR in the formatter's locale and are joined with its unit list pattern:
  "1 hour, 1 minute, 1 second".
- **Relative time.** The number uses the formatter's locale, grouping and digits ("in 1,000 days"); -0 is in the
  past; `auto` also covers ±2 ("vorgestern").
- **Date ranges.** The interval pattern follows the skeleton's fields: `::hm` shows AM/PM, a range within one day
  is one date, and the locale's digits are used.
- **Number ranges.** The separator comes from the locale's CLDR range pattern: "3–5" in English, "3-5" in
  Spanish, "3～5" in Japanese. As in ICU, a unit or a symbol longer than one character that both numbers share
  is written once ("3–5 km", "3,00–5,00 €") in the plural form CLDR gives for the range ("1–5 kilometers",
  "1–2 километра"), and the separator gets spaces when the first number keeps an affix of its own
  ("$100.00 – $500.00", "-10 – 10"). Numbers that are equal after rounding are written once with the locale's
  approximately sign: "~5", "≈5,00 €".
- **Options.** A `MessageFormatter` copies its options when it is created. `MessageFormatterOptions.Default`
  can still be changed; the changes apply to formatters created afterwards.
- **Plurals.** The category is chosen on the absolute value (-1 is "one" in English), and integer ranges in
  the rules only match integers (2.5 is "other" in Lithuanian). `#` is replaced in the parsed message, not in
  the output, and the number is written in the formatter's locale with grouping ("1,234,567 items").
- **Dates and times.** `{d, date}`, `{t, time}` and `{dt, datetime}` with a style or a `::` skeleton use the
  locale's CLDR patterns: skeletons are matched to CLDR `availableFormats` as ICU does (`::yMMMd` is
  "Jan 15, 2024"), and the default styles are short for dates and datetimes and medium for times. Custom
  patterns such as `{d, date, dd.MM.yyyy}` are still .NET format strings.
- **Weeks.** The first day of the week and the minimal days of week 1 come from the locale's region (Sunday
  and 1 in en-US, Monday and 4 in de). The last days of December can be in week 1 of the next year.
- **Spellout.** `{n, spellout}` uses the locale's default rule set, `%spellout-numbering`, as ICU does.
- **Locale fallback.** Locale data is looked up along the CLDR parent chain, so `zh-TW` gets traditional
  Chinese and `en-AU` gets `en-001` before `en`. Regional variants such as `fr-CD` have their own data.
- **Generator.** `Rh.MessageFormat.CldrGenerator` fails when a CLDR file it needs is missing.

## Quick Start

```csharp
using Rh.MessageFormat;

// Create a formatter for a specific locale
var formatter = new MessageFormatter("en");

// Format a message with pluralization
var result = formatter.FormatMessage(
    "You have {count, plural, one {# notification} other {# notifications}}",
    new Dictionary<string, object?> { { "count", 5 } }
);
// Result: "You have 5 notifications"
```

## Message Syntax

### Simple Replacement

```csharp
formatter.FormatMessage("Hello, {name}!", new { name = "World" });
// Result: "Hello, World!"
```

### Pluralization

```csharp
var pattern = @"{count, plural,
    zero {No items}
    one {One item}
    =42 {The answer}
    other {# items}
}";

formatter.FormatMessage(pattern, new { count = 0 });  // "No items"
formatter.FormatMessage(pattern, new { count = 1 });  // "One item"
formatter.FormatMessage(pattern, new { count = 42 }); // "The answer"
formatter.FormatMessage(pattern, new { count = 5 });  // "5 items"
```

Plural categories supported: `zero`, `one`, `two`, `few`, `many`, `other`

### Plural Offset

The `offset` feature allows subtracting a value from the plural argument before determining the plural category. This is useful for "excluding" items from the count (e.g., "You and 3 others" instead of "4 people").

```csharp
var pattern = @"{count, plural, offset:1
    =0 {Nobody is attending}
    =1 {Only {host} is attending}
    one {{host} and # other person are attending}
    other {{host} and # other people are attending}
}";

formatter.FormatMessage(pattern, new { count = 0, host = "Alice" });  // "Nobody is attending"
formatter.FormatMessage(pattern, new { count = 1, host = "Alice" });  // "Only Alice is attending"
formatter.FormatMessage(pattern, new { count = 2, host = "Alice" });  // "Alice and 1 other person are attending"
formatter.FormatMessage(pattern, new { count = 5, host = "Alice" });  // "Alice and 4 other people are attending"
```

**Key behaviors:**
- The offset is placed after `plural,` and before the cases: `{n, plural, offset:1 ...}`
- **Exact match cases** (`=0`, `=1`, etc.) match against the **original value**, not the offset-adjusted value
- **Category selection** (`one`, `other`, etc.) uses the **offset-adjusted value**
- The `#` placeholder displays the **offset-adjusted value**
- Offset can be any number (integer, decimal, or negative)

### Ordinals

```csharp
var pattern = "{position, selectordinal, one {#st} two {#nd} few {#rd} other {#th}}";

formatter.FormatMessage(pattern, new { position = 1 });  // "1st"
formatter.FormatMessage(pattern, new { position = 2 });  // "2nd"
formatter.FormatMessage(pattern, new { position = 3 });  // "3rd"
formatter.FormatMessage(pattern, new { position = 4 });  // "4th"
```

### Selection

```csharp
var pattern = "{gender, select, male {He} female {She} other {They}} liked your post";

formatter.FormatMessage(pattern, new { gender = "female" });
// Result: "She liked your post"
```

### Number Formatting

```csharp
var formatter = new MessageFormatter("en");

// Basic number
formatter.FormatMessage("{n, number}", new { n = 1234.56 });
// Result: "1,234.56"

// Currency (using ICU skeleton)
formatter.FormatMessage("{price, number, ::currency/USD}", new { price = 99.99 });
// Result: "$99.99"

// Percent
formatter.FormatMessage("{rate, number, percent}", new { rate = 0.15 });
// Result: "15%"

// Compact notation
formatter.FormatMessage("{n, number, ::compact-short}", new { n = 1500000 });
// Result: "1.5M"
```

### Number Skeletons

Number skeletons provide fine-grained control over number formatting using ICU skeleton syntax. Skeletons are prefixed with `::` in the style argument.

```csharp
formatter.FormatMessage("{n, number, ::skeleton-tokens}", new { n = value });
```

Skeletons follow ICU: an unknown or malformed token throws a `MessageFormatterException` when the message is parsed.

#### Precision

As in ICU, a skeleton without a precision token keeps up to 6 fraction digits, and `{n, number}` keeps up to 3. Numbers are rounded half-even on their exact decimal value (`2.675` with `.00` is `2.68`, `2.665` is `2.66`). `decimal`, `long` and numeric strings keep all their digits.

**Fraction Digits** (prefix with `.`):
```csharp
formatter.FormatMessage("{n, number, ::.00}", new { n = 3.1 });    // "3.10" - exactly 2 fraction digits
formatter.FormatMessage("{n, number, ::.##}", new { n = 3.0 });    // "3" - at most 2 fraction digits
formatter.FormatMessage("{n, number, ::.0#}", new { n = 3.1 });    // "3.1" - 1 to 2 fraction digits
formatter.FormatMessage("{n, number, ::.00+}", new { n = 3.14159 }); // "3.14159" - at least 2, unlimited max
formatter.FormatMessage("{n, number, ::.00/w}", new { n = 5 });    // "5" - hide fraction digits of whole numbers
```

**Significant Digits** (prefix with `@`):
```csharp
formatter.FormatMessage("{n, number, ::@@@}", new { n = 12345 });  // "12,300" - exactly 3 significant digits
formatter.FormatMessage("{n, number, ::@@##}", new { n = 1.5 });   // "1.5" - 2 to 4 significant digits
```

**Integer Digits** (minimum digits with leading zeros):
```csharp
formatter.FormatMessage("{n, number, ::000}", new { n = 5 });      // "005" - minimum 3 integer digits
formatter.FormatMessage("{n, number, ::integer-width/*000}", new { n = 5 }); // "005" - alternative form
formatter.FormatMessage("{n, number, ::integer-width/##0}", new { n = 1234 }); // "234" - at most 3 integer digits
```

**Rounding modes and increments**:
```csharp
formatter.FormatMessage("{n, number, ::rounding-mode-half-up .}", new { n = 2.5 });         // "3" (default is half-even: "2")
formatter.FormatMessage("{n, number, ::precision-increment/0.05}", new { n = 1.23 });       // "1.25"
formatter.FormatMessage("{n, number, ::currency/CHF precision-currency-cash}", new { n = 1.23 }); // "CHF 1.25"
```

The `integer` argument style rounds half-even: `{n, number, integer}` shows 2.7 as "3" and 2.5 as "2".

#### Notation Styles

```csharp
// Compact notation: two significant digits by default, with the locale's CLDR patterns
formatter.FormatMessage("{n, number, ::K}", new { n = 1500 });           // "1.5K" - compact-short
formatter.FormatMessage("{n, number, ::KK}", new { n = 1500 });          // "1.5 thousand" - compact-long
formatter.FormatMessage("{n, number, ::compact-short}", new { n = 1500000 }); // "1.5M"
formatter.FormatMessage("{n, number, ::compact-long}", new { n = 1500000 });  // "1.5 million"
formatter.FormatMessage("{n, number, ::compact-short}", new { n = 12345 });   // "12K"
new MessageFormatter("de").FormatMessage("{n, number, ::compact-short}", new { n = 1234567 }); // "1,2 Mio."

// Scientific notation
formatter.FormatMessage("{n, number, ::scientific}", new { n = 12345 });     // "1.2345E4"
formatter.FormatMessage("{n, number, ::scientific/*ee}", new { n = 12345 }); // "1.2345E04"
formatter.FormatMessage("{n, number, ::E+!0}", new { n = 12345 });           // "1.2345E+4"

// Engineering notation (exponents in multiples of 3)
formatter.FormatMessage("{n, number, ::engineering}", new { n = 12345 }); // "12.345E3"
```

#### Sign Display

| Verbose | Concise | Description |
|---------|---------|-------------|
| `sign-always` | `+!` | Always show sign (+42, -42, +0) |
| `sign-never` | `+_` | Never show sign (42 for both positive and negative) |
| `sign-except-zero` | `+?` | Show sign except for zero |
| `sign-negative` | `+-` | Show the minus sign except for negative zero |
| `sign-accounting` | `()` | Locale's accounting format for negative currency: ($100.00) |
| `sign-accounting-always` | `()!` | Accounting format, plus sign for positive values |
| `sign-accounting-except-zero` | `()?` | Accounting format, no sign for zero |
| `sign-accounting-negative` | `()-` | Accounting format, no sign for negative zero |

The sign is decided after rounding: `-0.01` with `::sign-except-zero .0` is "0.0". As in ICU, the accounting
styles use the locale's CLDR accounting pattern, so only currencies get parentheses (and only in locales whose
pattern has them); other numbers keep the minus sign.

```csharp
formatter.FormatMessage("{n, number, ::sign-always}", new { n = 42 });    // "+42"
formatter.FormatMessage("{n, number, ::+!}", new { n = 0 });              // "+0"
formatter.FormatMessage("{n, number, ::currency/USD sign-accounting}", new { n = -100 }); // "($100.00)"
formatter.FormatMessage("{n, number, ::sign-accounting}", new { n = -100 });              // "-100"
```

#### Grouping (Thousands Separators)

| Verbose | Concise | Description |
|---------|---------|-------------|
| `group-off` | `,_` | No grouping separators |
| `group-min2` | `,?` | Group only from 5 integer digits on ("1234", "12,345") |
| `group-auto` | - | The locale's grouping (default) |
| `group-on-aligned` | `,!` | Always apply grouping (`group-always` is accepted too) |
| `group-thousands` | `,=` | Groups of three, even in locales with other group sizes |

```csharp
formatter.FormatMessage("{n, number, ::group-off}", new { n = 1234567 });  // "1234567"
formatter.FormatMessage("{n, number, ::,_}", new { n = 1234567 });         // "1234567"
formatter.FormatMessage("{n, number, ::group-always}", new { n = 1234567 }); // "1,234,567"
```

#### Currency

```csharp
formatter.FormatMessage("{n, number, ::currency/USD}", new { n = 99.99 }); // "$99.99"
formatter.FormatMessage("{n, number, ::currency/EUR}", new { n = 50 });    // "€50.00"

// Currency display options
formatter.FormatMessage("{n, number, ::currency/USD unit-width-iso-code}", new { n = 100 }); // "USD 100.00"
formatter.FormatMessage("{n, number, ::currency/USD unit-width-full-name}", new { n = 100 }); // "100.00 US dollars"
formatter.FormatMessage("{n, number, ::currency/USD currency-narrow-symbol}", new { n = 100 }); // Narrow symbol variant

// Precision
formatter.FormatMessage("{n, number, ::currency/USD .##}", new { n = 2.25 });              // "$2.25"
formatter.FormatMessage("{n, number, ::currency/USD precision-integer}", new { n = 3.7 }); // "$4"
```

With `unit-width-full-name`, the name is placed with the locale's CLDR unit pattern, and its plural form follows the number as displayed: `1.00 US dollars`, but `1 US dollar` with `precision-integer`.

#### Units

> **Note:** Requires optional `Rh.MessageFormat.CldrData.Units` package for locale-specific patterns.

Any CLDR unit can be named with or without its category (`meter` or `length-meter`).

```csharp
formatter.FormatMessage("{n, number, ::unit/meter}", new { n = 5 });                      // "5 m"
formatter.FormatMessage("{n, number, ::unit/meter unit-width-full-name}", new { n = 5 }); // "5 meters"
formatter.FormatMessage("{n, number, ::unit/kilowatt}", new { n = 5 });                   // "5 kW"
formatter.FormatMessage("{n, number, ::unit/kilometer per-measure-unit/hour}", new { n = 12 }); // "12 km/h"
```

#### Percent and Permille

As in ICU, the `percent` and `permille` skeleton tokens add the sign without changing the value.
`%x100` (or `scale/100`) multiplies by 100. The `{n, number, percent}` argument style multiplies by 100
and rounds to an integer. All of them use the locale's CLDR percent pattern ("25 %" in German, "%25" in Turkish).

```csharp
formatter.FormatMessage("{n, number, ::percent}", new { n = 12.34 });      // "12.34%"
formatter.FormatMessage("{n, number, ::%x100}", new { n = 0.1234 });       // "12.34%" (multiplies by 100)
formatter.FormatMessage("{n, number, ::%x100 .0}", new { n = 0.1234 });    // "12.3%"
formatter.FormatMessage("{n, number, percent}", new { n = 0.1234 });       // "12%" (argument style)
formatter.FormatMessage("{n, number, ::permille}", new { n = 5 });         // "5‰"
```

#### Ordinal Numbers

Format numbers with locale-appropriate ordinal suffixes (1st, 2nd, 3rd, etc.):

```csharp
formatter.FormatMessage("{n, number, ::ordinal}", new { n = 1 });   // "1st"
formatter.FormatMessage("{n, number, ::ordinal}", new { n = 2 });   // "2nd"
formatter.FormatMessage("{n, number, ::ordinal}", new { n = 3 });   // "3rd"
formatter.FormatMessage("{n, number, ::ordinal}", new { n = 4 });   // "4th"
formatter.FormatMessage("{n, number, ::ordinal}", new { n = 21 });  // "21st"
formatter.FormatMessage("{n, number, ::ordinal}", new { n = 22 });  // "22nd"
formatter.FormatMessage("{n, number, ::ordinal}", new { n = 23 });  // "23rd"

// Ordinal suffixes are locale-aware (using CLDR data)
var deFormatter = new MessageFormatter("de-DE");
deFormatter.FormatMessage("{n, number, ::ordinal}", new { n = 1 }); // "1."

var frFormatter = new MessageFormatter("fr-FR");
frFormatter.FormatMessage("{n, number, ::ordinal}", new { n = 1 }); // "1er"
frFormatter.FormatMessage("{n, number, ::ordinal}", new { n = 2 }); // "2e"
```

#### Compact Currency

Combine currency formatting with compact notation:

```csharp
// Compact short currency
formatter.FormatMessage("{n, number, ::currency/USD compact-short}", new { n = 1500000 }); // "$1.5M"
formatter.FormatMessage("{n, number, ::currency/USD K}", new { n = 1000 });                 // "$1K"

// Compact long currency: as in ICU, currencies use the short compact forms
formatter.FormatMessage("{n, number, ::currency/USD compact-long}", new { n = 1000000 });  // "$1M"
formatter.FormatMessage("{n, number, ::currency/USD KK}", new { n = 1000000000 });         // "$1B"

// With other currencies
formatter.FormatMessage("{n, number, ::currency/EUR compact-short}", new { n = 2500000 }); // "€2.5M"
formatter.FormatMessage("{n, number, ::currency/GBP compact-short}", new { n = 1000 });    // "£1K"
```

#### Scale

```csharp
formatter.FormatMessage("{n, number, ::scale/100}", new { n = 0.5 });     // "50" (multiplies by 100)
formatter.FormatMessage("{n, number, ::scale/1000}", new { n = 1.5 });    // "1,500"
```

#### Combining Options

Multiple skeleton tokens can be combined (space-separated):

```csharp
formatter.FormatMessage("{n, number, ::currency/USD sign-always}", new { n = 100 }); // "+$100.00"
formatter.FormatMessage("{n, number, ::%x100 .00}", new { n = 0.1234 });            // "12.34%"
formatter.FormatMessage("{n, number, ::compact-short .0}", new { n = 1234567 });     // "1.2M"
formatter.FormatMessage("{n, number, ::scale/1000 group-auto}", new { n = 1.5 });    // "1,500"
```

### Date and Time Formatting

```csharp
var now = DateTime.Now;

// Date with styles: short, medium, long, full
formatter.FormatMessage("{d, date, short}", new { d = now });
formatter.FormatMessage("{d, date, long}", new { d = now });

// Time with styles: short, medium, long, full
formatter.FormatMessage("{t, time, short}", new { t = now });

// DateTime combined
formatter.FormatMessage("{dt, datetime, medium}", new { dt = now });
```

The styles and skeletons use the locale's CLDR calendar data, as ICU does. A skeleton lists the fields to
show; it is matched to the locale's CLDR `availableFormats`, and the order, separators and widths come from
the locale:

```csharp
var d = new DateTime(2024, 1, 15, 13, 5, 0);

formatter.FormatMessage("{d, date, ::yMMMd}", new { d });          // "Jan 15, 2024"
new MessageFormatter("de").FormatMessage("{d, date, ::yMMMd}", new { d }); // "15. Jan. 2024"
formatter.FormatMessage("{d, time, ::jm}", new { d });             // "1:05 PM" (U+202F before PM; j is the locale's hour: 13:05 in de)
formatter.FormatMessage("{d, time, ::Bhm}", new { d });            // "1:05 in the afternoon"
formatter.FormatMessage("{d, date, ::yw}", new { d });             // "week 3 of 2024"
```

Without a style, a date is short, a time is medium and a datetime is short. Week numbers follow the
locale's region: the first day of the week and the minimal days of week 1 come from CLDR. A `DateTimeOffset`
keeps its offset for the time zone fields (`z`, `O`, `X`, `x`); a UTC `DateTime` and a number (milliseconds
since the Unix epoch) are UTC, and any other date is local time. A pattern that is neither a style nor a
skeleton, such as `{d, date, dd.MM.yyyy}`, is a .NET custom format string.

### List Formatting

> **Note:** Requires optional `Rh.MessageFormat.CldrData.Lists` package for locale-specific patterns.

```csharp
var items = new[] { "Apple", "Banana", "Cherry" };

formatter.FormatMessage("{items, list}", new { items });              // "Apple, Banana, and Cherry"
formatter.FormatMessage("{items, list, disjunction}", new { items }); // "Apple, Banana, or Cherry"
```

### Duration Formatting

Format durations from seconds, TimeSpan, or ISO 8601 duration strings:

```csharp
// Timer format (HH:MM:SS)
formatter.FormatMessage("{d, duration, timer}", new { d = 3661 }); // "1:01:01"

// Long format (words): CLDR unit names joined with the locale's unit list pattern
formatter.FormatMessage("{d, duration, long}", new { d = 3661 });  // "1 hour, 1 minute, 1 second"
new MessageFormatter("de").FormatMessage("{d, duration}", new { d = 3661 }); // "1 Stunde, 1 Minute und 1 Sekunde"

// Short format
formatter.FormatMessage("{d, duration, short}", new { d = 3661 }); // "1 hr, 1 min, 1 sec"

// Narrow format
formatter.FormatMessage("{d, duration, narrow}", new { d = 3661 }); // "1h 1m 1s"

// From TimeSpan
var timeSpan = TimeSpan.FromHours(1) + TimeSpan.FromMinutes(30);
formatter.FormatMessage("{d, duration, timer}", new { d = timeSpan }); // "1:30:00"

// From ISO 8601 duration string
formatter.FormatMessage("{d, duration, timer}", new { d = "PT1H30M" }); // "1:30:00"
```

### Number Range Formatting

Format number ranges with the locale's CLDR range pattern. As in ICU, a unit or a symbol longer than one
character that both numbers share is written once, and the separator gets spaces when the first number keeps
an affix of its own:

```csharp
// Basic range
formatter.FormatMessage("{min, numberRange, max}", new { min = 1, max = 10 });
// Result: "1–10" (en), "1-10" (es), "1～10" (ja)

// With currency skeleton
formatter.FormatMessage("{min, numberRange, max, ::currency/USD}", new { min = 100, max = 500 });
// Result: "$100.00 – $500.00"

// With percent skeleton (%x100 multiplies by 100)
formatter.FormatMessage("{min, numberRange, max, ::%x100}", new { min = 0.1, max = 0.5 });
// Result: "10% – 50%"

// A shared unit is written once, in the plural form of the range
formatter.FormatMessage("{min, numberRange, max, ::unit/kilometer}", new { min = 3, max = 5 });
// Result: "3–5 km"
formatter.FormatMessage("{min, numberRange, max, ::unit/kilometer unit-width-full-name}", new { min = 1, max = 5 });
// Result: "1–5 kilometers"

// Numbers that are equal after rounding are one approximate number
formatter.FormatMessage("{min, numberRange, max}", new { min = 4.6, max = 5 });
// Result: "~5"

// With compact notation
formatter.FormatMessage("{min, numberRange, max, ::compact-short}", new { min = 1000, max = 5000 });
// Result: "1K – 5K"

// In context
formatter.FormatMessage("Price range: {min, numberRange, max, ::currency/USD}", new { min = 10, max = 50 });
// Result: "Price range: $10.00 – $50.00"
```

### Spellout (Number to Words)

Convert numbers to written words using CLDR Rule-Based Number Format (RBNF) data. This feature requires the optional `Rh.MessageFormat.CldrData.Spellout` package.

**Installation:**
```bash
dotnet add package Rh.MessageFormat.CldrData.Spellout
```

**Basic Usage:**
```csharp
// The locale's default rule set, %spellout-numbering, as in ICU
formatter.FormatMessage("{n, spellout}", new { n = 42 });
// Result: "forty-two"

formatter.FormatMessage("{n, spellout, cardinal}", new { n = 123 });
// Result: "one hundred twenty-three"

// Ordinal numbers
formatter.FormatMessage("{n, spellout, ordinal}", new { n = 1 });
// Result: "first"

formatter.FormatMessage("{n, spellout, ordinal}", new { n = 21 });
// Result: "twenty-first"

// Year formatting
formatter.FormatMessage("{n, spellout, year}", new { n = 2000 });
// Result: "two thousand"
```

**In Context:**
```csharp
formatter.FormatMessage("You have {count, spellout} items", new { count = 3 });
// Result: "You have three items"

formatter.FormatMessage("This is your {position, spellout, ordinal} visit", new { position = 5 });
// Result: "This is your fifth visit"
```

**Locale Support:**

Spellout rules are locale-specific. The package includes RBNF data for 80+ locales:

```csharp
var deFormatter = new MessageFormatter("de");
deFormatter.FormatMessage("{n, spellout}", new { n = 42 });
// Result: "zwei­und­vierzig"

var frFormatter = new MessageFormatter("fr");
frFormatter.FormatMessage("{n, spellout}", new { n = 21 });
// Result: "vingt-et-un"
```

**Without the Spellout Package:**

If the spellout package is not installed, the number is written in digits in the formatter's locale:

```csharp
// Without Rh.MessageFormat.CldrData.Spellout installed:
formatter.FormatMessage("{n, spellout}", new { n = 4200 });
// Result: "4,200"
```

In Native AOT and trimmed applications, register the package explicitly (see
[Trimming and Native AOT](#trimming-and-native-aot)).

### Nested Messages

Messages can be nested to any depth:

```csharp
var pattern = @"{gender, select,
    male {{count, plural, one {He has # apple} other {He has # apples}}}
    female {{count, plural, one {She has # apple} other {She has # apples}}}
    other {{count, plural, one {They have # apple} other {They have # apples}}}
}";

formatter.FormatMessage(pattern, new { gender = "female", count = 3 });
// Result: "She has 3 apples"
```

## Passing Variables

Variables can be passed using either anonymous objects or dictionaries:

```csharp
// Using anonymous objects (recommended for simplicity)
formatter.FormatMessage("Hello {name}, you have {count} messages", new { name = "John", count = 5 });

// Using dictionaries (for dynamic keys or complex scenarios)
var args = new Dictionary<string, object?> { ["name"] = "John", ["count"] = 5 };
formatter.FormatMessage("Hello {name}, you have {count} messages", args);

// Without variables (static text)
formatter.FormatMessage("Hello World");
```

All formatting methods support these overloads:
- `FormatMessage<T>(string pattern, T args)` - accepts anonymous types, POCOs, records, or value tuples; safe for trimming and Native AOT
- `FormatMessage(string pattern, IReadOnlyDictionary<string, object?> args)` - accepts dictionaries
- `FormatMessage(string pattern)` - static text without variables
- `FormatMessage(string pattern, object? args = null)` - accepts any object; **not** safe for trimming/Native AOT (see below)

`FormatComplexMessage` and `FormatHtmlMessage` provide the same set of overloads.

### Trimming and Native AOT

The generic overloads (`FormatMessage<T>`, `FormatComplexMessage<T>`, `FormatHtmlMessage<T>`) are
annotated with `[DynamicallyAccessedMembers]`, so the trimmer preserves the public properties and
fields of the argument type at each call site. They bind automatically whenever the compiler knows
the static type of the argument:

```csharp
// Trim/AOT safe - T is inferred as the anonymous type / POCO / record
formatter.FormatMessage("Hello {FirstName}", new { FirstName = "Mike" });
formatter.FormatMessage("Hello {FirstName}", new Person { FirstName = "Mike" });
```

The `object?`-based overloads are marked `[RequiresUnreferencedCode]`: when the argument is only
statically known as `object`, the trimmer cannot tell which members to preserve, and trimmed or
Native AOT builds emit an `IL2026` warning at the call site. In that situation pass a
`IReadOnlyDictionary<string, object?>` instead.

Two limitations to be aware of in trimmed/Native AOT applications:
- Only the members of the argument type itself are statically preserved. Members of **nested**
  complex objects may still be trimmed - use nested dictionaries with `FormatComplexMessage`
  for nested values.
- Value tuple element names are erased at runtime, so a tuple's values are exposed as
  `{Item1}`, `{Item2}`, etc.

The optional data packages (spellout, units, lists, relative time, date ranges) register themselves when
they are loaded. In a trimmed or Native AOT application nothing refers to them, so the trimmer removes them
and, for example, `{n, spellout}` writes digits. Register the packages you use on the data provider:

```csharp
var options = new MessageFormatterOptions
{
    CldrDataProvider = new CldrDataProvider()
        .UseSpellout()      // Rh.MessageFormat.CldrData.Spellout
        .UseUnits()         // Rh.MessageFormat.CldrData.Units
        .UseLists()         // Rh.MessageFormat.CldrData.Lists
        .UseRelativeTime()  // Rh.MessageFormat.CldrData.RelativeTime
        .UseDateRange()     // Rh.MessageFormat.CldrData.DateRange
};
var formatter = new MessageFormatter("en", options);
```

The extensions are in the `Rh.MessageFormat.CldrData.Services` namespace and can be called more than once.

### FormatComplexMessage - Nested Object Support

For nested objects, use `FormatComplexMessage` which flattens nested structures using `__` (double underscore) as separator:

```csharp
// Nested anonymous objects
formatter.FormatComplexMessage(
    "Hello {user__firstName} {user__lastName}!",
    new { user = new { firstName = "John", lastName = "Doe" } }
);
// Result: "Hello John Doe!"

// Deeply nested structures
formatter.FormatComplexMessage(
    "City: {address__home__city}",
    new { address = new { home = new { city = "New York" } } }
);
// Result: "City: New York"
```

`FormatMessage` and `FormatHtmlMessage` read nested values the same way, but only when the pattern has a
nested key such as `{user__name}`. Otherwise they read only the top-level values of the argument object and
format each as it is: a number or date as such, any other object with `ToString()`
(`new { v = new Version(1, 2, 3) }` gives `{v}` as `1.2.3`).

Nested values are read down to strings, numbers, dates, enums, other `IFormattable` values and collections.
An object gives its public instance properties that have a public getter, and its public instance fields; it
also keeps its own key, so `{user}` is the object itself. A dictionary gives its string keys.

- **Reference loops.** When an object refers back to an object that contains it (`node.Child.Parent == node`),
  a `MessageFormatterException` names the key of the loop. With
  `ReferenceLoopHandling = ReferenceLoopHandling.Ignore` the reference is not expanded instead: an object
  there stays a value, a dictionary is left out. The same object used twice without a loop is read twice.
- **Depth.** Values nested deeper than 64 levels fail with a `MessageFormatterException`. This covers objects
  that make a new object on each read, such as `DirectoryInfo.Root`.
- **Failed reads.** When a getter throws, a `MessageFormatterException` names the key, and its
  `InnerException` is the original exception.

### FormatHtmlMessage - Safe HTML Formatting

For messages containing HTML markup, use `FormatHtmlMessage` which HTML-escapes variable values to prevent XSS:

```csharp
formatter.FormatHtmlMessage(
    "<b>Hello {name}</b>",
    new { name = "<script>alert('xss')</script>" }
);
// Result: "<b>Hello &lt;script&gt;alert('xss')&lt;/script&gt;</b>"
```

## Configuration

### MessageFormatterOptions

```csharp
var options = new MessageFormatterOptions
{
    // IMPORTANT: DefaultFallbackLocale is null by default.
    // Set this to enable fallback when exact locale data is not found.
    DefaultFallbackLocale = "en",
    CldrDataProvider = new CldrDataProvider(),  // CLDR data source
    CultureInfoCache = new CultureInfoCache(),  // CultureInfo caching
    MaxNestingDepth = 100,                      // Deeper patterns are rejected (default 100)
    ReferenceLoopHandling = ReferenceLoopHandling.Throw  // Or Ignore: see "Nested Object Support"
};

var formatter = new MessageFormatter("de-DE", options);
```

> **Note:** `DefaultFallbackLocale` is `null` by default. If not set and the requested locale is not found, an `InvalidLocaleException` will be thrown. Set this property to enable automatic fallback to a default locale.

### Custom Formatters

Add your own formatting functions:

```csharp
var options = new MessageFormatterOptions();

// Add a custom "money" formatter
options.CustomFormatters["money"] = (value, style, locale, culture) =>
{
    if (value is decimal amount)
        return amount.ToString("C", culture);
    return value?.ToString() ?? "";
};

var formatter = new MessageFormatter("en-US", options);
var result = formatter.FormatMessage("Total: {amount, money}", new { amount = 99.99m });
// Result: "Total: $99.99"
```

Custom formatter signature:
```csharp
delegate string CustomFormatterDelegate(
    object? value,      // The value to format
    string? style,      // Optional style argument
    string locale,      // Current locale code
    CultureInfo culture // Current culture
);
```

### Tag Handlers (Rich Text)

Process HTML/Markdown-style tags in messages:

```csharp
var options = new MessageFormatterOptions();

// Add handlers for rich text tags
options.TagHandlers["bold"] = content => $"<strong>{content}</strong>";
options.TagHandlers["link"] = content => $"<a href='#'>{content}</a>";

var formatter = new MessageFormatter("en", options);
var result = formatter.FormatMessage(
    "Click <bold>here</bold> to <link>learn more</link>",
    new Dictionary<string, object?>()
);
// Result: "Click <strong>here</strong> to <a href='#'>learn more</a>"
```

## Cached Provider

For applications that format messages in multiple locales, use `MessageFormatterCachedProvider`:

```csharp
// Create a provider with pre-initialized locales
var locales = new[] { "en", "de-DE", "fr-FR", "es", "ja" };
var provider = new MessageFormatterCachedProvider(locales, options);

// Pre-load all formatters (optional, improves first-call performance)
provider.Initialize();

// Get formatter for any locale (cached automatically)
var enFormatter = provider.GetFormatter("en");
var deFormatter = provider.GetFormatter("de-DE");

// Formatters are cached and reused
var sameFormatter = provider.GetFormatter("en"); // Same instance as enFormatter
```

On-demand caching (without pre-initialization):

```csharp
var provider = new MessageFormatterCachedProvider(options);
var formatter = provider.GetFormatter("en"); // Created and cached on first call
```

## Locale Fallback

The formatter resolves locale data using the CLDR fallback chain:

1. **Exact match** - e.g., `en-GB`. `en_GB` and `EN-gb` are read as `en-GB`; extensions such as `-u-nu-arab` are ignored.
2. **CLDR parents** - e.g., `en-AU` → `en-001` → `en`, `es-MX` → `es-419` → `es`. A region where the language
   is written in another script gets that script: `zh-TW` → `zh-Hant-TW` → `zh-Hant` (never the simplified `zh`),
   `sr-ME` → `sr-Latn-ME` → `sr-Latn`.
3. **Default fallback** - Configured via `DefaultFallbackLocale` (default: `null`)

`CldrLocaleFallback.GetCandidates(locale)` returns the chain for a locale.

> **Important:** `DefaultFallbackLocale` is `null` by default. You must explicitly set it to enable fallback behavior. If no locale can be resolved and no fallback is configured, an `InvalidLocaleException` is thrown.

```csharp
// Configure fallback locale
var options = new MessageFormatterOptions
{
    DefaultFallbackLocale = "en"  // Required for fallback behavior
};

// If "en-AU" data is not available, falls back to "en"
var formatter = new MessageFormatter("en-AU", options);
```

## Escaping

Use single quotes to escape special characters:

```csharp
// Escape braces
formatter.FormatMessage("Use '{' and '}' for variables", new { });
// Result: "Use { and } for variables"

// Escape the # symbol in plural blocks
formatter.FormatMessage("{n, plural, other {'#' is the number: #}}", new { n = 5 });
// Result: "# is the number: 5"

// Double single quote for literal quote
formatter.FormatMessage("It''s working!", new { });
// Result: "It's working!"
```

## Building from Source

### Prerequisites

- .NET 8.0 SDK or later
- Bash (for CLDR data generation on Linux/macOS) or PowerShell (Windows)

### Clone and Build

```bash
git clone https://github.com/Rheopyrin/Rh.Messageformat.git
cd Rh.Messageformat
dotnet restore
dotnet build
```

### Run Tests

```bash
dotnet test
```

### Generate CLDR Locale Data

The library ships with pre-generated CLDR data. To regenerate or customize:

**Linux/macOS:**
```bash
chmod +x src/scripts/sync-cldr.sh
./src/scripts/sync-cldr.sh
```

**Windows (PowerShell):**
```powershell
.\src\scripts\sync-cldr.ps1
```

**Options:**
```bash
./src/scripts/sync-cldr.sh \
    --version 48.1.0 \              # CLDR version (default: latest)
    --locales "en,de-DE,fr-FR" \    # Specific locales (default: all)
    --working-dir /tmp/cldr \       # Working directory for downloads
    --keep-files                    # Keep downloaded files after generation
```

The generator:
1. Downloads CLDR JSON data from the official repository
2. Parses plural/ordinal rules, currency data, units, date patterns, list patterns
3. Generates optimized C# code with compiled rules (no runtime parsing)

## Project Structure

```
src/
├── Rh.MessageFormat/                    # Main library
├── Rh.MessageFormat.Abstractions/       # Interfaces and models
├── Rh.MessageFormat.CldrData/           # Core CLDR locale data (plurals, ordinals, currencies, dates)
├── Rh.MessageFormat.CldrData.Spellout/  # Optional: RBNF spellout data
├── Rh.MessageFormat.CldrData.Units/     # Optional: Unit formatting patterns
├── Rh.MessageFormat.CldrData.Lists/     # Optional: List formatting patterns
├── Rh.MessageFormat.CldrData.RelativeTime/ # Optional: Relative time patterns
├── Rh.MessageFormat.CldrData.DateRange/ # Optional: Date range/interval patterns
├── Rh.MessageFormat.CldrGenerator/      # CLDR data generator tool
└── scripts/                             # Build scripts

tests/
├── Rh.MessageFormat.Tests/                        # Unit tests
├── Rh.MessageFormat.CldrGenerator.Tests/          # Generator unit tests
└── Rh.MessageFormat.CldrGenerator.Tests.Integration/ # Integration tests
```

## NuGet Packages

### Core Packages

| Package | Description |
|---------|-------------|
| [Rh.MessageFormat](https://www.nuget.org/packages/Rh.MessageFormat/) | Main library with all formatting features |
| [Rh.MessageFormat.Abstractions](https://www.nuget.org/packages/Rh.MessageFormat.Abstractions/) | Interfaces for extensibility |
| [Rh.MessageFormat.CldrData](https://www.nuget.org/packages/Rh.MessageFormat.CldrData/) | Pre-compiled CLDR locale data (plurals, ordinals, currencies, dates) |

### Optional Packages

Optional packages provide additional CLDR data features. They auto-register via `ModuleInitializer` when referenced - no configuration needed. If not installed, the formatter gracefully falls back to default behavior.

| Package | Description |
|---------|-------------|
| [Rh.MessageFormat.CldrData.Spellout](https://www.nuget.org/packages/Rh.MessageFormat.CldrData.Spellout/) | RBNF spellout data for number-to-words conversion |
| [Rh.MessageFormat.CldrData.Units](https://www.nuget.org/packages/Rh.MessageFormat.CldrData.Units/) | Unit formatting patterns (length, duration, mass, etc.) |
| [Rh.MessageFormat.CldrData.Lists](https://www.nuget.org/packages/Rh.MessageFormat.CldrData.Lists/) | List formatting patterns (conjunction, disjunction, unit) |
| [Rh.MessageFormat.CldrData.RelativeTime](https://www.nuget.org/packages/Rh.MessageFormat.CldrData.RelativeTime/) | Relative time patterns (yesterday, in 3 days, etc.) |
| [Rh.MessageFormat.CldrData.DateRange](https://www.nuget.org/packages/Rh.MessageFormat.CldrData.DateRange/) | Date interval/range formatting patterns |

**Installation example:**
```bash
dotnet add package Rh.MessageFormat                      # Core (required)
dotnet add package Rh.MessageFormat.CldrData.Spellout    # Optional: number-to-words
dotnet add package Rh.MessageFormat.CldrData.Units       # Optional: unit formatting
```

## Performance

- **Hand-written parser** - No parser generators or regular expressions
- **Compiled plural rules** - CLDR rules pre-compiled to C# if/else chains
- **Pattern caching** - Parsed AST cached for repeated formatting
- **Lazy-loaded data** - CLDR data loaded on-demand per locale
- **StringBuilder pooling** - Reduced allocations during formatting

## License

MIT License - see [LICENSE](LICENSE) for details.

## Contributing

Contributions are welcome! Please open an issue or submit a pull request.

## Links

- [ICU Message Format Documentation](https://unicode-org.github.io/icu/userguide/format_parse/messages/)
- [CLDR Project](https://cldr.unicode.org/)
- [Unicode Plural Rules](https://cldr.unicode.org/index/cldr-spec/plural-rules)