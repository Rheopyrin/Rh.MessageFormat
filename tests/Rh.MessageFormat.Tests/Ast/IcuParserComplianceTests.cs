using System;
using System.Collections.Generic;
using Rh.MessageFormat.Exceptions;
using Rh.MessageFormat.Options;
using Rh.MessageFormat.Tests.Mocks;
using Xunit;

namespace Rh.MessageFormat.Tests.Ast;

/// <summary>
/// Parser and error behaviour that follows ICU MessageFormat.
/// </summary>
public class IcuParserComplianceTests
{
    private readonly MessageFormatter _formatter = new("en", TestOptions.WithEnglish());

    private static Dictionary<string, object?> Args(params (string Key, object? Value)[] values)
    {
        var args = new Dictionary<string, object?>();
        foreach (var (key, value) in values)
        {
            args[key] = value;
        }

        return args;
    }

    #region Quoting

    [Theory]
    [InlineData("{g, select, other {'{'}}", "{")]
    [InlineData("{g, select, other {'}'}}", "}")]
    [InlineData("{g, select, other {a '{b}' c}}", "a {b} c")]
    [InlineData("It''s '{'literal'}'", "It's {literal}")]
    [InlineData("'{''}'", "{'}")]
    [InlineData("don't", "don't")]
    [InlineData("'#' outside plural", "'#' outside plural")]
    [InlineData("'{unclosed", "{unclosed")]
    public void Quoting_FollowsIcuRules(string pattern, string expected)
    {
        Assert.Equal(expected, _formatter.FormatMessage(pattern, Args(("g", "x"))));
    }

    [Theory]
    [InlineData("{n, plural, other {'{'#'}'}}", "{5}")]
    [InlineData("{n, plural, other {'#' is #}}", "# is 5")]
    [InlineData("{n, plural, other {''#}}", "'5")]
    [InlineData("{n, plural, other {# for {t}}}", "5 for C#")]
    [InlineData("{n, plural, other {{t} then #}}", "C# then 5")]
    public void Pound_IsParsedNotReplacedInOutput(string pattern, string expected)
    {
        Assert.Equal(expected, _formatter.FormatMessage(pattern, Args(("n", 5), ("t", "C#"))));
    }

    [Fact]
    public void Pound_UsesFormatterLocaleAndGrouping()
    {
        var result = _formatter.FormatMessage("{n, plural, other {# items}}", Args(("n", 1234567)));

        Assert.Equal("1,234,567 items", result);
    }

    [Fact]
    public void Pound_InNestedSelect_UsesEnclosingPluralNumber()
    {
        var result = _formatter.FormatMessage(
            "{n, plural, other {{g, select, other {# for {g}}}}}",
            Args(("n", 3), ("g", "x")));

        Assert.Equal("3 for x", result);
    }

    [Fact]
    public void Pound_WithOffset_UsesValueMinusOffset()
    {
        var result = _formatter.FormatMessage(
            "{n, plural, offset: 1 =0 {nobody} one {you} other {you and # others}}",
            Args(("n", 3)));

        Assert.Equal("you and 2 others", result);
    }

    [Fact]
    public void Pound_InTagHandlerOutput_IsNotReplaced()
    {
        var options = TestOptions.WithEnglish();
        options.TagHandlers["link"] = content => $"<a href=\"#top\">{content}</a>";
        var formatter = new MessageFormatter("en", options);

        var result = formatter.FormatMessage("{n, plural, other {<link>#</link>}}", Args(("n", 5)));

        Assert.Equal("<a href=\"#top\">5</a>", result);
    }

    [Fact]
    public void TagContent_HandlesApostrophes()
    {
        var result = _formatter.FormatMessage("<b>it''s '{x}'</b>", Args());

        Assert.Equal("it's {x}", result);
    }

    #endregion

    #region Tags inside plural and select

    [Fact]
    public void HtmlMessage_KeepsTagsInsidePlural()
    {
        var result = _formatter.FormatHtmlMessage("{n, plural, other {<b>#</b> items}}", Args(("n", 3)));

        Assert.Equal("<b>3</b> items", result);
    }

    [Fact]
    public void HtmlMessage_KeepsTagsWithAttributesInsideSelect()
    {
        var result = _formatter.FormatHtmlMessage(
            "{g, select, other {<a href=\"x\">{name}</a>}}",
            Args(("g", "x"), ("name", "<Tom>")));

        Assert.Equal("<a href=\"x\">&lt;Tom&gt;</a>", result);
    }

    [Fact]
    public void IgnoreTagOption_AppliesInsidePlural()
    {
        var options = TestOptions.WithEnglish();
        options.IgnoreTag = true;
        var formatter = new MessageFormatter("en", options);

        var result = formatter.FormatMessage("{n, plural, other {<b>#</b>}}", Args(("n", 2)));

        Assert.Equal("<b>2</b>", result);
    }

    #endregion

    #region Syntax accepted as in ICU

    [Theory]
    [InlineData("{n, plural, offset: 1 other {#}}", "4")]
    [InlineData("{n, plural, offset:1 other {#}}", "4")]
    [InlineData("{n, plural, OFFSET:1 other {#}}", "4")]
    public void Offset_AllowsWhitespaceAndAnyCase(string pattern, string expected)
    {
        Assert.Equal(expected, _formatter.FormatMessage(pattern, Args(("n", 5))));
    }

    [Theory]
    [InlineData("{n, PLURAL, one {one} other {many}}", "many")]
    [InlineData("{n, Plural, one {one} other {many}}", "many")]
    [InlineData("{g, SELECT, x {X} other {O}}", "X")]
    [InlineData("{n, SelectOrdinal, one {#st} other {#th}}", "5th")]
    [InlineData("{n, NUMBER}", "5")]
    public void ArgumentTypes_AreCaseInsensitive(string pattern, string expected)
    {
        Assert.Equal(expected, _formatter.FormatMessage(pattern, Args(("n", 5), ("g", "x"))));
    }

    #endregion

    #region Syntax rejected as in ICU

    [Theory]
    [InlineData("a } b")]
    [InlineData("}")]
    [InlineData("{n, plural, other {y} !!}")]
    [InlineData("{n, plural, one {a} one {b} other {c}}")]
    [InlineData("{g, select, a {x} a {y} other {z}}")]
    [InlineData("{n, plural, one {a}}")]
    [InlineData("{g, select, a {x}}")]
    [InlineData("{n, selectordinal, one {#st}}")]
    [InlineData("{n, plural, offset:x other {#}}")]
    [InlineData("{n, plural, = {a} other {b}}")]
    [InlineData("{g, select, =1 {a} other {b}}")]
    [InlineData("{}")]
    [InlineData("{n, }")]
    [InlineData("{n x}")]
    [InlineData("</b>")]
    [InlineData("{n, plural, other {a</b>}}")]
    public void InvalidSyntax_ThrowsMessageFormatterException(string pattern)
    {
        Assert.Throws<MessageFormatterException>(() =>
            _formatter.FormatMessage(pattern, Args(("n", 1), ("g", "a"))));
    }

    [Fact]
    public void DuplicateOption_ErrorNamesTheOption()
    {
        var ex = Assert.Throws<MessageFormatterException>(() =>
            _formatter.FormatMessage("{n, plural, one {a} one {b} other {c}}", Args(("n", 1))));

        Assert.Contains("Duplicate option 'one'", ex.Message);
    }

    [Fact]
    public void ErrorInNestedBlock_ReportsPositionInWholePattern()
    {
        var ex = Assert.Throws<MessageFormatterException>(() =>
            _formatter.FormatMessage("{g, select, other {\n  {n, plural, one {a}}}}", Args(("g", "x"), ("n", 1))));

        Assert.Contains("line 2, column 3", ex.Message);
    }

    [Fact]
    public void DeepNesting_ThrowsMessageFormatterException()
    {
        var pattern = string.Concat(System.Linq.Enumerable.Repeat("{g, select, other {", 200)) +
                      "x" + new string('}', 400);

        Assert.Throws<MessageFormatterException>(() => _formatter.FormatMessage(pattern, Args(("g", "a"))));
    }

    [Fact]
    public void MaxNestingDepth_ComesFromOptions()
    {
        var pattern = "{g, select, other {{g, select, other {{g, select, other {x}}}}}}";
        var shallow = new MessageFormatter("en", new MessageFormatterOptions { MaxNestingDepth = 2 });
        var deep = new MessageFormatter("en", new MessageFormatterOptions { MaxNestingDepth = 3 });

        var ex = Assert.Throws<MessageFormatterException>(() => shallow.FormatMessage(pattern, Args(("g", "a"))));
        Assert.Contains("nested more than 2 levels", ex.Message);
        Assert.Equal("x", deep.FormatMessage(pattern, Args(("g", "a"))));
    }

    [Fact]
    public void MaxNestingDepth_BelowOne_Throws()
    {
        Assert.Throws<ArgumentException>(() => new MessageFormatter("en", new MessageFormatterOptions { MaxNestingDepth = 0 }));
    }

    #endregion

    #region Exceptions

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    public void Plural_NonNumericString_ThrowsMessageFormatterException(string value)
    {
        Assert.Throws<MessageFormatterException>(() =>
            _formatter.FormatMessage("{n, plural, other {#}}", Args(("n", value))));
    }

    [Fact]
    public void Plural_ArbitraryObject_ThrowsMessageFormatterException()
    {
        Assert.Throws<MessageFormatterException>(() =>
            _formatter.FormatMessage("{n, plural, other {#}}", Args(("n", new object()))));
    }

    [Fact]
    public void CustomFormatterException_IsWrappedWithInner()
    {
        var options = TestOptions.WithEnglish();
        var original = new ArgumentException("from user code");
        options.CustomFormatters["boom"] = (_, _, _, _) => throw original;
        var formatter = new MessageFormatter("en", options);

        var ex = Assert.Throws<MessageFormatterException>(() => formatter.FormatMessage("{x, boom}", Args(("x", 1))));

        Assert.Same(original, ex.InnerException);
        Assert.Contains("boom", ex.Message);
    }

    [Fact]
    public void TagHandlerException_IsWrappedWithInner()
    {
        var options = TestOptions.WithEnglish();
        var original = new InvalidOperationException("handler failed");
        options.TagHandlers["b"] = _ => throw original;
        var formatter = new MessageFormatter("en", options);

        var ex = Assert.Throws<MessageFormatterException>(() => formatter.FormatMessage("<b>x</b>", Args()));

        Assert.Same(original, ex.InnerException);
    }

    [Fact]
    public void MessageFormatterException_IsThrownAsIs()
    {
        var options = TestOptions.WithEnglish();
        var original = new MessageFormatterException("from user code");
        options.CustomFormatters["mfe"] = (_, _, _, _) => throw original;
        options.TagHandlers["b"] = _ => throw original;
        var formatter = new MessageFormatter("en", options);

        Assert.Same(original, Assert.Throws<MessageFormatterException>(() => formatter.FormatMessage("{x, mfe}", Args(("x", 1)))));
        Assert.Same(original, Assert.Throws<MessageFormatterException>(() => formatter.FormatMessage("<b>x</b>", Args())));
    }

    [Fact]
    public void AnyFormattingException_IsWrappedWithInner()
    {
        var options = TestOptions.WithEnglish();
        options.CustomFormatters["npe"] = (_, _, _, _) => throw new NullReferenceException();
        var formatter = new MessageFormatter("en", options);

        var ex = Assert.Throws<MessageFormatterException>(() => formatter.FormatMessage("{x, npe}", Args(("x", 1))));

        Assert.IsType<NullReferenceException>(ex.InnerException);
    }

    [Fact]
    public void NullPattern_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => _formatter.FormatMessage(null!, Args()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void SmallParserCacheCapacity_DoesNotThrow(int capacity)
    {
        var options = TestOptions.WithEnglish();
        options.ParserCache.MaxCapacity = capacity;
        var formatter = new MessageFormatter("en", options);

        Assert.Equal("x", formatter.FormatMessage("x", Args()));
    }

    #endregion

    #region Options are copied

    [Fact]
    public void CustomFormattersAddedAfterCreation_AreNotUsed()
    {
        var options = TestOptions.WithEnglish();
        options.CustomFormatters["a"] = (v, _, _, _) => "A";
        var formatter = new MessageFormatter("en", options);
        options.CustomFormatters["b"] = (v, _, _, _) => "B";

        var result = formatter.FormatMessage("{x, a}{x, b}", Args(("x", "v")));

        Assert.Equal("Av", result);
    }

    [Fact]
    public void FormatterCreatedWithoutFormatters_IgnoresLaterAdditions()
    {
        var options = TestOptions.WithEnglish();
        var formatter = new MessageFormatter("en", options);
        options.CustomFormatters["a"] = (v, _, _, _) => "A";

        Assert.Equal("v", formatter.FormatMessage("{x, a}", Args(("x", "v"))));
    }

    [Fact]
    public void CustomFormatterLookup_KeepsComparerOfOptionsDictionary()
    {
        var options = TestOptions.WithEnglish();
        options.CustomFormatters = new Dictionary<string, Custom.CustomFormatterDelegate>(StringComparer.Ordinal)
        {
            ["Up"] = (v, _, _, _) => v?.ToString()?.ToUpperInvariant() ?? string.Empty
        };
        var formatter = new MessageFormatter("en", options);

        Assert.Equal("X|x", formatter.FormatMessage("{x, Up}|{x, up}", Args(("x", "x"))));
    }

    #endregion

    #region HTML messages keep typed values

    [Fact]
    public void HtmlMessage_FormatsNumbersWithFormatterLocale()
    {
        var result = _formatter.FormatHtmlMessage("<b>{n, number}</b>", Args(("n", 1234.5)));

        Assert.Equal("<b>1,234.5</b>", result);
    }

    [Fact]
    public void HtmlMessage_EscapesStringsInLists()
    {
        var result = _formatter.FormatHtmlMessage("{items, list}", Args(("items", new[] { "<a>", "b&c" })));

        Assert.Contains("&lt;a&gt;", result);
        Assert.Contains("b&amp;c", result);
    }

    [Fact]
    public void HtmlMessage_EscapesObjectToString()
    {
        var result = _formatter.FormatHtmlMessage("{x}", Args(("x", new Markup())));

        Assert.Equal("&lt;script&gt;", result);
    }

    private sealed class Markup
    {
        public override string ToString() => "<script>";
    }

    #endregion
}
