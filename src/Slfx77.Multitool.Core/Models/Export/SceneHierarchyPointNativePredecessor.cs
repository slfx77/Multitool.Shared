// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Value-only operands for P_before + p*(L-N)*C + (p*L)*(R-C) at one selected parent cut.</summary>
/// <remarks>
///     Available requires identical pose-world, parent, output and native-frame owners during traversal.
///     Owner labels refer to the original source pose, never the mesh node or a compact palette index.
///     Repeated labels identify the same operands, not a new source/written clock correlation.
/// </remarks>
public readonly record struct SceneHierarchyPointNativePredecessor
{
    /// <summary>Whether all original ownership checks and predecessor shapes matched.</summary>
    public bool Available { get; init; }

    /// <summary>The source-pose node supplying the predecessor native frame and written local.</summary>
    public int Node { get; init; }

    /// <summary>The exact original source parent whose completed runtime and reference supply R and C.</summary>
    public int ParentNode { get; init; }

    /// <summary>The predecessor visit, exactly one less than the selected cut depth.</summary>
    public int Depth { get; init; }

    /// <summary>The source pose's original clip identity, or minus one for rest.</summary>
    public int AnimationIndex { get; init; }

    /// <summary>The unchanged source pose's inclusive Float32 time-window start.</summary>
    public float StartSeconds { get; init; }

    /// <summary>The unchanged source pose's inclusive Float32 time-window stop.</summary>
    public float StopSeconds { get; init; }

    /// <summary>Whether the same non-null output owner was present at the edge and cut.</summary>
    public bool HasOutputTransform { get; init; }

    /// <summary>The actual admitted native frame's operation precision.</summary>
    public SceneGranny2Precision FramePrecision { get; init; }

    /// <summary>The actual admitted native frame's component dispatch.</summary>
    public SceneGranny2TransformComponents FrameComponents { get; init; }

    /// <summary>The same native frame's retained quaternion contribution-sign slots.</summary>
    public int FrameRotationSigns { get; init; }

    /// <summary>Whether that native frame retained its qualified normalization evidence.</summary>
    public bool HasNormalizedRotationEvidence { get; init; }

    /// <summary>Whether the same written local retained single-factor point evidence.</summary>
    public bool HasWrittenPointEvidence { get; init; }

    /// <summary>Whether the same written local retained ordered two-factor point evidence.</summary>
    public bool HasWrittenFactorEvidence { get; init; }

    /// <summary>The already evaluated final-axis signed prefix before this edge, with no inferred subtraction.</summary>
    public SceneClockInterval SignedPrefixBefore { get; init; }

    /// <summary>The first original point/local/native row and matching parent output column.</summary>
    public SceneHierarchyPointNativePredecessorRow Row0 { get; init; }

    /// <summary>The second original point/local/native row and matching parent output column.</summary>
    public SceneHierarchyPointNativePredecessorRow Row1 { get; init; }

    /// <summary>The third original point/local/native row and matching parent output column.</summary>
    public SceneHierarchyPointNativePredecessorRow Row2 { get; init; }

    /// <summary>The homogeneous/translation row, including both parent translations.</summary>
    public SceneHierarchyPointNativePredecessorRow Row3 { get; init; }
}
