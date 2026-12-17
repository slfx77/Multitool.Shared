// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>The measured rest approximation of writing every linear-slot target with its written components.</summary>
/// <param name="Nodes">One entry per target, ascending by node index; empty when nothing targets a linear slot.</param>
/// <param name="MaximumDisplacement">
///     The largest Euclidean distance, in source units, between an exact and a written rest position; zero when
///     unmeasured.
/// </param>
/// <param name="WorstNode">
///     The node owning the first largest displacement in ascending node order (a node origin before that node's mesh
///     positions), or null when no position was measured.
/// </param>
/// <param name="RestExtent">
///     The diagonal of the axis-aligned box of every measured exact rest position, node origins included, in source
///     units; zero when unmeasured.
/// </param>
/// <param name="Limitation">
///     Why rest positions were not measured, or null when they were. A limited measurement carries no partial number.
/// </param>
public sealed record SceneLinearRestMeasurement(
    IReadOnlyList<SceneLinearRestNode> Nodes,
    double MaximumDisplacement,
    int? WorstNode,
    double RestExtent,
    string? Limitation)
{
    /// <summary>
    ///     MaximumDisplacement / RestExtent: zero for a zero displacement, even at zero extent; null when unmeasured or when a
    ///     zero extent meets a nonzero displacement.
    /// </summary>
    public double? ExtentRatio
    {
        get
        {
            if (Limitation is not null)
            {
                return null;
            }
#pragma warning disable S1244 // An exactly zero displacement is exact at any extent; a tolerance would hide a real one.
            if (MaximumDisplacement == 0)
            {
                return 0;
            }
#pragma warning restore S1244
            return RestExtent > 0 ? MaximumDisplacement / RestExtent : null;
        }
    }

    /// <summary>
    ///     True when positions were measured, every node's angle bound is within
    ///     <see cref="SceneLinearRestFidelity.MaximumAngleDegrees" /> and the extent ratio is within
    ///     <see cref="SceneLinearRestFidelity.MaximumExtentRatio" />.
    /// </summary>
    public bool IsWithinLimits => Limitation is null &&
                                  Nodes.All(static node =>
                                      node.AngleBoundDegrees <= SceneLinearRestFidelity.MaximumAngleDegrees) &&
                                  ExtentRatio is { } ratio && ratio <= SceneLinearRestFidelity.MaximumExtentRatio;
}
