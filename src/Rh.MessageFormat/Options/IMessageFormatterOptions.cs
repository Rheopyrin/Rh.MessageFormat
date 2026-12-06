using System.Collections.Generic;
using Rh.MessageFormat.Abstractions.Interfaces;
using Rh.MessageFormat.Custom;

namespace Rh.MessageFormat.Options;

/// <summary>
/// Options for configuring the MessageFormatter.
/// </summary>
public interface IMessageFormatterOptions
{
    /// <summary>
    /// Gets the CLDR data provider for locale data.
    /// </summary>
    ICldrDataProvider CldrDataProvider { get; }

    /// <summary>
    /// Gets the culture info cache.
    /// </summary>
    ICultureInfoCache CultureInfoCache { get; }

    /// <summary>
    /// Gets the default fallback locale when requested locale is not found.
    /// When null, an exception is thrown for unsupported locales.
    /// </summary>
    string? DefaultFallbackLocale { get; }

    /// <summary>
    /// Gets the custom formatters registered by the consumer.
    /// </summary>
    IDictionary<string, CustomFormatterDelegate> CustomFormatters { get; }

    /// <summary>
    /// Gets the tag handlers registered by the consumer for rich text formatting.
    /// </summary>
    IDictionary<string, TagHandler> TagHandlers { get; }

    /// <summary>
    /// Gets a value indicating whether to throw an exception when a variable
    /// referenced in the message pattern is not found in the provided arguments.
    /// When false (default), missing variables are treated as empty strings.
    /// </summary>
    bool RequireAllVariables { get; }

    /// <summary>
    /// Gets the parser cache options for caching parsed messages.
    /// </summary>
    ParserCacheOptions ParserCache { get; }

    /// <summary>
    /// Gets a value indicating whether to ignore tag syntax in message patterns.
    /// When true, tags like &lt;b&gt; are treated as literal text instead of rich text elements.
    /// When false (default), tags are processed by registered tag handlers.
    /// </summary>
    bool IgnoreTag { get; }

    /// <summary>
    /// Gets the maximum nesting depth of arguments and tags in a message pattern (100 by default).
    /// A deeper pattern is rejected with a <see cref="Exceptions.MessageFormatterException"/>, which
    /// protects against stack overflow from untrusted patterns.
    /// </summary>
    int MaxNestingDepth => Constants.Parser.DefaultMaxNestingDepth;

    /// <summary>
    /// Gets what to do when an argument object refers back to an object that contains it while its nested
    /// values are read for <c>{a__b}</c> keys: throw (the default) or leave the reference unexpanded.
    /// </summary>
    ReferenceLoopHandling ReferenceLoopHandling => ReferenceLoopHandling.Throw;
}