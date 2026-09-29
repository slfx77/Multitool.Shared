// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>What <see cref="SceneSkinLaneDisplacement" /> established for one <see cref="SceneSkinLaneReplacement" />.</summary>
/// <param name="MaximumDistance">
///     The largest distance, in source units of the evaluator's world space, between a replaced
///     vertex's position under the document's own lanes and under the replacement lanes, over every measured pose and
///     every
///     skinned node that places the primitive; 0 when no skinned node places it. Null when nothing was measured.
/// </param>
/// <param name="RestExtent">
///     The largest bounding-box diagonal, in the same units, of the primitive's vertices skinned
///     with the document's own lanes at the rest pose, over the skinned nodes that place it; the primitive's own scale.
///     Null when nothing was measured.
/// </param>
/// <param name="ModelRestExtent">
///     The bounding-box diagonal, in the same units, of the model the writer shows, at the rest
///     pose: every selected corner of every render-purpose primitive that frames the model (the placements the writer's
///     framing
///     predicate admits, or every one any node places when it gives none), a skinned node's through its palette with the
///     document's own lanes and any other node's through its world matrix, all in one box. It is the scale at which the
///     model
///     is framed, against which a writer states a scale-relative allowance; 0 when nothing frames the model. Null when
///     nothing was measured or legacy evidence was constructed without a model extent. Unreferenced vertices do not frame
///     the model; triangle indices select corners unless the writer supplies another rendered topology.
/// </param>
/// <param name="PoseCount">The poses measured; 0 when nothing was measured.</param>
/// <param name="Failure">Why nothing was measured, or null when every measurement is established.</param>
public sealed record SceneSkinLaneEvidence(
    double? MaximumDistance,
    double? RestExtent,
    double? ModelRestExtent,
    int PoseCount,
    string? Failure)
{
    /// <summary>Constructs evidence with a distance and primitive extent, without claiming a model extent.</summary>
    /// <param name="MaximumDistance">The measured distance in source units, or null when unmeasured.</param>
    /// <param name="RestExtent">The primitive's own rest extent in source units, or null when unmeasured.</param>
    /// <param name="PoseCount">The number of measured poses.</param>
    /// <param name="Failure">The measurement failure, or null when the distance is established.</param>
    public SceneSkinLaneEvidence(double? MaximumDistance, double? RestExtent, int PoseCount, string? Failure)
        : this(MaximumDistance, RestExtent, null, PoseCount, Failure)
    {
    }

    /// <summary>
    ///     Whether the distance is established: no failure and a distance. Legacy evidence may omit the model
    ///     extent; callers must check it separately before claiming a scale-relative allowance.
    /// </summary>
    public bool IsMeasured => Failure is null && MaximumDistance is not null;

    /// <summary>Returns the distance, primitive extent, pose count and failure without requiring a model extent.</summary>
    /// <param name="MaximumDistance">Receives the measured distance.</param>
    /// <param name="RestExtent">Receives the primitive's own rest extent.</param>
    /// <param name="PoseCount">Receives the measured pose count.</param>
    /// <param name="Failure">Receives the measurement failure, or null.</param>
    public void Deconstruct(out double? MaximumDistance, out double? RestExtent, out int PoseCount, out string? Failure)
    {
        MaximumDistance = this.MaximumDistance;
        RestExtent = this.RestExtent;
        PoseCount = this.PoseCount;
        Failure = this.Failure;
    }
}
