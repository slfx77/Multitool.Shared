// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Workflows;

/// <summary>Retains either untranslated status text or a resource key and captured formatting arguments.</summary>
/// <remarks>Argument arrays are copied; their values must be immutable display data, not owned resources.</remarks>
public sealed class WorkflowStatusMessage
{
    /// <summary>Creates one validated raw or keyed display message without formatting it.</summary>
    /// <param name="text">Raw text, or null for a resource message.</param>
    /// <param name="resourceKey">The resource key, or null for a raw message.</param>
    /// <param name="arguments">The already copied argument array.</param>
    private WorkflowStatusMessage(string? text, string? resourceKey, object?[] arguments)
    {
        Text = text;
        ResourceKey = resourceKey;
        Arguments = Array.AsReadOnly(arguments);
    }

    /// <summary>Gets exact untranslated text, including an intentional empty value, or null for a keyed message.</summary>
    public string? Text { get; }

    /// <summary>Gets the invariant resource key, or null for a raw message.</summary>
    public string? ResourceKey { get; }

    /// <summary>Gets read-only captured arguments; the receiving UI formats them with its existing localization owner.</summary>
    public IReadOnlyList<object?> Arguments { get; }

    /// <summary>Captures raw display text without translating or parsing it.</summary>
    /// <param name="text">Exact display text; an empty string is permitted.</param>
    /// <returns>A raw message without resource arguments.</returns>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    public static WorkflowStatusMessage Raw(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new WorkflowStatusMessage(text, null, Array.Empty<object?>());
    }

    /// <summary>Captures a resource key and a copy of its arguments for later live localization.</summary>
    /// <param name="key">The nonblank invariant resource key.</param>
    /// <param name="arguments">Immutable display values; the array itself is copied before return.</param>
    /// <returns>A keyed message that has not yet been translated.</returns>
    /// <exception cref="ArgumentNullException">The key or argument array is null.</exception>
    /// <exception cref="ArgumentException">The key is blank.</exception>
    public static WorkflowStatusMessage Resource(string key, params object?[] arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(arguments);
        return new WorkflowStatusMessage(null, key, (object?[])arguments.Clone());
    }
}
