// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Documents;

/// <summary>An immutable name/value row with optional ordered child properties and explicit localization.</summary>
/// <remarks>
///     Children own copied membership, not source leases or domain objects. Shared subtrees count once per
///     occurrence.
/// </remarks>
public sealed class DocumentProperty
{
    /// <summary>The maximum number of property levels, including a root, admitted without recursive traversal.</summary>
    public const int MaximumDepth = 32;

    /// <summary>Retains non-null immutable label and value expressions for an ordinary leaf.</summary>
    /// <param name="name">The display field name.</param>
    /// <param name="value">The display value or invariant source text.</param>
    /// <exception cref="ArgumentNullException">Either text expression is null.</exception>
    public DocumentProperty(DocumentText name, DocumentText value) : this(name, value, null)
    {
    }

    /// <summary>Copies bounded children and computes subtree size and depth from already immutable child summaries.</summary>
    /// <param name="name">The display field name.</param>
    /// <param name="value">The display value or invariant source text.</param>
    /// <param name="children">
    ///     Optional child occurrences in source order; repeated labels and repeated child objects are
    ///     valid.
    /// </param>
    /// <exception cref="ArgumentNullException">Either text expression is null.</exception>
    /// <exception cref="ArgumentException">A child is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The subtree exceeds the document row budget or maximum depth.</exception>
    /// <remarks>
    ///     Lazy input stops at the first excessive occurrence and its iterator is disposed. Cached summaries avoid
    ///     repeated DAG traversal.
    /// </remarks>
    public DocumentProperty(DocumentText name, DocumentText value, IEnumerable<DocumentProperty>? children)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);
        var rows = 1;
        var depth = 1;
        List<DocumentProperty>? copy = null;
        if (children is not null)
        {
            foreach (var child in children)
            {
                if (rows == StructuredDocument.MaximumRows)
                {
                    throw new ArgumentOutOfRangeException(nameof(children),
                        "The property exceeds the document row limit.");
                }

                if (child is null)
                {
                    throw new ArgumentException("Property children cannot contain null rows.", nameof(children));
                }

                if (child.RowCount > StructuredDocument.MaximumRows - rows || child.Depth >= MaximumDepth)
                {
                    throw new ArgumentOutOfRangeException(nameof(children),
                        "The property exceeds the row or depth limit.");
                }

                copy ??= [];
                copy.Add(child);
                rows += child.RowCount;
                depth = Math.Max(depth, child.Depth + 1);
            }
        }

        Name = name;
        Value = value;
        Children = copy is null ? Array.Empty<DocumentProperty>() : copy.AsReadOnly();
        RowCount = rows;
        Depth = depth;
    }

    /// <summary>Gets the field's immutable display name.</summary>
    public DocumentText Name { get; }

    /// <summary>Gets the field's immutable value or collapsed summary.</summary>
    public DocumentText Value { get; }

    /// <summary>Gets copied ordered child occurrences, empty for the original two-argument leaf constructor.</summary>
    public IReadOnlyList<DocumentProperty> Children { get; }

    /// <summary>Gets the cached size including every repeated child occurrence, for constant-time aggregate admission.</summary>
    internal int RowCount { get; }

    /// <summary>Gets the cached longest root-to-leaf property depth.</summary>
    internal int Depth { get; }
}
