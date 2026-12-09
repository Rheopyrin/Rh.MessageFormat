# Changelog

The notable changes of each release of Rh.MessageFormat and its CLDR data packages. Versions follow
[Semantic Versioning](https://semver.org/).

## [2.0.1] - 2026-12-09

The code is the same as in 2.0.0.

### Changed

- Every package has a description and tags on NuGet, so a search for ICU, CLDR, i18n or localization finds it;
  the main package showed "Package Description" before.
- The packages link to this changelog as their release notes.

## [2.0.0] - 2026-12-07

Version 2 formats messages as ICU does, with the locale data of CLDR 49. Messages that relied on the old output
need checking: [Upgrading from 1.x](README.md#upgrading-from-1x) lists every change.

### Breaking changes

- Numbers, currencies, units, lists, durations, relative time, date ranges and number ranges follow ICU and use the
  CLDR patterns of the formatter's locale.
- The `::percent` skeleton no longer multiplies by 100 (use `::%x100` or `scale/100`), and
  `{n, number, integer}` rounds instead of truncating.
- Unknown skeleton tokens and invalid ICU syntax throw `MessageFormatterException` when the message is parsed.
- Every error, including one from a custom formatter or a tag handler, arrives as `MessageFormatterException`
  with the original as `InnerException`.
- Plural categories use the absolute value, and `#` is written in the formatter's locale with grouping
  ("1,234,567 items").
- Dates, times and week numbers use the locale's CLDR calendar and week data; date skeletons are matched to
  CLDR `availableFormats` (`::yMMMd` is "Jan 15, 2024").
- Locale data is looked up along the CLDR parent chain: `zh-TW` gets traditional Chinese, `sr-Latn` Latin.
- `SpelloutData.FormatCardinal`, `FormatOrdinal`, `FormatVerbose` and `FormatYear` take an optional format host,
  so code compiled against 1.x must be rebuilt.

### Added

- `UseSpellout()`, `UseUnits()`, `UseLists()`, `UseRelativeTime()` and `UseDateRange()` register the optional
  data packages in trimmed and Native AOT apps, where they are not loaded on their own.
- `MessageFormatterOptions.ReferenceLoopHandling` says what a reference loop in an argument object does:
  `Throw` (the default) or `Ignore`.
- `MessageFormatterOptions.MaxNestingDepth` limits how deep arguments and tags may nest in a pattern.

### Fixed

- `{n, spellout}` no longer throws for Ukrainian, and spellout uses the locale's number symbols.
- `#` in plural content keeps values such as "C#" and HTML entities intact, and `'#'` can be quoted.
- `FormatHtmlMessage` keeps numbers, dates and lists as typed values.
- Plural rules accept very small and very large numbers and match integer ranges only for integers.
- Argument objects no longer crash the process on a reference loop or a `DirectoryInfo`, no longer throw on a
  `StringBuilder`, and values such as `Version` are written with `ToString()`. `FormatMessage` reads nested
  values for `{a__b}` keys.
- The generator keeps quoted text in date patterns, and regional variants keep their own data.
- Lazily built locale data can no longer be read half-initialized by concurrent threads.

### Performance

- Durations take 0.5 µs and 272 B per call instead of 1.8 µs and 9.2 KB; numbers, dates, lists and spellout
  allocate 40-96 B per call in the common cases.
- The Units package is 8.4 MB instead of 18.8 MB, RelativeTime 2.7 MB instead of 5.6 MB, and DateRange and Lists
  are half their size: locales whose data equals their CLDR parent's share its class.

## [1.4.1] - 2026-12-06

### Fixed

- The per-locale currency pattern cache no longer grows with every distinct locale string.

## [1.4.0] - 2026-12-06

### Added

- .NET 11 target.

[2.0.1]: https://github.com/Rheopyrin/Rh.MessageFormat/compare/v2.0.0...v2.0.1
[2.0.0]: https://github.com/Rheopyrin/Rh.MessageFormat/compare/v1.4.1...v2.0.0
[1.4.1]: https://github.com/Rheopyrin/Rh.MessageFormat/compare/v1.4.0...v1.4.1
[1.4.0]: https://github.com/Rheopyrin/Rh.MessageFormat/compare/v1.3.1...v1.4.0
