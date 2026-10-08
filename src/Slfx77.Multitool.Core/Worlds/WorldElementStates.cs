// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>Source state flags carried by world scene elements; renderers and pickers decide how to honor each one.</summary>
[Flags]
public enum WorldElementStates
{
    /// <summary>No flag is set.</summary>
    None = 0,

    /// <summary>The object starts disabled; views hide it unless asked to show disabled objects.</summary>
    Disabled = 1,

    /// <summary>Editor-only helper geometry, such as a marker mesh, that views can hide as a group.</summary>
    Helper = 2,

    /// <summary>A distant level-of-detail stand-in that duplicates other content.</summary>
    LodStandIn = 4,

    /// <summary>Decoration that is drawn but never picked, such as generated grass.</summary>
    Unselectable = 8
}
