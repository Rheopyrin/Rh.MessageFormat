using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using BitFaster.Caching.Lru;
using Rh.MessageFormat.Exceptions;
using Rh.MessageFormat.Options;

namespace Rh.MessageFormat.Formatting;

/// <summary>
/// Reads argument objects and nested dictionaries into the flat dictionaries a message is formatted with.
/// </summary>
/// <remarks>
/// Values are read down to their simple values: strings, numbers, dates, enums, any <see cref="IFormattable"/>
/// (<see cref="Version"/>, <see cref="Guid"/>) and collections. An object gives its public instance properties
/// with a public getter and its public instance fields; a dictionary gives its string keys. A reference back to
/// an object that contains it is handled by <see cref="ReferenceLoopHandling"/>, and a value that cannot be read
/// (a getter throws) fails with a <see cref="MessageFormatterException"/> whose inner exception is the cause.
/// </remarks>
public static class VariableFlattener
{
    /// <summary>
    /// The default separator used to join nested keys.
    /// </summary>
    public const string DefaultSeparator = "__";

    /// <summary>How deep values are nested at most; deeper objects (a chain that makes new objects) fail.</summary>
    private const int MaxDepth = 64;

    /// <summary>
    /// Cache for member info arrays to avoid repeated reflection calls.
    /// Uses LRU eviction with fixed capacity to prevent unbounded growth.
    /// </summary>
    private static readonly ConcurrentLru<Type, TypeAccessors> AccessorCache = new(1024);

    /// <summary>
    /// Flattens a dictionary containing nested objects into a flat dictionary.
    /// </summary>
    /// <remarks>
    /// Nested dictionaries and objects are flattened using the separator to join keys. An object also keeps its
    /// own key: <c>{user}</c> is the object (formatted with <c>ToString()</c>) and <c>{user__name}</c> its member.
    /// For example:
    /// <code>
    /// Input:  { "user": { "firstName": "John", "lastName": "Doe" }, "status": "active" }
    /// Output: { "user__firstName": "John", "user__lastName": "Doe", "status": "active" }
    /// </code>
    /// A reference loop throws a <see cref="MessageFormatterException"/>.
    /// </remarks>
    /// <param name="variables">The dictionary to flatten.</param>
    /// <param name="separator">The separator to use for joining keys. Default is "__".</param>
    /// <param name="shouldSkipFlatten">
    /// Optional predicate to determine if a value should be skipped from flattening.
    /// If the predicate returns true, the value is treated as a leaf node.
    /// </param>
    /// <returns>A new flat dictionary with all nested values.</returns>
    public static Dictionary<string, object?> FlattenVariables(
        IReadOnlyDictionary<string, object?> variables,
        string separator = DefaultSeparator,
        Func<object?, bool>? shouldSkipFlatten = null)
    {
        return FlattenVariables(variables, separator, shouldSkipFlatten, ReferenceLoopHandling.Throw);
    }

    /// <summary>
    /// Flattens a dictionary containing nested objects into a flat dictionary, handling reference loops as
    /// <paramref name="referenceLoopHandling"/> says.
    /// </summary>
    /// <param name="variables">The dictionary to flatten.</param>
    /// <param name="separator">The separator to use for joining keys.</param>
    /// <param name="shouldSkipFlatten">
    /// Optional predicate to determine if a value should be skipped from flattening.
    /// If the predicate returns true, the value is treated as a leaf node.
    /// </param>
    /// <param name="referenceLoopHandling">Whether a reference loop throws or is left unexpanded.</param>
    /// <returns>A new flat dictionary with all nested values.</returns>
    public static Dictionary<string, object?> FlattenVariables(
        IReadOnlyDictionary<string, object?> variables,
        string separator,
        Func<object?, bool>? shouldSkipFlatten,
        ReferenceLoopHandling referenceLoopHandling)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        new Walker(separator, shouldSkipFlatten, referenceLoopHandling).FlattenRoot(variables, result);
        return result;
    }

    /// <summary>
    /// Converts an object to a dictionary using reflection.
    /// Supports anonymous types, POCOs, value tuples, and any object with public properties or fields.
    /// Nested objects are recursively converted to nested dictionaries.
    /// This overload is safe for trimming and Native AOT: the generic type parameter is annotated
    /// so the compiler preserves the public properties and fields of <typeparamref name="T"/> at each call site.
    /// </summary>
    /// <remarks>
    /// This method uses reflection to read public instance properties and fields from the object.
    /// Nested complex objects (anonymous types, POCOs) are recursively converted to dictionaries.
    /// If the input is already a dictionary type, it is converted directly.
    /// <code>
    /// // Anonymous type
    /// var dict = ObjectToDictionary(new { name = "John", age = 30 });
    /// // Result: { "name": "John", "age": 30 }
    ///
    /// // Nested anonymous type
    /// var dict = ObjectToDictionary(new { user = new { name = "John" } });
    /// // Result: { "user": { "name": "John" } }
    /// </code>
    /// A reference loop throws a <see cref="MessageFormatterException"/>.
    /// Note for trimming/Native AOT: only the members of <typeparamref name="T"/> itself are
    /// statically preserved. Members of nested complex objects may be trimmed unless those types
    /// are otherwise rooted; use nested dictionaries for nesting in trimmed applications.
    /// </remarks>
    /// <typeparam name="T">The type of the object to convert. Its public properties and fields are preserved for trimming.</typeparam>
    /// <param name="obj">The object to convert. If null, returns an empty dictionary.</param>
    /// <returns>A dictionary containing the object's public properties and fields as key-value pairs.</returns>
    public static Dictionary<string, object?> ObjectToDictionary<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] T>(
        T? obj)
    {
        return ObjectToDictionary(obj, ReferenceLoopHandling.Throw);
    }

    /// <summary>
    /// Converts an object to nested dictionaries as <see cref="ObjectToDictionary{T}(T)"/> does, handling reference
    /// loops as <paramref name="referenceLoopHandling"/> says.
    /// </summary>
    /// <typeparam name="T">The type of the object to convert. Its public properties and fields are preserved for trimming.</typeparam>
    /// <param name="obj">The object to convert. If null, returns an empty dictionary.</param>
    /// <param name="referenceLoopHandling">Whether a reference loop throws or is left unexpanded.</param>
    public static Dictionary<string, object?> ObjectToDictionary<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] T>(
        T? obj, ReferenceLoopHandling referenceLoopHandling)
    {
        return new Walker(DefaultSeparator, null, referenceLoopHandling).ToNested(obj);
    }

    /// <summary>
    /// Converts an object to a dictionary using reflection.
    /// Supports anonymous types, POCOs, value tuples, and any object with public properties or fields.
    /// Nested objects are recursively converted to nested dictionaries.
    /// </summary>
    /// <remarks>
    /// This overload is not safe for trimming or Native AOT because the runtime type of
    /// <paramref name="obj"/> is not statically visible to the trimmer. Prefer the generic
    /// <see cref="ObjectToDictionary{T}(T)"/> overload, or pass a dictionary.
    /// </remarks>
    /// <param name="obj">The object to convert. If null, returns an empty dictionary.</param>
    /// <returns>A dictionary containing the object's public properties and fields as key-value pairs.</returns>
    [RequiresUnreferencedCode(
        "Uses reflection over the runtime type of 'obj', which the trimmer cannot analyze. " +
        "Use the generic ObjectToDictionary<T> overload or pass an IReadOnlyDictionary<string, object?> instead.")]
    public static Dictionary<string, object?> ObjectToDictionary(object? obj)
    {
        return new Walker(DefaultSeparator, null, ReferenceLoopHandling.Throw).ToNested(obj);
    }

    /// <summary>
    /// The top-level values of an argument object, as they are: its members, or the string keys of a dictionary.
    /// </summary>
    internal static Dictionary<string, object?> TopLevel<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] T>(
        T? obj)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (obj != null)
        {
            var sink = new TopLevelSink(result);
            ReadEntries(obj, null, DefaultSeparator, ref sink);
        }

        return result;
    }

    /// <summary>
    /// The values of an argument object and every value nested in it, by keys joined with
    /// <see cref="DefaultSeparator"/>.
    /// </summary>
    internal static Dictionary<string, object?> FlattenObject<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] T>(
        T? obj, ReferenceLoopHandling referenceLoopHandling)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (obj != null)
        {
            new Walker(DefaultSeparator, null, referenceLoopHandling).FlattenRoot(obj, result);
        }

        return result;
    }

    /// <summary>
    /// A value read as it is: a string, number, date, enum, any <see cref="IFormattable"/>, a URI, or a
    /// collection other than a dictionary (the items of a list).
    /// </summary>
    private static bool IsSimple(object value)
    {
        if (value is string || value is IFormattable || value is Uri || value is Type || value is Delegate)
        {
            return true;
        }

        var type = value.GetType();
        if (type.IsPrimitive || type.IsEnum)
        {
            return true;
        }

        return value is IEnumerable && !IsDictionary(value);
    }

    private static bool IsDictionary(object value)
    {
        return value is IReadOnlyDictionary<string, object?> || value is IDictionary<string, object?> || value is IDictionary;
    }

    /// <summary>
    /// Gives <paramref name="sink"/> the entries of a dictionary (its string keys) or the members of an object, by
    /// <paramref name="prefix"/> (the key of <paramref name="source"/>, null at the top level) and name.
    /// </summary>
    [UnconditionalSuppressMessage("ReflectionAnalysis", "IL2072:UnrecognizedReflectionPattern",
        Justification = "Top-level argument types are preserved via the DynamicallyAccessedMembers annotation " +
                        "on the generic public entry points; the non-generic entry points are marked " +
                        "RequiresUnreferencedCode. Nested complex objects are a documented limitation " +
                        "under trimming (use nested dictionaries instead).")]
    private static void ReadEntries<TSink>(object source, string? prefix, string separator, ref TSink sink)
        where TSink : struct, IEntrySink
    {
        switch (source)
        {
            case IReadOnlyDictionary<string, object?> readOnly:
                foreach (var pair in readOnly)
                {
                    sink.Add(prefix, pair.Key, pair.Value);
                }

                return;
            case IDictionary<string, object?> dictionary:
                foreach (var pair in dictionary)
                {
                    sink.Add(prefix, pair.Key, pair.Value);
                }

                return;
            case IDictionary nonGeneric:
                foreach (DictionaryEntry entry in nonGeneric)
                {
                    if (entry.Key is string key)
                    {
                        sink.Add(prefix, key, entry.Value);
                    }
                }

                return;
        }

        var accessors = GetCachedAccessors(source.GetType());
        foreach (var property in accessors.Properties)
        {
            sink.Add(prefix, property.Name, Read(source, property, prefix, separator));
        }

        foreach (var field in accessors.Fields)
        {
            sink.Add(prefix, field.Name, Read(source, field, prefix, separator));
        }
    }

    /// <summary>Reads a member; a getter that throws fails with the key of the value it gives.</summary>
    private static object? Read(object source, MemberInfo member, string? prefix, string separator)
    {
        try
        {
            return member is PropertyInfo property ? property.GetValue(source) : ((FieldInfo)member).GetValue(source);
        }
        catch (Exception ex)
        {
            var cause = ex is TargetInvocationException { InnerException: { } inner } ? inner : ex;
            throw new MessageFormatterException(
                $"Failed to read the argument '{Join(prefix, separator, member.Name)}' from {source.GetType().Name}: " +
                cause.Message, cause);
        }
    }

    private static string Join(string? prefix, string separator, string name)
    {
        return prefix == null ? name : string.Concat(prefix, separator, name);
    }

    /// <summary>Takes the entries <see cref="ReadEntries{TSink}"/> reads.</summary>
    private interface IEntrySink
    {
        void Add(string? prefix, string name, object? value);
    }

    /// <summary>Keeps top-level values as they are.</summary>
    private readonly struct TopLevelSink : IEntrySink
    {
        private readonly Dictionary<string, object?> _result;

        public TopLevelSink(Dictionary<string, object?> result) => _result = result;

        public void Add(string? prefix, string name, object? value) => _result[name] = value;
    }

    /// <summary>Flattens every value by its joined key.</summary>
    private readonly struct FlattenSink : IEntrySink
    {
        private readonly Walker _walker;
        private readonly Dictionary<string, object?> _result;

        public FlattenSink(Walker walker, Dictionary<string, object?> result)
        {
            _walker = walker;
            _result = result;
        }

        public void Add(string? prefix, string name, object? value)
        {
            _walker.FlattenValue(Join(prefix, _walker.Separator, name), value, _result);
        }
    }

    /// <summary>Converts every value to a nested dictionary by its own name.</summary>
    private readonly struct NestedSink : IEntrySink
    {
        private readonly Walker _walker;
        private readonly Dictionary<string, object?> _result;

        public NestedSink(Walker walker, Dictionary<string, object?> result)
        {
            _walker = walker;
            _result = result;
        }

        public void Add(string? prefix, string name, object? value)
        {
            _result[name] = _walker.ToNestedValue(Join(prefix, _walker.Separator, name), value);
        }
    }

    /// <summary>
    /// Gets cached properties and fields for a type, with proper trimming annotations: public instance
    /// properties with a public getter and no index parameters, and public instance fields whose name no such
    /// property has. Uses an LRU cache with fixed capacity, so all types including anonymous types are cached.
    /// </summary>
    [UnconditionalSuppressMessage("ReflectionAnalysis", "IL2070:UnrecognizedReflectionPattern",
        Justification = "The annotation on the parameter does not flow into the cache factory lambda, " +
                        "but the members are guaranteed to be preserved by the callers' annotations.")]
    private static TypeAccessors GetCachedAccessors(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] Type type)
    {
        return AccessorCache.GetOrAdd(type, static t =>
        {
            var properties = t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.GetMethod is { IsPublic: true } && p.GetIndexParameters().Length == 0)
                .ToArray();
            var fields = t.GetFields(BindingFlags.Public | BindingFlags.Instance)
                .Where(f => !properties.Any(p => p.Name == f.Name))
                .ToArray();
            return new TypeAccessors(properties, fields);
        });
    }

    /// <summary>
    /// Cached reflection members for a type.
    /// </summary>
    private sealed class TypeAccessors
    {
        public TypeAccessors(PropertyInfo[] properties, FieldInfo[] fields)
        {
            Properties = properties;
            Fields = fields;
        }

        public PropertyInfo[] Properties { get; }
        public FieldInfo[] Fields { get; }
    }

    /// <summary>
    /// Walks nested values, keeping the objects on the current path to find reference loops.
    /// </summary>
    private sealed class Walker
    {
        private readonly Func<object?, bool>? _shouldSkip;
        private readonly ReferenceLoopHandling _loopHandling;

        /// <summary>The objects whose values are being read, outermost first; created at the first nesting.</summary>
        private List<object>? _path;

        private int _depth;

        public Walker(string separator, Func<object?, bool>? shouldSkip, ReferenceLoopHandling loopHandling)
        {
            Separator = separator;
            _shouldSkip = shouldSkip;
            _loopHandling = loopHandling;
        }

        public string Separator { get; }

        /// <summary>Flattens the values of an argument object or dictionary.</summary>
        public void FlattenRoot(object root, Dictionary<string, object?> result)
        {
            if (!Enter(root, string.Empty))
            {
                return;
            }

            var sink = new FlattenSink(this, result);
            ReadEntries(root, null, Separator, ref sink);
            Leave(root);
        }

        /// <summary>Converts an argument object to nested dictionaries.</summary>
        public Dictionary<string, object?> ToNested(object? root)
        {
            var result = new Dictionary<string, object?>(StringComparer.Ordinal);
            if (root == null || !Enter(root, string.Empty))
            {
                return result;
            }

            var sink = new NestedSink(this, result);
            ReadEntries(root, null, Separator, ref sink);
            Leave(root);
            return result;
        }

        public void FlattenValue(string key, object? value, Dictionary<string, object?> result)
        {
            if (value == null || (_shouldSkip != null && _shouldSkip(value)) || IsSimple(value))
            {
                result[key] = value;
                return;
            }

            // An object is a value too ("{user}"); a dictionary is only its entries
            if (!IsDictionary(value))
            {
                result[key] = value;
            }

            if (!Enter(value, key))
            {
                return;
            }

            var sink = new FlattenSink(this, result);
            ReadEntries(value, key, Separator, ref sink);
            Leave(value);
        }

        public object? ToNestedValue(string key, object? value)
        {
            if (value == null || IsSimple(value))
            {
                return value;
            }

            if (!Enter(value, key))
            {
                return IsDictionary(value) ? null : value;
            }

            var nested = new Dictionary<string, object?>(StringComparer.Ordinal);
            var sink = new NestedSink(this, nested);
            ReadEntries(value, key, Separator, ref sink);
            Leave(value);
            return nested;
        }

        /// <summary>
        /// Starts reading the values nested in <paramref name="value"/>: false when it closes a reference loop
        /// that is ignored. Throws for a loop that is not, and for values nested too deep.
        /// </summary>
        private bool Enter(object value, string key)
        {
            if (_depth >= MaxDepth)
            {
                throw new MessageFormatterException(
                    $"The argument '{key}' is nested deeper than {MaxDepth} levels.");
            }

            if (!value.GetType().IsValueType)
            {
                if (IsOnPath(value))
                {
                    if (_loopHandling == ReferenceLoopHandling.Ignore)
                    {
                        return false;
                    }

                    throw new MessageFormatterException(
                        $"The argument '{key}' refers back to an object that contains it. Set " +
                        $"{nameof(ReferenceLoopHandling)} to {nameof(ReferenceLoopHandling.Ignore)} to leave such references out.");
                }

                (_path ??= new List<object>()).Add(value);
            }

            _depth++;
            return true;
        }

        private bool IsOnPath(object value)
        {
            if (_path == null)
            {
                return false;
            }

            foreach (var item in _path)
            {
                if (ReferenceEquals(item, value))
                {
                    return true;
                }
            }

            return false;
        }

        private void Leave(object value)
        {
            _depth--;
            if (!value.GetType().IsValueType)
            {
                _path!.RemoveAt(_path.Count - 1);
            }
        }
    }
}
