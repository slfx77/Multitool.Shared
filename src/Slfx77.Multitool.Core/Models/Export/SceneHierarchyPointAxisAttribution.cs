// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Copies the evaluated terms behind one completed hierarchy point-error lane.</summary>
/// <remarks>
///     Diagnostic only; no field participates in bound selection. A component cut's descriptive tail is
///     summed from zero, whereas its bound accumulates row charges onto the prefix in the original order. Adding
///     the reported prefix and tail therefore need not reproduce the published bound bit for bit. Full original
///     and signed-local traversals report their complete bound in Prefix and zero in Tail. Qualified local rounding
///     excludes unseparated legacy contributions and the independently charged output-root loss. A destination-root
///     Prefix includes that output-root loss, while DescendantRoundoff and LargestLocalRoundoff exclude it.
/// </remarks>
public readonly record struct SceneHierarchyPointAxisAttribution
{
    /// <summary>The selected complete proof; None means no completed diagnostic was supplied.</summary>
    public SceneHierarchyPointBoundKind Kind { get; init; }

    /// <summary>The winning ancestor step, zero at the queried node, or minus one for a full traversal or root path.</summary>
    public int CutDepth { get; init; }

    /// <summary>
    ///     The charged descendant prefix, or the entire bound for an original or signed-local traversal.
    ///     For NativeSignedPrefixCut, only the independent strict-descendant world-rounding allowance.
    /// </summary>
    public double Prefix { get; init; }

    /// <summary>
    ///     The remaining cut magnitude, or zero for an original or signed-local full traversal.
    ///     For NativeSignedPrefixCut, the magnitude of the combined signed descendant defects and ancestor cut.
    /// </summary>
    public double Tail { get; init; }

    /// <summary>
    ///     The sum of separately qualified local rounding through strict descendants, or all visited locals at a full
    ///     root.
    /// </summary>
    public double DescendantRoundoff { get; init; }

    /// <summary>
    ///     Whether the winning signed cut or destination path retained a finite signed difference interval.
    ///     NativeSignedPrefixCut retains the combined signed descendant defects and ancestor cut, excluding separate rounding.
    /// </summary>
    public bool HasSignedDifference { get; init; }

    /// <summary>The signed interval's lower endpoint when HasSignedDifference is true; otherwise zero.</summary>
    public double SignedDifferenceLow { get; init; }

    /// <summary>The signed interval's upper endpoint when HasSignedDifference is true; otherwise zero.</summary>
    public double SignedDifferenceHigh { get; init; }

    /// <summary>
    ///     Fixed operand copies for a winning signed ancestor cut; unavailable for other proof kinds.
    ///     These values describe independent intervals and establish no correlation between their operands.
    /// </summary>
    public SceneHierarchyPointCutOperands CutOperands { get; init; }

    /// <summary>The largest single row charge |q|R among the prefix's separately qualified local rounding terms.</summary>
    public double LargestLocalRoundoff { get; init; }

    /// <summary>The ancestor step of the first strictly largest positive row charge, or minus one if every charge was zero.</summary>
    public int LargestLocalRoundoffDepth { get; init; }
}
