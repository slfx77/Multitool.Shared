// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Fixed value-only copies behind one winning signed ancestor cut, with no retained proof owners.</summary>
/// <remarks>
///     At most four rows per selected axis are retained. These independent boxes do not certify shared
///     parameters or allow source and destination execution losses to cancel. Default means unavailable.
/// </remarks>
public readonly record struct SceneHierarchyPointCutOperands
{
    /// <summary>Whether the selected signed ancestor cut supplied all four operand rows.</summary>
    public bool Available { get; init; }

    /// <summary>The immediately preceding admitted native edge, only for a native signed-prefix cut.</summary>
    public SceneHierarchyPointNativePredecessor NativePredecessor { get; init; }

    /// <summary>The signed strict-descendant defect before combination, or exact zero for an ordinary signed cut.</summary>
    public SceneClockInterval SignedPrefix { get; init; }

    /// <summary>The completed signed ancestor dot before combination with any signed descendant prefix.</summary>
    public SceneClockInterval SignedCut { get; init; }

    /// <summary>The first point coefficient and world column operands.</summary>
    public SceneHierarchyPointCutRow Row0 { get; init; }

    /// <summary>The second point coefficient and world column operands.</summary>
    public SceneHierarchyPointCutRow Row1 { get; init; }

    /// <summary>The third point coefficient and world column operands.</summary>
    public SceneHierarchyPointCutRow Row2 { get; init; }

    /// <summary>The homogeneous coefficient and world translation operands.</summary>
    public SceneHierarchyPointCutRow Row3 { get; init; }
}
