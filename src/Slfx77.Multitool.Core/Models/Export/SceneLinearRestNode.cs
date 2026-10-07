// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>One linear-slot target's written components and its pose-independent local bounds.</summary>
/// <param name="NodeIndex">The exact target node in the measured document.</param>
/// <param name="WrittenComponents">
///     The stored translation, the proper polar rotation of the slot (of the negated slot when it is reflected) and the
///     stored scale (negated for a reflected slot), exactly as <see cref="SceneLinearRestFidelity.WrittenComponents" />
///     returns them.
/// </param>
/// <param name="SingularValues">The stored slot's three singular values, descending.</param>
/// <param name="MaximumElementError">
///     The largest absolute difference between an upper 3x3 element of the exact rest matrix and the written components'
///     linear part, both evaluated in binary64.
/// </param>
/// <param name="AngleBoundDegrees">
///     The largest direction change of any local vector or normal where the written rotation stands in for the stored
///     slot: asin(epsilon) in degrees below an epsilon of one, 180 at or above it, and positive infinity when the exact
///     or written linear part has a zero singular value.
/// </param>
/// <param name="PolarDirectionDegrees">
///     The exact largest direction change between the slot and its polar rotation, asin((s1 - s3) / (s1 + s3)) in
///     degrees, or 90 for a zero slot.
/// </param>
/// <param name="SlotReplacingClips">
///     Ascending clips whose quaternion or Euler rotation channel replaces the slot. Such a clip is exact for this node
///     when the writer composes each sampled rotation with the source's own scale: the sampled scale where the clip
///     drives scale, else the stored scale, which a writer must key for a reflected slot because its written scale is
///     negated.
/// </param>
public sealed record SceneLinearRestNode(
    int NodeIndex,
    SceneTrs WrittenComponents,
    IReadOnlyList<double> SingularValues,
    double MaximumElementError,
    double AngleBoundDegrees,
    double PolarDirectionDegrees,
    IReadOnlyList<int> SlotReplacingClips);
