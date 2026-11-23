using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.Core.Documents;

/// <summary>Immutable source text or a resource message resolved by the current display catalog.</summary>
/// <remarks>Raw strings, including script code and machine identifiers, are never translated or formatted.</remarks>
public sealed class DocumentText
{
    /// <summary>Maximum substitution arguments in one message.</summary>
    public const int MaximumFormatArguments = 64;

    /// <summary>Maximum nested message depth, including raw leaf values.</summary>
    public const int MaximumNestingDepth = 16;

    /// <summary>Maximum message nodes resolved by one resource expression, counting repeated occurrences.</summary>
    public const int MaximumTextNodes = 4096;

    private readonly object?[] _arguments;
    private readonly int _depth;

    /// <summary>Retains already validated immutable text and an exclusively owned argument snapshot.</summary>
    /// <param name="value">Raw text or an invariant catalog key.</param>
    /// <param name="resource">Whether the value requires catalog resolution.</param>
    /// <param name="arguments">The privately owned argument array.</param>
    /// <param name="depth">Validated expression depth.</param>
    /// <param name="nodes">Validated total resolution nodes.</param>
    private DocumentText(string value, bool resource, object?[] arguments, int depth, int nodes)
    {
        SourceValue = value;
        IsResource = resource;
        _arguments = arguments;
        _depth = depth;
        TextNodeCount = nodes;
        RetainedCharacterCount = value.Length;
        foreach (var argument in arguments)
        {
            RetainedCharacterCount += argument switch
            {
                string text => text.Length,
                DocumentText text => text.RetainedCharacterCount,
                _ => 0
            };
        }
    }

    /// <summary>Gets retained UTF-16 code units in raw text, resource keys, string arguments, and nested expressions.</summary>
    /// <remarks>Repeated references are counted each time for conservative payload admission; catalog output is external.</remarks>
    public long RetainedCharacterCount { get; }

    /// <summary>Gets expression nodes including repeated nested occurrences, for bounded resolution and cache accounting.</summary>
    public int TextNodeCount { get; }

    /// <summary>Identifies a retained resource expression without resolving its current catalog text.</summary>
    internal bool IsResource { get; }

    /// <summary>Borrows the exact raw source text or invariant resource key for shared serialization.</summary>
    internal string SourceValue { get; }

    /// <summary>Borrows immutable retained arguments in source order without exposing a mutable array.</summary>
    internal ReadOnlySpan<object?> SourceArguments => _arguments;

    /// <summary>Retains source text exactly, including whitespace, braces, and line endings.</summary>
    /// <param name="text">An immutable source string; an empty string is valid.</param>
    /// <returns>A value whose resolution is independent of language.</returns>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    public static DocumentText Raw(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new DocumentText(text, false, [], 1, 1);
    }

    /// <summary>Snapshots a catalog message and immutable substitution values for later live localization.</summary>
    /// <param name="key">The nonempty invariant resource key.</param>
    /// <param name="arguments">Strings, immutable scalar values, nulls, or nested document text.</param>
    /// <returns>A bounded expression independent of later changes to the caller's argument array.</returns>
    /// <exception cref="ArgumentException">An argument is mutable, the key is empty, or expression limits are exceeded.</exception>
    /// <exception cref="ArgumentNullException">The argument array is null.</exception>
    /// <remarks>
    ///     Nested resources use <see cref="DocumentText" /> directly. Arbitrary objects are rejected;
    ///     adapters may explicitly snapshot their display representation with <see cref="Raw" />.
    /// </remarks>
    public static DocumentText Resource(string key, params object?[] arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Length > MaximumFormatArguments)
        {
            throw new ArgumentException("The message exceeds the format-argument limit.", nameof(arguments));
        }

        var copy = (object?[])arguments.Clone();
        var depth = 1;
        var nodes = 1;
        foreach (var argument in copy)
        {
            if (argument is DocumentText text)
            {
                depth = Math.Max(depth, text._depth + 1);
                nodes += text.TextNodeCount;
                if (depth > MaximumNestingDepth || nodes > MaximumTextNodes)
                {
                    throw new ArgumentException("The message exceeds the nested-text limit.", nameof(arguments));
                }
            }
            else if (!IsImmutableScalar(argument))
            {
                throw new ArgumentException("Format arguments must be immutable scalar values or DocumentText.",
                    nameof(arguments));
            }
        }

        return new DocumentText(key, true, copy, depth, nodes);
    }

    /// <summary>Resolves resource labels using one catalog while returning raw source text unchanged.</summary>
    /// <param name="catalog">The current display catalog; its culture controls scalar formatting.</param>
    /// <returns>Display text without modifying this document or the process culture.</returns>
    /// <exception cref="ArgumentNullException">The catalog is null.</exception>
    /// <exception cref="FormatException">A catalog resource has an invalid composite format.</exception>
    public string Resolve(IStringCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (!IsResource)
        {
            return SourceValue;
        }

        if (_arguments.Length == 0)
        {
            return catalog.GetString(SourceValue);
        }

        var resolved = new object?[_arguments.Length];
        for (var index = 0; index < resolved.Length; index++)
        {
            resolved[index] = _arguments[index] is DocumentText text ? text.Resolve(catalog) : _arguments[index];
        }

        return catalog.Format(SourceValue, resolved);
    }

    /// <summary>Admits known immutable scalar format values without retaining mutable application objects.</summary>
    /// <param name="value">One copied substitution value.</param>
    /// <returns>True when the value cannot change after the expression is constructed.</returns>
    private static bool IsImmutableScalar(object? value)
    {
        return value is null or string or char or bool
            or byte or sbyte or short or ushort or int or uint or long or ulong or Int128 or UInt128
            or nint or nuint or Half or float or double or decimal or DateTime or DateTimeOffset
            or DateOnly or TimeOnly or TimeSpan or Guid or Enum;
    }
}
