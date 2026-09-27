// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>What <see cref="SceneSkinLaneDisplacement"/> established for one <see cref="SceneSkinLaneReplacement"/>.</summary>
/// <param name="MaximumDistance">The largest distance, in source units of the evaluator's world space, between a replaced
/// vertex's position under the document's own lanes and under the replacement lanes, over every measured pose and every
/// skinned node that places the primitive; 0 when no skinned node places it. Null when nothing was measured.</param>
/// <param name="RestExtent">The largest bounding-box diagonal, in the same units, of the primitive's vertices skinned
/// with the document's own lanes at the rest pose, over the skinned nodes that place it; the scale against which a
/// distance can be read. Null when nothing was measured.</param>
/// <param name="PoseCount">The poses measured; 0 when nothing was measured.</param>
/// <param name="Failure">Why nothing was measured, or null when both measurements are established.</param>
public sealed record SceneSkinLaneEvidence(double? MaximumDistance, double? RestExtent, int PoseCount, string? Failure)
{
    /// <summary>Whether the distance and the extent are established.</summary>
    public bool IsMeasured => Failure is null && MaximumDistance is not null;
}
