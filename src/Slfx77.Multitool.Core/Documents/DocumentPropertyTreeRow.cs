// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Documents;

/// <summary>One immutable property occurrence with a label-independent path within its containing document.</summary>
public sealed class DocumentPropertyTreeRow
{
    /// <summary>Retains copied presentation data and its ordinal position without acquiring a source owner.</summary>
    /// <param name="property">The immutable property occurrence.</param>
    /// <param name="path">The group-qualified root and child ordinal path.</param>
    /// <param name="parentPath">The parent occurrence path, or null for a root.</param>
    /// <param name="depth">Zero-based property nesting depth.</param>
    internal DocumentPropertyTreeRow(DocumentProperty property, string path, string? parentPath, int depth)
    {
        Property = property;
        Path = path;
        ParentPath = parentPath;
        Depth = depth;
    }

    /// <summary>Gets the immutable label, value and copied child membership.</summary>
    public DocumentProperty Property { get; }

    /// <summary>Gets a path derived only from source collection ordinals, never display labels.</summary>
    public string Path { get; }

    /// <summary>Gets the parent occurrence path, or null for roots in facts, properties or a named section.</summary>
    public string? ParentPath { get; }

    /// <summary>Gets zero-based nesting depth; roots in separate sections remain independent.</summary>
    public int Depth { get; }
}
