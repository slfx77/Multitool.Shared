// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Maps;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>A named folder of world catalog entries; groups nest through an explicit parent identity.</summary>
/// <remarks>The catalog resolves and validates parents; a group never owns or copies its entries.</remarks>
public sealed class WorldCatalogGroup
{
    /// <summary>Retains a stable group identity, its display label and an optional parent group identity.</summary>
    /// <param name="id">Nonblank invariant identity, unique within its catalog and compared ordinally.</param>
    /// <param name="label">Source display name or fallback caption; may be empty.</param>
    /// <param name="parentId">The containing group, or null for a root group.</param>
    /// <param name="labelResourceKey">Optional shared resource key resolved live by native controls.</param>
    /// <exception cref="ArgumentNullException">The label is null.</exception>
    /// <exception cref="ArgumentException">An identifier is blank or the group names itself as its parent.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An identifier or label exceeds the text limit.</exception>
    public WorldCatalogGroup(string id, string label, string? parentId = null, string? labelResourceKey = null)
    {
        MapValidation.Identifier(id, nameof(id));
        MapValidation.Label(label, nameof(label));
        MapValidation.OptionalIdentifier(parentId, nameof(parentId));
        MapValidation.OptionalIdentifier(labelResourceKey, nameof(labelResourceKey));
        if (string.Equals(id, parentId, StringComparison.Ordinal))
        {
            throw new ArgumentException("A world catalog group cannot contain itself.", nameof(parentId));
        }

        Id = id;
        Label = label;
        ParentId = parentId;
        LabelResourceKey = labelResourceKey;
    }

    /// <summary>Gets the invariant group identity.</summary>
    public string Id { get; }

    /// <summary>Gets the display label.</summary>
    public string Label { get; }

    /// <summary>Gets the containing group's identity, or null for a root group.</summary>
    public string? ParentId { get; }

    /// <summary>Gets an optional shared catalog key for live localization; null preserves the source label.</summary>
    public string? LabelResourceKey { get; }
}
