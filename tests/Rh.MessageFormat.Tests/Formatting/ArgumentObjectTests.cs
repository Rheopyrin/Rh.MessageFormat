using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Rh.MessageFormat.Exceptions;
using Rh.MessageFormat.Formatting;
using Rh.MessageFormat.Options;
using Rh.MessageFormat.Tests.Mocks;
using Xunit;

namespace Rh.MessageFormat.Tests.Formatting;

/// <summary>
/// How argument objects are read: top-level values unless the pattern has a nested key, public getters and fields
/// only, reference loops and values that cannot be read.
/// </summary>
public class ArgumentObjectTests
{
    private readonly MessageFormatter _formatter = new("en", TestOptions.WithEnglish());

    #region Top-level values

    [Fact]
    public void FormatMessage_ObjectValue_UsesToString()
    {
        Assert.Equal("v1.2.3", _formatter.FormatMessage("v{v}", new { v = new Version(1, 2, 3) }));
    }

    [Fact]
    public void FormatMessage_StringBuilderValue_UsesToString()
    {
        Assert.Equal("abc", _formatter.FormatMessage("{sb}", new { sb = new StringBuilder("abc") }));
    }

    [Fact]
    public void FormatMessage_ReferenceLoopWithoutNestedKeys_DoesNotReadNestedValues()
    {
        var node = Node.Loop("a");

        Assert.Equal("Node a", _formatter.FormatMessage("{node}", new { node }));
        Assert.Equal("<b>Node a</b>", _formatter.FormatHtmlMessage("<b>{node}</b>", new { node }));
    }

    [Fact]
    public void FormatMessage_NestedKey_ReadsNestedValues()
    {
        var values = new { user = new { name = "John", address = new { city = "Kyiv" } } };

        Assert.Equal("John, Kyiv", _formatter.FormatMessage("{user__name}, {user__address__city}", values));
        Assert.Equal("<b>John</b>", _formatter.FormatHtmlMessage("<b>{user__name}</b>", values));
    }

    [Fact]
    public void FormatMessage_NestedKeyInPluralCase_ReadsNestedValues()
    {
        var values = new { n = 2, user = new { name = "John" } };

        Assert.Equal("John has 2",
            _formatter.FormatMessage("{n, plural, other {{user__name} has #}}", values));
    }

    [Fact]
    public void FormatMessage_NestedRangeEnd_ReadsNestedValues()
    {
        var values = new { range = new { from = 3, to = 5 } };

        Assert.Equal("3–5", _formatter.FormatMessage("{range__from, numberRange, range__to}", values));
    }

    #endregion

    #region Members

    [Fact]
    public void FormatComplexMessage_ObjectValue_KeepsItsOwnKey()
    {
        var values = new { sb = new StringBuilder("abc") };

        Assert.Equal("abc 3", _formatter.FormatComplexMessage("{sb} {sb__Length}", values));
    }

    [Fact]
    public void FlattenVariables_IndexerAndPrivateGetter_AreNotRead()
    {
        var input = new Dictionary<string, object?> { ["data"] = new WithHiddenMembers() };

        var result = VariableFlattener.FlattenVariables(input);

        Assert.Equal("shown", result["data__Shown"]);
        Assert.False(result.ContainsKey("data__Hidden"));
        Assert.False(result.ContainsKey("data__Item"));
    }

    [Fact]
    public void FormatComplexMessage_GetterThrows_ThrowsWithCause()
    {
        var ex = Assert.Throws<MessageFormatterException>(() =>
            _formatter.FormatComplexMessage("{data__Broken}", new { data = new WithBrokenGetter() }));

        Assert.Contains("data__Broken", ex.Message);
        Assert.IsType<InvalidOperationException>(ex.InnerException);
    }

    [Fact]
    public void FlattenVariables_SameObjectTwice_IsNotALoop()
    {
        var shared = new { name = "x" };
        var input = new Dictionary<string, object?> { ["a"] = shared, ["b"] = shared };

        var result = VariableFlattener.FlattenVariables(input);

        Assert.Equal("x", result["a__name"]);
        Assert.Equal("x", result["b__name"]);
    }

    #endregion

    #region Reference loops

    [Fact]
    public void FormatComplexMessage_ReferenceLoop_ThrowsByDefault()
    {
        var ex = Assert.Throws<MessageFormatterException>(() =>
            _formatter.FormatComplexMessage("{node__Name}", new { node = Node.Loop("a") }));

        Assert.Contains("node__Child__Parent", ex.Message);
    }

    [Fact]
    public void FormatMessage_NestedKeyAndReferenceLoop_ThrowsByDefault()
    {
        Assert.Throws<MessageFormatterException>(() =>
            _formatter.FormatMessage("{node__Name}", new { node = Node.Loop("a") }));
    }

    [Fact]
    public void FormatComplexMessage_ReferenceLoopIgnored_StopsAtTheLoop()
    {
        var options = TestOptions.WithEnglish();
        options.ReferenceLoopHandling = ReferenceLoopHandling.Ignore;
        var formatter = new MessageFormatter("en", options);

        var result = formatter.FormatComplexMessage("{node__Name} {node__Child__Name} {node__Child__Parent}",
            new { node = Node.Loop("a") });

        Assert.Equal("a a-child Node a", result);
    }

    [Fact]
    public void FlattenVariables_DictionaryContainingItself_FollowsTheOption()
    {
        var input = new Dictionary<string, object?> { ["name"] = "root" };
        input["self"] = input;

        Assert.Throws<MessageFormatterException>(() => VariableFlattener.FlattenVariables(input));

        var result = VariableFlattener.FlattenVariables(input, VariableFlattener.DefaultSeparator, null,
            ReferenceLoopHandling.Ignore);
        Assert.Equal("root", result["name"]);
        Assert.False(result.ContainsKey("self"));
    }

    [Fact]
    public void ObjectToDictionary_ReferenceLoopIgnored_KeepsTheObject()
    {
        var node = Node.Loop("a");

        var result = VariableFlattener.ObjectToDictionary(node, ReferenceLoopHandling.Ignore);

        var child = Assert.IsType<Dictionary<string, object?>>(result["Child"]);
        Assert.Same(node, child["Parent"]);
        Assert.Throws<MessageFormatterException>(() => VariableFlattener.ObjectToDictionary(node));
    }

    [Fact]
    public void FormatComplexMessage_EndlessNewObjects_ThrowsInsteadOfOverflowing()
    {
        var options = TestOptions.WithEnglish();
        options.ReferenceLoopHandling = ReferenceLoopHandling.Ignore;
        var formatter = new MessageFormatter("en", options);

        Assert.Throws<MessageFormatterException>(() =>
            formatter.FormatComplexMessage("{chain__Value}", new { chain = new Chain(0) }));
    }

    [Fact]
    public void FormatComplexMessage_DirectoryInfo_ThrowsInsteadOfOverflowing()
    {
        Assert.Throws<MessageFormatterException>(() =>
            _formatter.FormatComplexMessage("{dir__Name}", new { dir = new DirectoryInfo(Path.GetTempPath()) }));
    }

    #endregion

    private sealed class Node
    {
        public string Name { get; init; } = "";
        public Node? Parent { get; set; }
        public Node? Child { get; set; }

        public static Node Loop(string name)
        {
            var node = new Node { Name = name };
            node.Child = new Node { Name = name + "-child", Parent = node };
            return node;
        }

        public override string ToString() => "Node " + Name;
    }

    /// <summary>Each value makes a new one: there is no loop, only endless nesting.</summary>
    private sealed class Chain
    {
        public Chain(int value) => Value = value;

        public int Value { get; }
        public Chain Next => new(Value + 1);
    }

    private sealed class WithHiddenMembers
    {
        public string Shown { get; } = "shown";
        public string Hidden { private get; set; } = "hidden";
        public string this[int index] => "item";
    }

    private sealed class WithBrokenGetter
    {
        public string Broken => throw new InvalidOperationException("No value");
    }
}
