// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>Classifies what a world catalog entry represents; the adapter chooses it, nothing is inferred.</summary>
/// <remarks>Values are appended only, so stored or compared values keep their meaning across versions.</remarks>
public enum WorldEntryKind
{
    /// <summary>An outdoor world or worldspace, such as a Gamebryo worldspace or a Redguard outdoor world.</summary>
    Exterior,

    /// <summary>An enclosed space entered from elsewhere, such as an interior cell or an Arena building.</summary>
    Interior,

    /// <summary>One level of a multi-level place, usually the child of another entry.</summary>
    Level,

    /// <summary>Procedural or tiled open country, such as Arena wilderness or Daggerfall's world map.</summary>
    Wilderness,

    /// <summary>A scripted mission map, such as a Fallout Tactics mission.</summary>
    Mission,

    /// <summary>A zone of a zoned world, such as a Shadowkey zone.</summary>
    Zone,

    /// <summary>A place that none of the other kinds describes.</summary>
    Other
}
