// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>One morph target in its stored form: relative deltas or absolute positions, never converted by the writer.</summary>
/// <param name="Name">The target label; index order is the identity.</param>
/// <param name="Form"><c>relative</c> when position deltas are stored, <c>absolute</c> when complete positions are stored.</param>
/// <param name="PositionDeltas">
///     The <c>Float32</c> ×3 stream of vertex-parallel deltas, present only for the relative
///     form.
/// </param>
/// <param name="AbsolutePositions">
///     The <c>Float32</c> ×3 stream of complete target positions, present only for the
///     absolute form.
/// </param>
/// <param name="NormalDeltas">Optional authored normal deltas, always relative.</param>
/// <param name="TangentDeltas">Optional authored tangent xyz deltas, always relative.</param>
public sealed record BlenderPackageMorphManifest(
    string Name,
    string Form,
    BlenderPackageStreamManifest? PositionDeltas,
    BlenderPackageStreamManifest? AbsolutePositions,
    BlenderPackageStreamManifest? NormalDeltas,
    BlenderPackageStreamManifest? TangentDeltas);
