// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tests.Tables;

/// <summary>A table test row compared by reference: a name, a size value, a type, an export identity and children.</summary>
/// <param name="name">The display name.</param>
/// <param name="size">The size column's value; null is unknown.</param>
/// <param name="type">The type identity for the type filter, or null for a structure row.</param>
/// <param name="identity">The export path, or null for a row nothing is exported for.</param>
internal sealed class TableTestRow(string name, object? size = null, string? type = null, string? identity = null)
{
    /// <summary>The display name.</summary>
    public string Name { get; } = name;

    /// <summary>The size column's value; null is unknown.</summary>
    public object? Size { get; } = size;

    /// <summary>The type identity, or null.</summary>
    public string? Type { get; } = type;

    /// <summary>The export path, or null.</summary>
    public string? Identity { get; } = identity;

    /// <summary>The children the adapter returns when this row is expanded.</summary>
    public List<TableTestRow> Children { get; } = [];

    /// <summary>Whether the row offers an expander even without children, as a container not yet read does.</summary>
    public bool Expandable { get; init; }

    /// <summary>Adds children and returns this row, for building trees inline.</summary>
    /// <param name="children">The children in source order.</param>
    /// <returns>This row.</returns>
    public TableTestRow With(params TableTestRow[] children)
    {
        Children.AddRange(children);
        return this;
    }

    /// <summary>The name, for assertion messages.</summary>
    public override string ToString() => Name;
}
