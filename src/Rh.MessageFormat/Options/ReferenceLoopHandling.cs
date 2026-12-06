namespace Rh.MessageFormat.Options;

/// <summary>
/// What to do when an argument object refers back to an object that contains it (<c>node.Parent.Child == node</c>)
/// while its nested values are read for <c>{a__b}</c> keys.
/// </summary>
public enum ReferenceLoopHandling
{
    /// <summary>
    /// Throw a <see cref="Exceptions.MessageFormatterException"/> that names the key of the loop. The default.
    /// </summary>
    Throw = 0,

    /// <summary>
    /// Do not read the nested values of the reference that closes the loop. An object there is kept as a value
    /// (formatted with <c>ToString()</c>), a dictionary is left out.
    /// </summary>
    Ignore = 1
}
