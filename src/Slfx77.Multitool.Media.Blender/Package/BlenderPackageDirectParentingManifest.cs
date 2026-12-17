// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Optional measured native direct-parent operands, checked again on the final armature.</summary>
/// <param name="Version">Operand schema version, currently one.</param>
/// <param name="Profile">Exact supported inheritance/local-location/connection profile.</param>
/// <param name="LocalMatrices">Bone-local rotation and head, before the native parent-length addition.</param>
/// <param name="Lengths">Actual stored bone lengths in original palette order.</param>
public sealed record BlenderPackageDirectParentingManifest(int Version, string Profile,
    IReadOnlyList<IReadOnlyList<float>> LocalMatrices, IReadOnlyList<float> Lengths);
