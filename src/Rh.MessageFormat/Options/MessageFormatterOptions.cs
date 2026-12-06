using System;
using System.Collections.Generic;
using Rh.MessageFormat.Abstractions.Interfaces;
using Rh.MessageFormat.Caches;
using Rh.MessageFormat.CldrData.Services;
using Rh.MessageFormat.Custom;

namespace Rh.MessageFormat.Options;

/// <summary>
/// Options for configuring the MessageFormatter.
/// </summary>
public sealed class MessageFormatterOptions : IMessageFormatterOptions
{
    private static readonly MessageFormatterOptions _default = new();

    /// <summary>
    /// Gets the shared default options instance, used by formatters created without options.
    /// It can be changed to configure all such formatters. A <see cref="MessageFormatter"/> copies
    /// the options when it is created, so changes affect only formatters created afterwards.
    /// </summary>
    public static MessageFormatterOptions Default => _default;

    /// <summary>
    /// Initializes a new instance of the <see cref="MessageFormatterOptions"/> class with default values.
    /// </summary>
    public MessageFormatterOptions()
    {
        CldrDataProvider = new CldrDataProvider();
        CultureInfoCache = new CultureInfoCache();
        DefaultFallbackLocale = null;
        CustomFormatters = new Dictionary<string, CustomFormatterDelegate>(StringComparer.OrdinalIgnoreCase);
        TagHandlers = new Dictionary<string, TagHandler>(StringComparer.OrdinalIgnoreCase);
        ParserCache = new ParserCacheOptions();
    }

    /// <inheritdoc />
    public ICldrDataProvider CldrDataProvider { get; set; }

    /// <inheritdoc />
    public ICultureInfoCache CultureInfoCache { get; set; }

    /// <inheritdoc />
    public string? DefaultFallbackLocale { get; set; }

    /// <inheritdoc />
    public IDictionary<string, CustomFormatterDelegate> CustomFormatters { get; set; }

    /// <inheritdoc />
    public IDictionary<string, TagHandler> TagHandlers { get; set; }

    /// <inheritdoc />
    public bool RequireAllVariables { get; set; }

    /// <inheritdoc />
    public ParserCacheOptions ParserCache { get; set; }

    /// <inheritdoc />
    public bool IgnoreTag { get; set; }

    /// <inheritdoc />
    public int MaxNestingDepth { get; set; } = Constants.Parser.DefaultMaxNestingDepth;

    /// <inheritdoc />
    public ReferenceLoopHandling ReferenceLoopHandling { get; set; } = ReferenceLoopHandling.Throw;
}